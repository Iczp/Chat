using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.SessionUnits;

public sealed class BadgeIncrementEnvelope
{
    public MessageCacheItem Message { get; set; }
    public List<Guid> ReminderIds { get; set; } = [];
    public List<Guid> FollowerIds { get; set; } = [];
}

public interface IBadgeIncrementQueue
{
    Task EnqueueAsync(
        MessageCacheItem message,
        List<Guid> reminderIds,
        List<Guid> followerIds,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 独立于 MessageSentEto 的 RabbitMQ 角标增量队列（chat-badge-v1），避免大群写扩散阻塞实时消息推送。
/// </summary>
public sealed class RabbitMqBadgeIncrementQueue(
    IConfiguration configuration,
    ILogger<RabbitMqBadgeIncrementQueue> logger)
    : IBadgeIncrementQueue, ISingletonDependency, IAsyncDisposable
{
    public const string QueueName = "chat-badge-v1";

    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _publishGate = new(1, 1);
    private IConnection _connection;
    private IChannel _channel;
    private bool _declared;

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

    public async Task EnqueueAsync(
        MessageCacheItem message,
        List<Guid> reminderIds,
        List<Guid> followerIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(new BadgeIncrementEnvelope
        {
            Message = message,
            ReminderIds = reminderIds ?? [],
            FollowerIds = followerIds ?? []
        });
        var props = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json"
        };

        await _publishGate.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (_channel is not { IsOpen: true })
                {
                    await ResetChannelAsync();
                    var conn = await EnsureConnectionAsync(cancellationToken);
                    _channel = await conn.CreateChannelAsync(
                        new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                        cancellationToken);
                    _declared = false;
                }

                try
                {
                    if (!_declared)
                    {
                        await _channel.QueueDeclareAsync(
                            queue: QueueName,
                            durable: true,
                            exclusive: false,
                            autoDelete: false,
                            arguments: null,
                            cancellationToken: cancellationToken);
                        _declared = true;
                    }

                    await _channel.BasicPublishAsync(
                        exchange: string.Empty,
                        routingKey: QueueName,
                        mandatory: true,
                        basicProperties: props,
                        body: payloadBytes,
                        cancellationToken: cancellationToken);
                    return;
                }
                catch when (attempt == 1)
                {
                    logger.LogWarning("Retrying RabbitMQ publish to {Queue} for MessageId={MessageId}.", QueueName, message.Id);
                    await ResetChannelAsync();
                }
            }
        }
        finally
        {
            _publishGate.Release();
        }
    }

    private async Task<IConnection> EnsureConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true }) return _connection;

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;
            var factory = CreateFactory(configuration);
            _connection = await factory.CreateConnectionAsync($"chat-badge-pub-{Environment.MachineName}", cancellationToken);
            return _connection;
        }
        finally
        {
            _connectGate.Release();
        }
    }

    private async Task ResetChannelAsync()
    {
        _declared = false;
        if (_channel != null)
        {
            try { await _channel.DisposeAsync(); } catch { /* ignore */ }
            _channel = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetChannelAsync();
        if (_connection != null)
        {
            try { await _connection.DisposeAsync(); } catch { /* ignore */ }
            _connection = null;
        }
        _publishGate.Dispose();
        _connectGate.Dispose();
    }
}
