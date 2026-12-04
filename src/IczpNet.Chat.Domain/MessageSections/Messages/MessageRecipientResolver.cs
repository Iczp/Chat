using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.SessionUnits;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

public class MessageRecipientResolver(
    ISessionUnitCacheManager sessionUnits,
    IOnlineManager online,
    IMessageChangeRepository messages) : IMessageRecipientResolver, ITransientDependency
{
    public async Task<Dictionary<string, List<CommandPayload.ScopeUnit>>> ResolveOnlineAsync(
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
        var memberOnly = command == CommandConsts.MessageDeleted || command == CommandConsts.MessageCleared;
        var typing = command == CommandConsts.SessionTyping;
        var senderId = notification.SenderSessionUnitId ?? message?.SenderSessionUnitId;
        var messageScoped = !memberOnly && !typing;
        if (messageScoped && notification.MessageId <= 0)
            return [];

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
            candidates = (await sessionUnits.GetMembersAsync(sessionId.Value))
                .Where(unit => !typing || unit.Id != senderId)
                .Select(unit => (unit.Id, unit.OwnerId));
        }

        var candidateList = candidates.ToList();
        if (candidateList.Count == 0)
            return [];

        var devices = await online.GetDevicesAsync(candidateList.Select(unit => unit.OwnerId).Distinct().ToList(), cancellationToken);
        var onlineUnits = candidateList.Where(unit => devices.ContainsKey(unit.OwnerId)).ToList();
        if (onlineUnits.Count == 0)
            return [];

        var unitIds = onlineUnits.Select(unit => unit.UnitId).ToList();
        var recipients = messageScoped
            ? command == CommandConsts.MessageRollbacked
                ? await messages.GetRollbackRecipientsAsync(sessionId.Value, notification.MessageId, unitIds, cancellationToken)
                : await messages.GetVisibleRecipientsAsync(sessionId.Value, notification.MessageId, unitIds, cancellationToken)
            : await messages.GetActiveRecipientsAsync(sessionId.Value, unitIds, cancellationToken);
        var allowed = recipients.ToHashSet();

        return onlineUnits.Where(unit => allowed.Contains(unit.UnitId))
            .SelectMany(unit => devices[unit.OwnerId]
                .Where(device => device.OwnerId == unit.OwnerId && !string.IsNullOrEmpty(device.ConnectionId))
                .Select(device => (device.ConnectionId, unit.UnitId, unit.OwnerId)))
            .Distinct()
            .GroupBy(target => target.ConnectionId)
            .ToDictionary(group => group.Key, group => group.Select(target => new CommandPayload.ScopeUnit
            {
                ChatObjectId = target.OwnerId,
                SessionUnitId = target.UnitId
            }).ToList());
    }
}
