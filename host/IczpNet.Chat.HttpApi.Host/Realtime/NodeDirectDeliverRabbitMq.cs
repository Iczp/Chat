using IczpNet.Chat.ChatHubs;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.DistributedEventHandlers;
using IczpNet.Chat.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.Realtime;

/// <summary>
/// 使用独立 Direct Exchange (chat.realtime.direct) 按节点 Host 路由 key=node.&lt;Host&gt; 发布直推批次。
/// </summary>
public sealed class RabbitMqNodeDirectDeliverBus(
    IConfiguration configuration,
    ILogger<RabbitMqNodeDirectDeliverBus> logger) : INodeDirectDeliverBus, IAsyncDisposable
{
    public const string ExchangeName = "chat.realtime.direct";

    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _publishGate = new(1, 1);
    private IConnection _connection;
    private IChannel _channel;
    private bool _declared;

    public bool IsEnabled => true;

    internal static ConnectionFactory CreateFactory(IConfiguration configuration, ushort dispatchConcurrency = 1)
    {
        var section = configuration.GetSection("RabbitMQ:Connections:Default");
        var host = section["HostName"] ?? configuration["RabbitMQ:HostName"] ?? "localhost";
        var port = int.TryParse(section["Port"] ?? configuration["RabbitMQ:Port"], out var p) ? p : 5672;
        var user = section["UserName"] ?? configuration["RabbitMQ:UserName"] ?? "guest";
        var pass = section["Password"] ?? configuration["RabbitMQ:Password"] ?? "guest";
        var vhost = section["VirtualHost"] ?? configuration["RabbitMQ:VirtualHost"] ?? "/";

        return new ConnectionFactory
        {
            HostName = host,
            Port = port,
            UserName = user,
            Password = pass,
            VirtualHost = vhost,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            ConsumerDispatchConcurrency = dispatchConcurrency
        };
    }

    public async Task PublishToHostAsync(
        string host,
        NodeDirectDeliverEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(host) || envelope?.Targets == null || envelope.Targets.Count == 0)
        {
            return;
        }

        var body = JsonSerializer.SerializeToUtf8Bytes(envelope);
        var props = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Transient,
            ContentType = "application/json"
        };
        var routingKey = $"node.{host}";

        await _publishGate.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (_channel is not { IsOpen: true })
                {
                    await ResetChannelAsync(cancellationToken);
                }

                try
                {
                    await _channel!.BasicPublishAsync(
                        exchange: ExchangeName,
                        routingKey: routingKey,
                        mandatory: false,
                        basicProperties: props,
                        body: body,
                        cancellationToken: cancellationToken);
                    return;
                }
                catch (Exception ex) when (attempt == 1)
                {
                    logger.LogWarning(ex, "RabbitMqNodeDirectDeliverBus publish failed for host {Host}; reconnecting.", host);
                    await CloseChannelAsync();
                }
            }
        }
        finally
        {
            _publishGate.Release();
        }
    }

    private async Task ResetChannelAsync(CancellationToken cancellationToken)
    {
        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_channel is { IsOpen: true })
            {
                return;
            }

            await CloseChannelAsync();
            if (_connection is not { IsOpen: true })
            {
                if (_connection != null)
                {
                    await _connection.DisposeAsync();
                    _connection = null;
                }
                _connection = await CreateFactory(configuration).CreateConnectionAsync(cancellationToken);
            }

            _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            if (!_declared)
            {
                await _channel.ExchangeDeclareAsync(
                    exchange: ExchangeName,
                    type: ExchangeType.Direct,
                    durable: false,
                    autoDelete: false,
                    cancellationToken: cancellationToken);
                _declared = true;
            }
        }
        finally
        {
            _connectGate.Release();
        }
    }

    private async Task CloseChannelAsync()
    {
        if (_channel != null)
        {
            try
            {
                await _channel.CloseAsync();
                await _channel.DisposeAsync();
            }
            catch
            {
            }
            _channel = null;
            _declared = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseChannelAsync();
        if (_connection != null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
        _connectGate.Dispose();
        _publishGate.Dispose();
    }
}

/// <summary>
/// 消费本节点专属直推队列 chat-api-v1.node.&lt;Host&gt;，直接写入本地 WebSocket 连接，绕开 Redis Backplane。
/// </summary>
public sealed class NodeDirectDeliverWorker(
    IConfiguration configuration,
    ICurrentHosted currentHosted,
    ICallerContextManager callerContextManager,
    IHubContext<ChatHub, IChatClient> hubContext,
    ILogger<NodeDirectDeliverWorker> logger) : BackgroundService
{
    private const ushort DispatchConcurrency = 16;
    private const ushort PrefetchCount = 128;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var host = currentHosted.Name;
        var queueName = $"chat-api-v1.node.{host}";
        var routingKey = $"node.{host}";

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection connection = null;
            IChannel channel = null;
            try
            {
                connection = await RabbitMqNodeDirectDeliverBus.CreateFactory(configuration, DispatchConcurrency)
                    .CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.ExchangeDeclareAsync(
                    exchange: RabbitMqNodeDirectDeliverBus.ExchangeName,
                    type: ExchangeType.Direct,
                    durable: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: queueName,
                    durable: false,
                    exclusive: false,
                    autoDelete: true,
                    cancellationToken: stoppingToken);

                await channel.QueueBindAsync(
                    queue: queueName,
                    exchange: RabbitMqNodeDirectDeliverBus.ExchangeName,
                    routingKey: routingKey,
                    cancellationToken: stoppingToken);

                await channel.BasicQosAsync(0, PrefetchCount, global: false, cancellationToken: stoppingToken);

                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    try
                    {
                        var envelope = JsonSerializer.Deserialize<NodeDirectDeliverEnvelope>(ea.Body.Span);
                        if (envelope?.Targets != null && envelope.Targets.Count > 0)
                        {
                            await DeliverLocalAsync(envelope, stoppingToken);
                        }
                        await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(ex, "NodeDirectDeliverWorker failed delivering batch on {Queue}; acking to avoid poison loop.", queueName);
                        await channel.BasicAckAsync(ea.DeliveryTag, false, stoppingToken);
                    }
                };
                channel.ChannelShutdownAsync += (_, _) =>
                {
                    closed.TrySetResult();
                    return Task.CompletedTask;
                };

                await channel.BasicConsumeAsync(
                    queue: queueName,
                    autoAck: false,
                    consumerTag: $"direct-{host}",
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                logger.LogInformation("NodeDirectDeliverWorker started on queue={Queue} routingKey={RoutingKey}", queueName, routingKey);
                await closed.Task.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "NodeDirectDeliverWorker connection error on {Queue}; retrying in 2s.", queueName);
            }
            finally
            {
                if (channel != null)
                {
                    try { await channel.DisposeAsync(); } catch { }
                }
                if (connection != null)
                {
                    try { await connection.DisposeAsync(); } catch { }
                }
            }

            await Task.Delay(2000, stoppingToken);
        }
    }

    private async Task DeliverLocalAsync(NodeDirectDeliverEnvelope envelope, CancellationToken cancellationToken)
    {
        var items = new List<(string ConnectionId, CommandPayload Payload)>();
        foreach (var target in envelope.Targets)
        {
            if (target.ConnectionIds == null || target.ConnectionIds.Count == 0)
            {
                continue;
            }

            var commandPayload = new CommandPayload
            {
                Command = envelope.Command,
                Payload = envelope.Payload,
                Scopes = target.Scopes ?? []
            };

            foreach (var connId in target.ConnectionIds)
            {
                if (callerContextManager.IsLocalConnection(connId))
                {
                    items.Add((connId, commandPayload));
                }
            }
        }

        if (items.Count == 0)
        {
            return;
        }

        await Parallel.ForEachAsync(
            items,
            new ParallelOptions { MaxDegreeOfParallelism = 32, CancellationToken = cancellationToken },
            async (item, _) =>
            {
                try
                {
                    // Clients.Client(connId) hits local _connections in RedisHubLifetimeManager with zero Redis Pub/Sub.
                    await hubContext.Clients.Client(item.ConnectionId).ReceivedMessage(item.Payload);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "Local direct push failed for conn={ConnectionId}", item.ConnectionId);
                }
            });
    }
}
