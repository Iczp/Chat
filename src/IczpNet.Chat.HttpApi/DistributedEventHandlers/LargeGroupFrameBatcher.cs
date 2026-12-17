using IczpNet.Chat.ChatHubs;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.DistributedEventHandlers;

public interface ILocalSignalRBatchDeliverer
{
    Task DeliverAsync(
        string connectionId,
        string command,
        SendMessageToClientDistributedEto payload,
        List<CommandPayload.ScopeUnit> scopes,
        bool allowBatch);
}

/// <summary>
/// 大群突发消息 50ms 窗口合批推送器：按 (ConnectionId, SessionId) 将短窗口内的多条 created@message
/// 合并为一帧 created@message.batch 下发，显著降低 SignalR 帧数与客户端渲染抖动。
/// </summary>
public sealed class LargeGroupFrameBatcher(
    IHubContext<ChatHub, IChatClient> hubContext,
    IOptions<ChatOverloadOptions> overloadOptions,
    ILogger<LargeGroupFrameBatcher> logger) : ILocalSignalRBatchDeliverer, ISingletonDependency, IDisposable
{
    private sealed class BatchBucket
    {
        public readonly object Sync = new();
        public readonly List<(SendMessageToClientDistributedEto Payload, List<CommandPayload.ScopeUnit> Scopes)> Items = [];
        public bool TimerScheduled;
    }

    private readonly ConcurrentDictionary<(string ConnectionId, Guid SessionId), BatchBucket> _buckets = new();
    private bool _disposed;

    public async Task DeliverAsync(
        string connectionId,
        string command,
        SendMessageToClientDistributedEto payload,
        List<CommandPayload.ScopeUnit> scopes,
        bool allowBatch)
    {
        var opts = overloadOptions.Value;
        var sessionId = payload?.Message?.SessionId ?? payload?.SessionId;
        if (!allowBatch
            || !opts.LargeGroupFrameBatchEnabled
            || command != CommandConsts.MessageCreated
            || payload == null
            || !sessionId.HasValue
            || sessionId.Value == Guid.Empty
            || _disposed)
        {
            await SendSingleAsync(connectionId, command, payload, scopes);
            return;
        }

        var key = (connectionId, sessionId.Value);
        var bucket = _buckets.GetOrAdd(key, _ => new BatchBucket());
        List<(SendMessageToClientDistributedEto Payload, List<CommandPayload.ScopeUnit> Scopes)> immediateFlush = null;
        var scheduleTimer = false;
        var maxItems = Math.Max(2, opts.LargeGroupFrameBatchMaxItems);

        lock (bucket.Sync)
        {
            bucket.Items.Add((payload, scopes));
            if (bucket.Items.Count >= maxItems)
            {
                immediateFlush = new List<(SendMessageToClientDistributedEto, List<CommandPayload.ScopeUnit>)>(bucket.Items);
                bucket.Items.Clear();
                bucket.TimerScheduled = false;
            }
            else if (!bucket.TimerScheduled)
            {
                bucket.TimerScheduled = true;
                scheduleTimer = true;
            }
        }

        if (immediateFlush != null)
        {
            await FlushItemsAsync(connectionId, immediateFlush);
        }

        if (scheduleTimer)
        {
            var delayMs = Math.Max(10, opts.LargeGroupFrameBatchWindowMs);
            _ = FlushAfterDelayAsync(key, bucket, delayMs);
        }
    }

    private async Task FlushAfterDelayAsync((string ConnectionId, Guid SessionId) key, BatchBucket bucket, int delayMs)
    {
        try
        {
            await Task.Delay(delayMs);
            List<(SendMessageToClientDistributedEto Payload, List<CommandPayload.ScopeUnit> Scopes)> toFlush = null;
            lock (bucket.Sync)
            {
                bucket.TimerScheduled = false;
                if (bucket.Items.Count > 0)
                {
                    toFlush = new List<(SendMessageToClientDistributedEto, List<CommandPayload.ScopeUnit>)>(bucket.Items);
                    bucket.Items.Clear();
                }
                else
                {
                    _buckets.TryRemove(new KeyValuePair<(string, Guid), BatchBucket>(key, bucket));
                }
            }

            if (toFlush != null)
            {
                await FlushItemsAsync(key.ConnectionId, toFlush);
                lock (bucket.Sync)
                {
                    if (bucket.Items.Count == 0 && !bucket.TimerScheduled)
                    {
                        _buckets.TryRemove(new KeyValuePair<(string, Guid), BatchBucket>(key, bucket));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "LargeGroupFrameBatcher delayed flush failed for conn={ConnectionId}", key.ConnectionId);
        }
    }

    private async Task FlushItemsAsync(
        string connectionId,
        List<(SendMessageToClientDistributedEto Payload, List<CommandPayload.ScopeUnit> Scopes)> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        if (items.Count == 1)
        {
            await SendSingleAsync(connectionId, CommandConsts.MessageCreated, items[0].Payload, items[0].Scopes);
            return;
        }

        try
        {
            await hubContext.Clients.Client(connectionId).ReceivedMessage(new CommandPayload
            {
                Command = CommandConsts.MessageCreatedBatch,
                Payload = items.Select(x => x.Payload).ToList(),
                Scopes = items[0].Scopes ?? []
            });
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "LargeGroupFrameBatcher batch push failed for conn={ConnectionId} count={Count}", connectionId, items.Count);
        }
    }

    private async Task SendSingleAsync(
        string connectionId,
        string command,
        object payload,
        List<CommandPayload.ScopeUnit> scopes)
    {
        try
        {
            await hubContext.Clients.Client(connectionId).ReceivedMessage(new CommandPayload
            {
                Command = command,
                Payload = payload,
                Scopes = scopes ?? []
            });
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Local direct push failed for conn={ConnectionId}", connectionId);
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }
}
