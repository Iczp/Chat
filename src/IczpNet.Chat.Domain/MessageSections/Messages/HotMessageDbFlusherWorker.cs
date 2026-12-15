using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.MessageFollowers;
using IczpNet.Chat.MessageSections.MessageReminders;
using IczpNet.Chat.Options;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// V6 异步 DB Flusher：按分区消费 RabbitMQ Stream 持久化消息并批量写入 SQL Server，
/// 事务提交后推进 Redis FlushedSeq 并对已落库热窗字段设置 24h 字段级过期
/// </summary>
public sealed class HotMessageDbFlusherWorker(
    IMessageStreamIngestor streamIngestor,
    IHotMessageWindowStore hotWindowStore,
    IServiceScopeFactory serviceScopeFactory,
    IOptions<MessageOptions> messageOptions,
    ILogger<HotMessageDbFlusherWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!messageOptions.Value.EnableAsyncHotWindow)
        {
            return;
        }

        await Task.WhenAll(Enumerable.Range(0, streamIngestor.PartitionCount)
            .Select(p => ConsumePartitionAsync(p, stoppingToken)).Append(RecoverJournalAsync(stoppingToken)));
    }

    private async Task RecoverJournalAsync(CancellationToken token)
    {
        long cursor = 0;
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var scope = serviceScopeFactory.CreateScope();
                var services = scope.ServiceProvider;
                using var read = services.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false);
                var sessions = await services.GetRequiredService<IPendingMessageRepository>().ListSessionsAsync(cursor, token);
                await read.CompleteAsync(token);
                foreach (var id in sessions.Select(x => x.SessionId).Distinct())
                {
                    try
                    {
                        await FlushAsync(id, null, token);
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Journal flush failed for session {SessionId}; retained for retry.", id);
                    }
                }
                cursor = sessions.Count == 256 ? sessions.Max(x => x.Id) : 0;
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError(ex, "Journal recovery failed; retrying.");
            }
            await Task.Delay(cursor == 0 ? 1000 : 50, token);
        }
    }

    private async Task ConsumePartitionAsync(int partition, CancellationToken token)
    {
        var stream = streamIngestor.GetStreamName(partition);
        while (!token.IsCancellationRequested)
        {
            try
            {
                using var scope = serviceScopeFactory.CreateScope();
                var services = scope.ServiceProvider;
                var mutex = services.GetRequiredService<Volo.Abp.DistributedLocking.IAbpDistributedLock>();
                if (mutex is Volo.Abp.DistributedLocking.NullAbpDistributedLock)
                    throw new InvalidOperationException("Stream replay requires a distributed lock.");
                await using var lease = await mutex.TryAcquireAsync("Chat:Stream:" + stream, TimeSpan.Zero, token);
                if (lease == null)
                {
                    await Task.Delay(3000, token);
                    continue;
                }

                long? start;
                using (var read = services.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false))
                {
                    start = await services.GetRequiredService<IPendingMessageRepository>().ReadOffsetAsync(stream, token);
                    await read.CompleteAsync(token);
                }
                var conn = await streamIngestor.GetConnectionAsync(token);
                await using var channel = await conn.CreateChannelAsync(cancellationToken: token);
                await channel.QueueDeclareAsync(stream, true, false, false,
                    new Dictionary<string, object> { ["x-queue-type"] = "stream", ["x-max-age"] = "1D" },
                    cancellationToken: token);
                await channel.BasicQosAsync(0, 1, false, token);
                var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.UnregisteredAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var offset = Convert.ToInt64(ea.BasicProperties.Headers["x-stream-offset"]);
                        var batch = JsonSerializer.Deserialize<List<HotStreamMessageEnvelope>>(ea.Body.Span);
                        if (batch == null || batch.Count == 0 || batch.Any(x => x.Operation != "Insert"))
                            throw new InvalidOperationException("Invalid stream batch.");
                        foreach (var group in batch.GroupBy(x => x.SessionId))
                            await FlushAsync(group.Key, group.ToList(), token);

                        // Checkpoint only after SQL commit. A crash here replays an idempotent batch.
                        using var checkpoint = serviceScopeFactory.CreateScope();
                        var sp = checkpoint.ServiceProvider;
                        using var save = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
                        await sp.GetRequiredService<IPendingMessageRepository>().SaveOffsetAsync(stream, offset, token);
                        await save.CompleteAsync(token);
                        await channel.BasicAckAsync(ea.DeliveryTag, false, token);
                    }
                    catch (Exception ex)
                    {
                        stopped.TrySetException(ex);
                    }
                };
                await channel.BasicConsumeAsync(stream, false, $"flusher-p{partition}-{Environment.MachineName}",
                    false, false, new Dictionary<string, object> { ["x-stream-offset"] = (object)start ?? "first" },
                    consumer, token);
                await stopped.Task.WaitAsync(token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError(ex, "Stream {Stream} stopped. Resuming from SQL checkpoint.", stream);
            }
            await Task.Delay(3000, token);
        }
    }

    private async Task FlushAsync(Guid sessionId, List<HotStreamMessageEnvelope> delivery, CancellationToken token)
    {
        using var scope = serviceScopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        using var tenant = sp.GetRequiredService<Volo.Abp.MultiTenancy.ICurrentTenant>().Change(delivery?.First().TenantId);
        using var uow = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
        var pending = sp.GetRequiredService<IPendingMessageRepository>();
        var head = await pending.LockAsync(sessionId, token);
        var (through, lastId) = await DrainLockedAsync(sessionId, head, delivery, pending,
            sp.GetRequiredService<IMessageRepository>(), sp.GetRequiredService<ISessionRepository>(),
            sp.GetRequiredService<ISessionUnitSettingRepository>(), sp.GetRequiredService<Volo.Abp.MultiTenancy.ICurrentTenant>(), token);
        await uow.CompleteAsync(token);
        if (through > head.Flushed)
            await hotWindowStore.AdvanceFlushedSeqAsync(sessionId, through, lastId, token);
    }

    internal static async Task<(long Through, long LastId)> DrainLockedAsync(
        Guid sessionId, (long Flushed, long Max, long LastId) head, List<HotStreamMessageEnvelope> delivery,
        IPendingMessageRepository pending, IMessageRepository repo, ISessionRepository sessionRepo,
        ISessionUnitSettingRepository settingRepo, Volo.Abp.MultiTenancy.ICurrentTenant currentTenant, CancellationToken token)
    {
        var legacy = delivery != null && !delivery[0].Journaled;
        var batch = legacy ? delivery.OrderBy(x => x.SessionSeq).ToList()
            : (await pending.ReadAsync(sessionId, token))
                .Select(x => JsonSerializer.Deserialize<HotStreamMessageEnvelope>(x.Payload)).ToList();
        if (batch.Count == 0)
        {
            return (head.Flushed, 0);
        }
        using var actor = currentTenant.Change(batch[0].TenantId);
        if (batch.Any(x => x.TenantId != batch[0].TenantId || x.SessionId != sessionId))
            throw new InvalidOperationException("Mixed stream scope.");
        var ids = batch.Select(b => b.MessageId).ToArray();
        var existing = (await repo.GetListAsync(x => x.SessionId == sessionId && ids.Contains(x.Id),
            includeDetails: false, cancellationToken: token)).ToDictionary(x => x.Id);
        var inserts = new List<Message>();
        var through = head.Flushed;
        var lastId = 0L;
        foreach (var env in batch)
        {
            if (env.SessionSeq > through + 1)
                throw new InvalidOperationException("Missing predecessor; refusing to advance the SQL watermark.");
            if (existing.TryGetValue(env.MessageId, out var saved))
            {
                if (saved.SessionSeq != env.SessionSeq || saved.ClientMessageId != env.ClientMessageId)
                    throw new InvalidOperationException("Message identity collision.");
            }
            else
            {
                inserts.Add(Message.RestoreHotMessage(env));
            }
            if (env.SessionSeq > through)
            {
                through = env.SessionSeq;
                lastId = env.MessageId;
            }
        }
        if (inserts.Count > 0)
        {
            await repo.InsertManyAsync(inserts, autoSave: true, cancellationToken: token);
            foreach (var msg in inserts.Where(x => !string.IsNullOrWhiteSpace(x.QuotePath)))
                await repo.IncrementQuoteCountAsync(msg.QuotePath.Split('/').Where(x => long.TryParse(x, out _)).Select(long.Parse).ToList());
            await settingRepo.UpdateLastSendsAsync(inserts.GroupBy(x => x.SenderSessionUnitId.Value)
                .Select(g => g.MaxBy(x => x.SessionSeq))
                .Select(x => (x.SenderSessionUnitId.Value, sessionId, x.Id, x.SessionSeq, x.CreationTime))
                .ToList(), token);
        }
        if (through > head.Flushed && await sessionRepo.AdvanceLastMessageStateAsync(sessionId, through, lastId, token) != 1)
            throw new InvalidOperationException("Failed to advance message watermark.");
        if (!legacy) await pending.RemoveAsync(sessionId, through, token);
        return (through, lastId);
    }
}
