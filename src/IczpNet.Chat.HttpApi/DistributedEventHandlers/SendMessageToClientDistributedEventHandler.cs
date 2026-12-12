using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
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
    ICancellationTokenProvider cancellationTokenProvider)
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

    [UnitOfWork(isTransactional: false)]
    public override async Task HandleEventAsync(SendMessageToClientDistributedEto eventData)
    {
        using var activity = ActivitySource.StartActivity("chat.realtime.deliver");
        var started = Stopwatch.GetTimestamp();
        var recipients = await recipientResolver.ResolveOnlineAsync(eventData, cancellationTokenProvider.Token);
        ResolutionDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        ConnectionsPerEvent.Record(recipients.Count);
        if (recipients.Count == 0) return;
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
            foreach (var (connectionId, scopes) in recipients)
            {
                await HubContext.Clients.Client(connectionId).ReceivedMessage(new CommandPayload
                {
                    Command = eventData.Command,
                    Payload = eventData,
                    Scopes = scopes
                });
            }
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
        public bool Sending;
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
            queue.Enqueue(turn);
            ReleaseNext(stream);
        }

        // Allow an initial burst to reorder. Never skip a slow in-flight socket write.
        while (!turn.Task.IsCompleted)
        {
            var timeout = Task.Delay(stream.Last == 0 ? 1000 : 12000);
            if (await Task.WhenAny(turn.Task, timeout) == timeout)
            {
                lock (Streams)
                    if (!turn.Task.IsCompleted) ReleaseNext(stream, allowGap: true);
            }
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

    private static void ReleaseNext(Stream stream, bool allowGap = false)
    {
        if (stream.Sending || stream.Pending.Count == 0) return;
        var (seq, queue) = stream.Pending.First();
        if (!allowGap && (stream.Last == 0 || seq > stream.Last + 1)) return;
        stream.Sending = true;
        queue.Dequeue().SetResult();
        if (queue.Count == 0) stream.Pending.Remove(seq);
    }
}
