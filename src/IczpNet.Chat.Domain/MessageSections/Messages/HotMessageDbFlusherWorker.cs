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

        logger.LogInformation("HotMessageDbFlusherWorker starting across {Partitions} RabbitMQ stream partitions.",
            streamIngestor.PartitionCount);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var conn = await streamIngestor.GetConnectionAsync(stoppingToken);
                var channels = new List<IChannel>(streamIngestor.PartitionCount);
                for (var p = 0; p < streamIngestor.PartitionCount; p++)
                {
                    var partition = p;
                    var streamName = streamIngestor.GetStreamName(partition);
                    var channel = await conn.CreateChannelAsync(cancellationToken: stoppingToken);
                    await channel.QueueDeclareAsync(
                        queue: streamName,
                        durable: true,
                        exclusive: false,
                        autoDelete: false,
                        arguments: new Dictionary<string, object>
                        {
                            ["x-queue-type"] = "stream",
                            ["x-max-age"] = "1D"
                        },
                        cancellationToken: stoppingToken);
                    await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 64, global: false, cancellationToken: stoppingToken);

                    var consumer = new AsyncEventingBasicConsumer(channel);
                    consumer.ReceivedAsync += async (_, ea) =>
                    {
                        try
                        {
                            var envelopes = JsonSerializer.Deserialize<List<HotStreamMessageEnvelope>>(ea.Body.Span) ?? [];
                            if (envelopes.Count > 0)
                            {
                                await FlushEnvelopesAsync(envelopes, stoppingToken);
                            }
                            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            logger.LogError(ex, "HotMessageDbFlusherWorker failed processing delivery on stream {Stream}; requeuing.", streamName);
                            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                        }
                    };

                    await channel.BasicConsumeAsync(
                        queue: streamName,
                        autoAck: false,
                        consumerTag: $"flusher-p{partition}-{Environment.MachineName}",
                        noLocal: false,
                        exclusive: false,
                        arguments: new Dictionary<string, object> { ["x-stream-offset"] = "next" },
                        consumer: consumer,
                        cancellationToken: stoppingToken);

                    channels.Add(channel);
                }

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "HotMessageDbFlusherWorker connection loop interrupted; retrying in 3s.");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    internal async Task FlushEnvelopesAsync(List<HotStreamMessageEnvelope> envelopes, CancellationToken cancellationToken)
    {
        foreach (var group in envelopes.Where(x => x.Operation == "Insert").GroupBy(x => x.SessionId))
        {
            var sessionId = group.Key;
            var batch = group.OrderBy(x => x.SessionSeq).ToList();
            var maxSeq = batch[^1].SessionSeq;
            var lastId = batch[^1].MessageId;

            using var scope = serviceScopeFactory.CreateScope();
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var messageRepo = scope.ServiceProvider.GetRequiredService<IMessageRepository>();
            var sessionRepo = scope.ServiceProvider.GetRequiredService<ISessionRepository>();
            var settingRepo = scope.ServiceProvider.GetRequiredService<ISessionUnitSettingRepository>();

            using (var uow = uowManager.Begin(requiresNew: true, isTransactional: true))
            {
                uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;

                var existingIds = (await messageRepo.GetListAsync(
                    x => x.SessionId == sessionId && batch.Select(b => b.MessageId).Contains(x.Id),
                    includeDetails: false,
                    cancellationToken: cancellationToken))
                    .Select(x => x.Id)
                    .ToHashSet();

                var toInsert = new List<Message>(batch.Count);
                foreach (var env in batch)
                {
                    if (existingIds.Contains(env.MessageId)) continue;

                    var msg = new Message(new SessionUnitCacheItem
                    {
                        Id = env.SenderSessionUnitId ?? Guid.Empty,
                        SessionId = sessionId,
                        OwnerId = env.SenderId ?? 0,
                        DestinationId = env.ReceiverId
                    }, env.CreatorId)
                    {
                        CreationTime = env.CreationTime,
                        ClientMessageId = env.ClientMessageId,
                    };
                    msg.SetId(env.MessageId);
                    msg.SetSessionSeq(env.SessionSeq);
                    msg.SetShortId(env.ShortId);
                    msg.SetMessageType(env.MessageType);
                    if (env.IsPrivate && env.ReceiverSessionUnitId.HasValue)
                    {
                        msg.SetPrivateMessage(env.ReceiverSessionUnitId.Value);
                    }
                    if (env.IsRemindAll)
                    {
                        msg.SetRemindAll();
                    }
                    if (env.ReminderIds.Count > 0)
                    {
                        msg.SetReminder(env.ReminderIds, Enums.ReminderTypes.Normal);
                    }
                    if (env.FollowerIds.Count > 0)
                    {
                        msg.SetFollowerIds(env.FollowerIds);
                    }
                    toInsert.Add(msg);
                }

                if (toInsert.Count > 0)
                {
                    await messageRepo.InsertManyAsync(toInsert, autoSave: true, cancellationToken: cancellationToken);
                    await sessionRepo.AdvanceLastMessageStateAsync(sessionId, maxSeq, lastId, cancellationToken);
                    await settingRepo.UpdateLastSendsAsync(
                        batch.Where(x => x.SenderSessionUnitId.HasValue)
                            .GroupBy(x => x.SenderSessionUnitId!.Value)
                            .Select(g => g.MaxBy(x => x.SessionSeq)!)
                            .Select(x => (x.SenderSessionUnitId!.Value, sessionId, x.MessageId, x.SessionSeq, x.CreationTime))
                            .ToList(),
                        cancellationToken);
                }

                await uow.CompleteAsync(cancellationToken);
            }

            await hotWindowStore.AdvanceFlushedSeqAsync(sessionId, maxSeq, lastId, cancellationToken);
        }
    }
}
