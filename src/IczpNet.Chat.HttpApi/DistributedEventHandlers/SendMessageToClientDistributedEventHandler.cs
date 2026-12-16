using IczpNet.Chat.ChatHubs;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.Hosting;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EventBus;
using System;
using System.Collections.Generic;
using System.Linq;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.DistributedEventHandlers;

public class SendMessageToClientDistributedEventHandler(
    IMessageRecipientResolver recipientResolver,
    ICancellationTokenProvider cancellationTokenProvider,
    ICallerContextManager callerContextManager,
    ICurrentHosted currentHosted,
    IRedisOverloadGuard redisOverloadGuard,
    INodeDirectDeliverBus nodeDirectDeliverBus = null)
    : SendToClientDistributedEventHandler<SendMessageToClientDistributedEto>,
      ILocalEventHandler<EntityCreatedEventData<Message>>, ITransientDependency
{
    private const string DiagnosticsName = "IczpNet.Chat.Realtime";
    private static readonly ActivitySource ActivitySource = new(DiagnosticsName);
    private static readonly Meter Meter = new(DiagnosticsName);
    private static readonly Histogram<double> ResolutionDuration = Meter.CreateHistogram<double>(
        "chat.realtime.recipient_resolution.duration", "ms");
    private static readonly Histogram<int> ConnectionsPerEvent = Meter.CreateHistogram<int>(
        "chat.realtime.target_connections", "{connection}");

    private static readonly System.Threading.SemaphoreSlim ResolveGate = new(8, 8);

    [UnitOfWork(isTransactional: false)]
    public override async Task HandleEventAsync(SendMessageToClientDistributedEto eventData)
    {
        using var activity = ActivitySource.StartActivity("chat.realtime.deliver");
        var started = Stopwatch.GetTimestamp();
        Logger.LogDebug("Entered realtime handler {Command} messageId={MessageId} seq={Seq}",
            eventData.Command, eventData.MessageId, eventData.Message?.SessionSeq);
        var waitStarted = Stopwatch.GetTimestamp();
        Dictionary<string, (string Host, List<CommandPayload.ScopeUnit> Scopes)> recipients;
        await ResolveGate.WaitAsync(cancellationTokenProvider.Token);
        var gateWaitMs = Stopwatch.GetElapsedTime(waitStarted).TotalMilliseconds;
        var resolveStarted = Stopwatch.GetTimestamp();
        try
        {
            recipients = await recipientResolver.ResolveOnlineWithHostsAsync(eventData, cancellationTokenProvider.Token);
            redisOverloadGuard.RecordSuccess();
        }
        catch (Exception ex)
        {
            redisOverloadGuard.TryRecordFailure(ex);
            Logger.LogError(ex, "ResolveOnlineAsync failed for {Command} messageId={MessageId} seq={Seq}",
                eventData.Command, eventData.MessageId, eventData.Message?.SessionSeq);
            throw;
        }
        finally
        {
            ResolveGate.Release();
        }
        var resolveMs = Stopwatch.GetElapsedTime(resolveStarted).TotalMilliseconds;
        ResolutionDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        ConnectionsPerEvent.Record(recipients.Count);
        Logger.LogDebug("Realtime event {Command} messageId={MessageId} seq={Seq} resolvedRecipients={Count} gateWaitMs={GateWaitMs:F0} resolveMs={ResolveMs:F0}",
            eventData.Command, eventData.MessageId, eventData.Message?.SessionSeq, recipients.Count, gateWaitMs, resolveMs);
        if (recipients.Count == 0)
        {
            if (eventData.Message is { SessionSeq: > 0 } skipped &&
                (eventData.Command == CommandConsts.MessageCreated || eventData.Command == CommandConsts.MessageForwarded))
            {
                MarkSkippedSeq((CurrentTenant.Id, skipped.SessionId), skipped.SessionSeq);
            }
            return;
        }
        if (eventData.Message is { SessionSeq: > 0 } message &&
            (eventData.Command == CommandConsts.MessageCreated || eventData.Command == CommandConsts.MessageForwarded))
        {
            await DeliverOrderedAsync((CurrentTenant.Id, message.SessionId), message.SessionSeq, DeliverAsync);
        }
        else
        {
            await DeliverAsync();
        }

        async Task DeliverAsync()
        {
            var localDeliveries = new List<(string ConnectionId, CommandPayload Payload)>();
            var remoteRecipients = new List<(string ConnectionId, string Host, List<CommandPayload.ScopeUnit> Scopes)>();
            var payloadCache = new Dictionary<string, CommandPayload>();

            CommandPayload GetOrCreatePayload(List<CommandPayload.ScopeUnit> scopes)
            {
                var key = BuildScopeKey(scopes);
                if (!payloadCache.TryGetValue(key, out var payload))
                {
                    payload = new CommandPayload
                    {
                        Command = eventData.Command,
                        Payload = eventData,
                        Scopes = scopes
                    };
                    payloadCache[key] = payload;
                }
                return payload;
            }

            foreach (var (connectionId, (host, scopes)) in recipients)
            {
                if (callerContextManager.IsLocalConnection(connectionId))
                {
                    localDeliveries.Add((connectionId, GetOrCreatePayload(scopes)));
                }
                else
                {
                    remoteRecipients.Add((connectionId, host, scopes));
                }
            }

            // 1. 本节点连接直接写本地 WebSocket（Clients.Client 命中本地连接表，零 Redis Backplane Pub/Sub）
            if (localDeliveries.Count > 0)
            {
                await Parallel.ForEachAsync(
                    localDeliveries,
                    new ParallelOptions { MaxDegreeOfParallelism = 32 },
                    async (item, _) =>
                    {
                        try
                        {
                            await HubContext.Clients.Client(item.ConnectionId).ReceivedMessage(item.Payload);
                        }
                        catch (Exception ex)
                        {
                            Logger.LogDebug(ex, "Local deliver {Command} for message {MessageId} to conn {ConnectionId} failed",
                                eventData.Command, eventData.MessageId, item.ConnectionId);
                        }
                    });
            }

            if (remoteRecipients.Count == 0)
            {
                return;
            }

            // 2. 远端连接优先按 Host 路由至各节点专属队列 chat-api-v1.node.<Host>（Host 已随 ResolveOnlineWithHostsAsync 返回，零额外 Redis RTT）
            var fallbackItems = new List<(string ConnectionId, List<CommandPayload.ScopeUnit> Scopes)>();
            if (nodeDirectDeliverBus is { IsEnabled: true })
            {
                var byHost = new Dictionary<string, Dictionary<string, NodeDirectDeliverTarget>>(StringComparer.Ordinal);
                foreach (var (connectionId, host, scopes) in remoteRecipients)
                {
                    if (string.IsNullOrWhiteSpace(host)
                        || string.Equals(host, currentHosted.Name, StringComparison.Ordinal))
                    {
                        fallbackItems.Add((connectionId, scopes));
                        continue;
                    }

                    if (!byHost.TryGetValue(host, out var scopeGroups))
                    {
                        scopeGroups = new Dictionary<string, NodeDirectDeliverTarget>(StringComparer.Ordinal);
                        byHost[host] = scopeGroups;
                    }

                    var scopeKey = BuildScopeKey(scopes);
                    if (!scopeGroups.TryGetValue(scopeKey, out var target))
                    {
                        target = new NodeDirectDeliverTarget { Scopes = scopes, ConnectionIds = [] };
                        scopeGroups[scopeKey] = target;
                    }
                    target.ConnectionIds.Add(connectionId);
                }

                if (byHost.Count > 0)
                {
                    await Parallel.ForEachAsync(
                        byHost,
                        new ParallelOptions { MaxDegreeOfParallelism = 8 },
                        async (kv, _) =>
                        {
                            var envelope = new NodeDirectDeliverEnvelope
                            {
                                Command = eventData.Command,
                                Payload = eventData,
                                Targets = kv.Value.Values.ToList()
                            };
                            try
                            {
                                await nodeDirectDeliverBus.PublishToHostAsync(kv.Key, envelope, cancellationTokenProvider.Token);
                            }
                            catch (Exception ex)
                            {
                                Logger.LogWarning(ex, "Node direct publish to host {Host} failed for message {MessageId}; falling back to Backplane.",
                                    kv.Key, eventData.MessageId);
                                foreach (var t in envelope.Targets)
                                {
                                    foreach (var cid in t.ConnectionIds)
                                    {
                                        lock (fallbackItems)
                                        {
                                            fallbackItems.Add((cid, t.Scopes));
                                        }
                                    }
                                }
                            }
                        });
                }
            }
            else
            {
                fallbackItems.AddRange(remoteRecipients.Select(x => (x.ConnectionId, x.Scopes)));
            }

            if (fallbackItems.Count == 0)
            {
                return;
            }

            // 3. 兜底路径：无法确定 Host 的连接仍走 Backplane Clients.Clients 分组批推
            var groups = new Dictionary<string, (List<CommandPayload.ScopeUnit> Scopes, List<string> ConnectionIds)>();
            foreach (var (connectionId, scopes) in fallbackItems)
            {
                var key = BuildScopeKey(scopes);
                if (!groups.TryGetValue(key, out var entry))
                {
                    entry = (scopes, []);
                    groups[key] = entry;
                }
                entry.ConnectionIds.Add(connectionId);
            }

            var batches = groups.Values
                .SelectMany(g => g.ConnectionIds.Chunk(64).Select(chunk => (g.Scopes, ConnectionIds: (IReadOnlyList<string>)chunk)))
                .ToList();

            await Parallel.ForEachAsync(
                batches,
                new ParallelOptions { MaxDegreeOfParallelism = 16 },
                async (batch, _) =>
                {
                    try
                    {
                        await HubContext.Clients.Clients(batch.ConnectionIds).ReceivedMessage(new CommandPayload
                        {
                            Command = eventData.Command,
                            Payload = eventData,
                            Scopes = batch.Scopes
                        });
                    }
                    catch (Exception ex)
                    {
                        Logger.LogWarning(ex, "Deliver {Command} for message {MessageId} to {Count} connections failed",
                            eventData.Command, eventData.MessageId, batch.ConnectionIds.Count);
                    }
                });
        }

        static string BuildScopeKey(List<CommandPayload.ScopeUnit> scopes)
        {
            if (scopes == null || scopes.Count == 0) return string.Empty;
            if (scopes.Count == 1 && scopes[0].Extra == null)
            {
                return $"{scopes[0].ChatObjectId}:{scopes[0].SessionUnitId}";
            }
            return System.Text.Json.JsonSerializer.Serialize(scopes);
        }

        Logger.LogDebug("Delivered {Command} for message {MessageId} to {Count} connections",
            eventData.Command, eventData.MessageId, recipients.Count);
    }

    // Redis broadcasts to each hub. Sequence writes to this node's sockets only.
    // Invisible messages and reconnects can leave legitimate holes in the stream.
    private sealed class Stream
    {
        public long Last;
        public long IdleSince;
        public long LastArrival;
        public bool Sending;
        public object Gap;
        public SortedDictionary<long, Queue<TaskCompletionSource>> Pending { get; } = [];
    }

    private static readonly Dictionary<(Guid?, Guid), Stream> Streams = [];
    private static long nextSweep;

    // Seed the first expected number before the worker can publish the batch.
    // A rolled-back sequence is reused. Remote writers still use the bounded gap wait.
    public Task HandleEventAsync(EntityCreatedEventData<Message> created)
    {
        var m = created.Entity;
        if (m.SessionId is Guid session && m.SessionSeq > 0)
        {
            lock (Streams)
            {
                Sweep();
                var key = (CurrentTenant.Id, session);
                if (!Streams.ContainsKey(key))
                    Streams[key] = new Stream { Last = m.SessionSeq - 1, IdleSince = Environment.TickCount64 };
            }
        }
        return Task.CompletedTask;
    }

    private static void Sweep()
    {
        var now = Environment.TickCount64;
        if (now < nextSweep) return;
        foreach (var pair in Streams.Where(x => !x.Value.Sending && x.Value.Pending.Count == 0 &&
            now - x.Value.IdleSince > 60000).ToArray())
            Streams.Remove(pair.Key);
        nextSweep = now + 30000;
    }

    internal static async Task DeliverOrderedAsync((Guid?, Guid) key, long seq, Func<Task> deliver)
    {
        Stream stream;
        var turn = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (Streams)
        {
            Sweep();
            if (!Streams.TryGetValue(key, out stream)) Streams[key] = stream = new();
            if (!stream.Pending.TryGetValue(seq, out var queue)) stream.Pending[seq] = queue = new();
            stream.LastArrival = Environment.TickCount64;
            queue.Enqueue(turn);
            ReleaseNext(stream);
        }

        await turn.Task;
        try { await deliver(); }
        finally
        {
            lock (Streams)
            {
                stream.Last = Math.Max(stream.Last, seq);
                stream.IdleSince = Environment.TickCount64;
                stream.Sending = false;
                ReleaseNext(stream);
            }
        }
    }

    private const int InitialGapWaitMs = 50;
    private const int GapQuietWaitMs = 50;
    private const int MaxGapBudgetMs = 150;

    internal static void MarkSkippedSeq((Guid?, Guid) key, long seq)
    {
        lock (Streams)
        {
            if (Streams.TryGetValue(key, out var stream) && seq == stream.Last + 1)
            {
                stream.Last = seq;
                stream.IdleSince = Environment.TickCount64;
                ReleaseNext(stream);
            }
        }
    }

    private static void ReleaseNext(Stream stream, bool allowGap = false)
    {
        if (stream.Sending || stream.Pending.Count == 0) return;
        var (seq, queue) = stream.Pending.First();
        if (!allowGap && (stream.Last == 0 || seq > stream.Last + 1))
        {
            // One deadline per missing predecessor. An old wait must never
            // release a later gap after delivery has made progress.
            if (stream.Gap == null)
            {
                stream.Gap = new object();
                _ = ExpireGapAsync(stream, stream.Gap, stream.Last == 0 ? InitialGapWaitMs : GapQuietWaitMs);
            }
            return;
        }
        stream.Gap = null;
        stream.Sending = true;
        queue.Dequeue().SetResult();
        if (queue.Count == 0) stream.Pending.Remove(seq);
    }

    private static async Task ExpireGapAsync(Stream stream, object gap, int delayMs)
    {
        // Keep a bounded short reorder window so a missing/invisible predecessor
        // never stalls live SignalR delivery for 12s+.
        var started = Environment.TickCount64;
        var remaining = delayMs;
        while (true)
        {
            await Task.Delay(remaining).ConfigureAwait(false);
            lock (Streams)
            {
                if (!ReferenceEquals(stream.Gap, gap)) return;
                var now = Environment.TickCount64;
                var quietLeft = delayMs - (now - stream.LastArrival);
                var budgetLeft = MaxGapBudgetMs - (now - started);
                if (stream.Last == 0 || quietLeft <= 0 || budgetLeft <= 0)
                {
                    ReleaseNext(stream, allowGap: true);
                    return;
                }
                remaining = (int)Math.Min(quietLeft, budgetLeft);
            }
        }
    }
}
