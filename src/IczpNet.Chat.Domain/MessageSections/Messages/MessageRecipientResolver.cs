using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

public class MessageRecipientResolver(
    ISessionUnitCacheManager sessionUnits,
    IOnlineManager online,
    IMessageChangeRepository messages,
    ILogger<MessageRecipientResolver> logger = null) : IMessageRecipientResolver, ITransientDependency
{
    private const int LargeSessionSnapshotThreshold = 50;
    private const long SnapshotTtlMs = 1000;

    private sealed record SnapshotEntry(
        long CreatedAtTick,
        Lazy<Task<Dictionary<string, (string Host, List<CommandPayload.ScopeUnit> Scopes)>>> Task);

    private static readonly ConcurrentDictionary<Guid, SnapshotEntry> LiveSessionSnapshots = new();

    public async Task<Dictionary<string, List<CommandPayload.ScopeUnit>>> ResolveOnlineAsync(
        SendMessageToClientDistributedEto notification, CancellationToken cancellationToken = default)
    {
        var withHosts = await ResolveOnlineWithHostsAsync(notification, cancellationToken);
        return withHosts.ToDictionary(kv => kv.Key, kv => kv.Value.Scopes);
    }

    public async Task<Dictionary<string, (string Host, List<CommandPayload.ScopeUnit> Scopes)>> ResolveOnlineWithHostsAsync(
        SendMessageToClientDistributedEto notification, CancellationToken cancellationToken = default)
    {
        var message = notification.Message;
        var sessionId = message?.SessionId ?? notification.SessionId;
        if (!sessionId.HasValue || sessionId.Value == Guid.Empty ||
            (notification.SessionId.HasValue && notification.SessionId != sessionId) ||
            (message != null && message.Id != notification.MessageId))
        {
            return [];
        }

        var command = notification.Command;
        var isLiveNewMessage = (command == CommandConsts.MessageCreated || command == CommandConsts.MessageForwarded)
            && message != null
            && message.CreationTime != default
            && (Math.Abs((DateTime.Now - message.CreationTime).TotalSeconds) < 300
                || Math.Abs((DateTime.UtcNow - message.CreationTime).TotalSeconds) < 300);

        if (isLiveNewMessage && !message.IsRollbacked && !message.RollbackTime.HasValue)
        {
            var now = Environment.TickCount64;
            if (LiveSessionSnapshots.TryGetValue(sessionId.Value, out var existing) &&
                now - existing.CreatedAtTick <= SnapshotTtlMs)
            {
                try
                {
                    return await existing.Task.Value;
                }
                catch
                {
                    LiveSessionSnapshots.TryRemove(new KeyValuePair<Guid, SnapshotEntry>(sessionId.Value, existing));
                }
            }
        }

        return await ResolveOnlineCoreAsync(notification, sessionId.Value, command, isLiveNewMessage, cancellationToken);
    }

    private async Task<Dictionary<string, (string Host, List<CommandPayload.ScopeUnit> Scopes)>> ResolveOnlineCoreAsync(
        SendMessageToClientDistributedEto notification,
        Guid sessionId,
        string command,
        bool isLiveNewMessage,
        CancellationToken cancellationToken)
    {
        var message = notification.Message;
        var memberOnly = command == CommandConsts.MessageDeleted || command == CommandConsts.MessageCleared;
        var typing = command == CommandConsts.SessionTyping;
        var senderId = notification.SenderSessionUnitId ?? message?.SenderSessionUnitId;
        var messageScoped = !memberOnly && !typing;
        if (messageScoped && notification.MessageId <= 0)
            return [];

        var t0 = Stopwatch.GetTimestamp();
        IEnumerable<(Guid UnitId, long OwnerId)> candidates;
        if (memberOnly || message?.IsPrivate == true)
        {
            Guid?[] targetIds = memberOnly ? [notification.TargetSessionUnitId] :
                [message.SenderSessionUnitId, message.ReceiverSessionUnitId];
            var ids = targetIds.OfType<Guid>().Where(id => id != Guid.Empty).Distinct().ToArray();
            if (ids.Length == 0)
                return [];

            candidates = (await sessionUnits.GetManyAsync(ids, cancellationToken))
                .Where(item => item.Value?.SessionId == sessionId)
                .Select(item => (item.Key, item.Value.OwnerId));
        }
        else
        {
            candidates = (await sessionUnits.GetMembersAsync(sessionId))
                .Where(unit => !typing || unit.Id != senderId)
                .Select(unit => (unit.Id, unit.OwnerId));
        }

        var candidateList = candidates.ToList();
        var membersMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        if (candidateList.Count == 0)
            return [];

        if (isLiveNewMessage && !message.IsRollbacked && !message.RollbackTime.HasValue && candidateList.Count >= LargeSessionSnapshotThreshold)
        {
            var now = Environment.TickCount64;
            var entry = LiveSessionSnapshots.AddOrUpdate(
                sessionId,
                _ => CreateSnapshotEntry(now, sessionId, candidateList, message, cancellationToken),
                (_, prev) => now - prev.CreatedAtTick <= SnapshotTtlMs
                    ? prev
                    : CreateSnapshotEntry(now, sessionId, candidateList, message, cancellationToken));

            try
            {
                return await entry.Task.Value;
            }
            catch
            {
                LiveSessionSnapshots.TryRemove(new KeyValuePair<Guid, SnapshotEntry>(sessionId, entry));
                throw;
            }
        }

        var t1 = Stopwatch.GetTimestamp();
        var devices = await online.GetDevicesAsync(candidateList.Select(unit => unit.OwnerId).Distinct().ToList(), cancellationToken);
        var devicesMs = Stopwatch.GetElapsedTime(t1).TotalMilliseconds;
        var onlineUnits = candidateList.Where(unit => devices.ContainsKey(unit.OwnerId)).ToList();
        if (onlineUnits.Count == 0)
        {
            if (membersMs > 200 || devicesMs > 200)
                logger.LogInformation("ResolveOnlineAsync empty onlineUnits: messageId={MessageId} candidates={Candidates} membersMs={MembersMs:F0} devicesMs={DevicesMs:F0}",
                    notification.MessageId, candidateList.Count, membersMs, devicesMs);
            return [];
        }

        var t2 = Stopwatch.GetTimestamp();
        var unitIds = onlineUnits.Select(unit => unit.UnitId).ToList();
        HashSet<Guid> allowed;
        if (isLiveNewMessage)
        {
            if (message.IsRollbacked || message.RollbackTime.HasValue)
            {
                return [];
            }

            var cachedUnits = (await sessionUnits.GetManyAsync(unitIds, cancellationToken))
                .GroupBy(x => x.Key)
                .ToDictionary(g => g.Key, g => g.First().Value);
            allowed = unitIds
                .Where(id => !cachedUnits.TryGetValue(id, out var unit) || unit == null ||
                    (unit.IsEnabled &&
                     (!unit.StartMessageId.HasValue || message.Id > unit.StartMessageId.Value) &&
                     (!unit.EndMessageId.HasValue || message.Id <= unit.EndMessageId.Value)))
                .ToHashSet();
        }
        else
        {
            var recipients = messageScoped
                ? command == CommandConsts.MessageRollbacked
                    ? await messages.GetRollbackRecipientsAsync(sessionId, notification.MessageId, unitIds, cancellationToken)
                    : await messages.GetVisibleRecipientsAsync(sessionId, notification.MessageId, unitIds, cancellationToken)
                : await messages.GetActiveRecipientsAsync(sessionId, unitIds, cancellationToken);
            allowed = recipients.ToHashSet();
        }
        var dbMs = Stopwatch.GetElapsedTime(t2).TotalMilliseconds;
        if (membersMs > 2000 || devicesMs > 2000 || dbMs > 2000)
        {
            logger?.LogWarning("ResolveOnlineAsync slow: messageId={MessageId} candidates={Candidates} online={Online} recipients={Recipients} membersMs={MembersMs:F0} devicesMs={DevicesMs:F0} dbMs={DbMs:F0}",
                notification.MessageId, candidateList.Count, onlineUnits.Count, allowed.Count, membersMs, devicesMs, dbMs);
        }

        return onlineUnits.Where(unit => allowed.Contains(unit.UnitId))
            .SelectMany(unit => devices[unit.OwnerId]
                .Where(device => device.OwnerId == unit.OwnerId && !string.IsNullOrEmpty(device.ConnectionId))
                .Select(device => (device.ConnectionId, device.Host, unit.UnitId, unit.OwnerId)))
            .Distinct()
            .GroupBy(target => target.ConnectionId)
            .ToDictionary(
                group => group.Key,
                group => (
                    Host: group.Select(x => x.Host).FirstOrDefault(h => !string.IsNullOrWhiteSpace(h)),
                    Scopes: group.Select(target => new CommandPayload.ScopeUnit
                    {
                        ChatObjectId = target.OwnerId,
                        SessionUnitId = target.UnitId
                    }).ToList()));
    }

    private SnapshotEntry CreateSnapshotEntry(
        long createdAtTick,
        Guid sessionId,
        List<(Guid UnitId, long OwnerId)> candidateList,
        MessageInfo<object> message,
        CancellationToken cancellationToken)
    {
        var lazy = new Lazy<Task<Dictionary<string, (string Host, List<CommandPayload.ScopeUnit> Scopes)>>>(async () =>
        {
            var devices = await online.GetDevicesAsync(candidateList.Select(unit => unit.OwnerId).Distinct().ToList(), cancellationToken);
            var onlineUnits = candidateList.Where(unit => devices.ContainsKey(unit.OwnerId)).ToList();
            if (onlineUnits.Count == 0)
            {
                return [];
            }

            var unitIds = onlineUnits.Select(unit => unit.UnitId).ToList();
            var cachedUnits = (await sessionUnits.GetManyAsync(unitIds, cancellationToken))
                .GroupBy(x => x.Key)
                .ToDictionary(g => g.Key, g => g.First().Value);
            var allowed = unitIds
                .Where(id => !cachedUnits.TryGetValue(id, out var unit) || unit == null ||
                    (unit.IsEnabled &&
                     (!unit.StartMessageId.HasValue || message.Id > unit.StartMessageId.Value) &&
                     (!unit.EndMessageId.HasValue || message.Id <= unit.EndMessageId.Value)))
                .ToHashSet();

            return onlineUnits.Where(unit => allowed.Contains(unit.UnitId))
                .SelectMany(unit => devices[unit.OwnerId]
                    .Where(device => device.OwnerId == unit.OwnerId && !string.IsNullOrEmpty(device.ConnectionId))
                    .Select(device => (device.ConnectionId, device.Host, unit.UnitId, unit.OwnerId)))
                .Distinct()
                .GroupBy(target => target.ConnectionId)
                .ToDictionary(
                    group => group.Key,
                    group => (
                        Host: group.Select(x => x.Host).FirstOrDefault(h => !string.IsNullOrWhiteSpace(h)),
                        Scopes: group.Select(target => new CommandPayload.ScopeUnit
                        {
                            ChatObjectId = target.OwnerId,
                            SessionUnitId = target.UnitId
                        }).ToList()));
        });
        return new SnapshotEntry(createdAtTick, lazy);
    }
}
