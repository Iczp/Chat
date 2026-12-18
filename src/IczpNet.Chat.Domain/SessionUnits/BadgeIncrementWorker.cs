using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace IczpNet.Chat.SessionUnits;

/// <summary>
/// 独立消费 chat-badge-v1 队列，并发进入 SessionUnitCacheManager.BatchIncrementAsync 触发大群微批合并。
/// </summary>
public sealed class BadgeIncrementWorker(
    IConfiguration configuration,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<BadgeIncrementWorker> logger) : BackgroundService
{
    private const ushort DispatchConcurrency = 32;
    private const ushort PrefetchCount = 64;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("BadgeIncrementWorker starting on queue {Queue} (concurrency={Concurrency}).",
            RabbitMqBadgeIncrementQueue.QueueName, DispatchConcurrency);

        var factory = RabbitMqBadgeIncrementQueue.CreateFactory(configuration, DispatchConcurrency);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var conn = await factory.CreateConnectionAsync($"chat-badge-sub-{Environment.MachineName}", stoppingToken);
                await using var channel = await conn.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(
                    queue: RabbitMqBadgeIncrementQueue.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);
                await channel.BasicQosAsync(0, PrefetchCount, false, stoppingToken);

                var ackGate = new SemaphoreSlim(1, 1);
                var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.UnregisteredAsync += (_, _) => { stopped.TrySetResult(); return Task.CompletedTask; };
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var env = JsonSerializer.Deserialize<BadgeIncrementEnvelope>(ea.Body.Span);
                        if (env?.Message != null)
                        {
                            using var scope = serviceScopeFactory.CreateScope();
                            var unitManager = scope.ServiceProvider.GetRequiredService<ISessionUnitManager>();
                            await unitManager.LoadMembersIfNotExistsAsync(env.Message.SessionId);
                            var cacheManager = scope.ServiceProvider.GetRequiredService<ISessionUnitCacheManager>();
                            await cacheManager.BatchIncrementAsync(env.Message, env.ReminderIds ?? [], env.FollowerIds ?? []);
                        }

                        await ackGate.WaitAsync(stoppingToken);
                        try
                        {
                            if (channel.IsOpen)
                            {
                                await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                            }
                        }
                        finally
                        {
                            ackGate.Release();
                        }
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "BadgeIncrementWorker failed processing deliveryTag={Tag}; requeuing.", ea.DeliveryTag);
                        await ackGate.WaitAsync(stoppingToken);
                        try
                        {
                            if (channel.IsOpen)
                            {
                                await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true, stoppingToken);
                            }
                        }
                        catch { /* ignore */ }
                        finally
                        {
                            ackGate.Release();
                        }
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: RabbitMqBadgeIncrementQueue.QueueName,
                    autoAck: false,
                    consumerTag: $"badge-{Environment.MachineName}",
                    noLocal: false,
                    exclusive: false,
                    arguments: null,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                await stopped.Task.WaitAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "BadgeIncrementWorker connection stopped; reconnecting in 3s.");
            }

            await Task.Delay(3000, stoppingToken);
        }
    }
}
