using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Options;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Volo.Abp.DistributedLocking;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// V6 异步 DB Flusher：按分区单活消费 RabbitMQ Stream 持久化消息并批量写入 SQL Server，
/// 事务提交后保存 Stream 消费检查点、推进 Redis FlushedSeq 并对已落库热窗字段设置 24h 字段级过期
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

        logger.LogInformation("HotMessageDbFlusherWorker starting across {Partitions} RabbitMQ stream partitions.",
            streamIngestor.PartitionCount);

        await Task.WhenAll(Enumerable.Range(0, streamIngestor.PartitionCount)
            .Select(p => ConsumePartitionAsync(p, stoppingToken)));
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
                var mutex = services.GetRequiredService<IAbpDistributedLock>();
                if (mutex is NullAbpDistributedLock)
                {
                    throw new InvalidOperationException("Stream replay requires a distributed lock.");
                }

                await using var lease = await mutex.TryAcquireAsync("Chat:Stream:" + stream, TimeSpan.Zero, token);
                if (lease == null)
                {
                    await Task.Delay(3000, token);
                    continue;
                }

                long? start;
                using (var read = services.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: false))
                {
                    start = await services.GetRequiredService<IIdWatermarkRepository>().ReadOffsetAsync(stream, token);
                    await read.CompleteAsync(token);
                }

                var conn = await streamIngestor.GetConnectionAsync(token);
                await using var channel = await conn.CreateChannelAsync(cancellationToken: token);
                var declareOk = await channel.QueueDeclareAsync(
                    stream,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: new Dictionary<string, object> { ["x-queue-type"] = "stream", ["x-max-age"] = "1D" },
                    cancellationToken: token);
                await channel.BasicQosAsync(0, 64, false, token);
                logger.LogInformation("Subscribed to stream {Stream} at offset {Offset} (messages={Count}).",
                    stream, start?.ToString() ?? "first", declareOk.MessageCount);

                var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.UnregisteredAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var offset = Convert.ToInt64(ea.BasicProperties.Headers["x-stream-offset"]);
                        var rawBatch = JsonSerializer.Deserialize<List<HotStreamMessageEnvelope>>(ea.Body.Span) ?? [];
                        var inserts = rawBatch.Where(x => x.Operation == "Insert").ToList();
                        if (inserts.Count > 0)
                        {
                            foreach (var group in inserts.GroupBy(x => x.SessionId))
                            {
                                await FlushSessionBatchAsync(group.Key, group.ToList(), token);
                            }
                        }

                        using var checkpointScope = serviceScopeFactory.CreateScope();
                        var sp = checkpointScope.ServiceProvider;
                        using var save = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
                        await sp.GetRequiredService<IIdWatermarkRepository>().SaveOffsetAsync(stream, offset, token);
                        await save.CompleteAsync(token);
                        await channel.BasicAckAsync(ea.DeliveryTag, false, token);
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        logger.LogError(ex, "HotMessageDbFlusherWorker failed processing delivery on stream {Stream}; restarting from checkpoint.", stream);
                        stopped.TrySetException(ex);
                    }
                };

                await channel.BasicConsumeAsync(
                    stream,
                    autoAck: false,
                    consumerTag: $"flusher-p{partition}-{Environment.MachineName}",
                    noLocal: false,
                    exclusive: false,
                    arguments: new Dictionary<string, object> { ["x-stream-offset"] = (object?)start ?? "first" },
                    consumer: consumer,
                    cancellationToken: token);

                await stopped.Task.WaitAsync(token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError(ex, "Stream {Stream} stopped. Resuming from SQL checkpoint.", stream);
            }

            await Task.Delay(3000, token);
        }
    }

    private async Task FlushSessionBatchAsync(Guid sessionId, List<HotStreamMessageEnvelope> envelopes, CancellationToken token)
    {
        var ordered = envelopes.OrderBy(x => x.SessionSeq).ToList();
        try
        {
            await FlushSessionBatchCoreAsync(sessionId, ordered, token);
        }
        catch (Exception ex) when (IsDuplicateKeyException(ex))
        {
            logger.LogWarning(
                ex,
                "HotMessageDbFlusherWorker detected duplicate key in batch for SessionId={SessionId} (Count={Count}); falling back to item-by-item idempotent flush.",
                sessionId,
                ordered.Count);

            foreach (var env in ordered)
            {
                try
                {
                    await FlushSessionBatchCoreAsync(sessionId, [env], token);
                }
                catch (Exception itemEx) when (IsDuplicateKeyException(itemEx))
                {
                    logger.LogDebug(
                        "Skipping already persisted hot message Id={MessageId}, SessionSeq={SessionSeq}, SessionId={SessionId}.",
                        env.MessageId,
                        env.SessionSeq,
                        sessionId);
                }
            }
        }
    }

    private static bool IsDuplicateKeyException(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            var numberProp = current.GetType().GetProperty("Number");
            if (numberProp?.GetValue(current) is int number && (number == 2627 || number == 2601))
            {
                return true;
            }
        }
        return false;
    }

    private async Task FlushSessionBatchCoreAsync(Guid sessionId, List<HotStreamMessageEnvelope> ordered, CancellationToken token)
    {
        using var scope = serviceScopeFactory.CreateScope();
        var sp = scope.ServiceProvider;
        using var tenant = sp.GetRequiredService<ICurrentTenant>().Change(ordered[0].TenantId);
        using var uow = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true, isTransactional: true);
        uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
        uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.SkipMessageSentPublishItemKey] = true;

        var repo = sp.GetRequiredService<IMessageRepository>();
        var sessionRepo = sp.GetRequiredService<ISessionRepository>();
        var settingRepo = sp.GetRequiredService<ISessionUnitSettingRepository>();

        var ids = ordered.Select(b => b.MessageId).ToArray();
        var seqs = ordered.Select(b => b.SessionSeq).Distinct().ToArray();
        var existingRows = await repo.GetListAsync(
            x => x.SessionId == sessionId && (ids.Contains(x.Id) || seqs.Contains(x.SessionSeq)),
            includeDetails: false,
            cancellationToken: token);
        var existingIds = existingRows.Select(x => x.Id).ToHashSet();
        var existingSeqs = existingRows.Select(x => x.SessionSeq).ToHashSet();

        var toInsert = new List<Message>(ordered.Count);
        var maxSeq = 0L;
        var lastId = 0L;

        foreach (var env in ordered)
        {
            if (env.SessionSeq > maxSeq)
            {
                maxSeq = env.SessionSeq;
                lastId = env.MessageId;
            }
            if (!existingIds.Contains(env.MessageId) && !existingSeqs.Contains(env.SessionSeq))
            {
                toInsert.Add(Message.RestoreHotMessage(env));
                existingIds.Add(env.MessageId);
                existingSeqs.Add(env.SessionSeq);
            }
        }

        if (toInsert.Count > 0)
        {
            await repo.InsertManyAsync(toInsert, autoSave: true, cancellationToken: token);

            var quoteIds = toInsert
                .Where(x => !string.IsNullOrWhiteSpace(x.QuotePath))
                .SelectMany(x => x.QuotePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
                .Select(s => long.TryParse(s, out var qid) ? qid : 0L)
                .Where(qid => qid > 0)
                .Distinct()
                .ToList();
            if (quoteIds.Count > 0)
            {
                await repo.IncrementQuoteCountAsync(quoteIds);
            }

            var senderLatest = toInsert
                .Where(x => x.SenderSessionUnitId.HasValue)
                .GroupBy(x => x.SenderSessionUnitId!.Value)
                .Select(g => g.MaxBy(x => x.SessionSeq)!)
                .Select(x => (x.SenderSessionUnitId!.Value, sessionId, x.Id, x.SessionSeq, x.CreationTime))
                .ToList();
            if (senderLatest.Count > 0)
            {
                await settingRepo.UpdateLastSendsAsync(senderLatest, token);
            }
        }

        if (maxSeq > 0 && lastId > 0)
        {
            await sessionRepo.AdvanceLastMessageStateAsync(sessionId, maxSeq, lastId, token);
        }

        await uow.CompleteAsync(token);

        if (maxSeq > 0 && lastId > 0)
        {
            await hotWindowStore.AdvanceFlushedSeqAsync(sessionId, maxSeq, lastId, token);
        }
    }
}
