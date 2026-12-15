using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

public sealed class HotStreamMessageEnvelope
{
    public bool Journaled { get; set; }
    public ChatObjectTypeEnums? SenderType { get; set; }
    public ChatObjectTypeEnums? ReceiverType { get; set; }
    public string StoredContentJson { get; set; }
    public string Operation { get; set; } = "Insert"; // Insert | Rollback | SelfDelete
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; set; }
    public Guid? SenderSessionUnitId { get; set; }
    public long? SenderId { get; set; }
    public Guid? ReceiverSessionUnitId { get; set; }
    public long? ReceiverId { get; set; }
    public Guid? CreatorId { get; set; }
    public long MessageId { get; set; }
    public long SessionSeq { get; set; }
    public string ClientMessageId { get; set; }
    public string ShortId { get; set; }
    public MessageTypes MessageType { get; set; }
    public DateTime CreationTime { get; set; }
    public bool IsPrivate { get; set; }
    public long? QuoteMessageId { get; set; }
    public string QuotePath { get; set; }
    public long? ForwardMessageId { get; set; }
    public string ForwardPath { get; set; }
    public bool IsRemindAll { get; set; }
    public List<Guid> ReminderIds { get; set; } = [];
    public List<Guid> FollowerIds { get; set; } = [];
    public string ContentJson { get; set; }
    public DateTime? RollbackTime { get; set; }
}

public interface IMessageStreamIngestor
{
    int PartitionCount { get; }
    int GetPartition(Guid sessionId);
    string GetStreamName(int partition);
    Task PublishBatchAsync(Guid sessionId, IReadOnlyList<HotStreamMessageEnvelope> envelopes, CancellationToken cancellationToken = default);
    Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// RabbitMQ 4.1.4 分区持久化流（x-queue-type: stream）接入器，开启 Publisher Confirms 防丢确认
/// </summary>
public sealed class RabbitMqMessageStreamIngestor(
    IConfiguration configuration,
    IOptions<MessageOptions> messageOptions,
    ILogger<RabbitMqMessageStreamIngestor> logger)
    : IMessageStreamIngestor, ISingletonDependency, IAsyncDisposable
{
    private sealed class PartitionSlot
    {
        public readonly SemaphoreSlim Gate = new(1, 1);
        public IChannel Channel;
        public bool Declared;
    }

    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly PartitionSlot[] _slots = System.Linq.Enumerable.Range(0, Math.Max(1, messageOptions.Value.StreamPartitionCount))
        .Select(_ => new PartitionSlot())
        .ToArray();
    private IConnection _connection;

    public int PartitionCount => Math.Max(1, messageOptions.Value.StreamPartitionCount);

    public int GetPartition(Guid sessionId)
    {
        var bytes = sessionId.ToByteArray();
        var hash = BitConverter.ToUInt32(bytes, 0) ^ BitConverter.ToUInt32(bytes, 4) ^
                   BitConverter.ToUInt32(bytes, 8) ^ BitConverter.ToUInt32(bytes, 12);
        return (int)(hash % (uint)PartitionCount);
    }

    public string GetStreamName(int partition) => $"chat.msg.ingest.p{partition}";

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is { IsOpen: true }) return _connection;

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;

            var section = configuration.GetSection("RabbitMQ:Connections:Default");
            var host = section["HostName"] ?? configuration["RabbitMQ:HostName"] ?? "localhost";
            var port = int.TryParse(section["Port"] ?? configuration["RabbitMQ:Port"], out var p) ? p : 5672;
            var user = section["UserName"] ?? configuration["RabbitMQ:UserName"] ?? "guest";
            var pass = section["Password"] ?? configuration["RabbitMQ:Password"] ?? "guest";
            var vhost = section["VirtualHost"] ?? configuration["RabbitMQ:VirtualHost"] ?? "/";

            var factory = new ConnectionFactory
            {
                HostName = host,
                Port = port,
                UserName = user,
                Password = pass,
                VirtualHost = vhost,
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true
            };

            _connection = await factory.CreateConnectionAsync($"chat-stream-{Environment.MachineName}", cancellationToken);
            return _connection;
        }
        finally
        {
            _connectGate.Release();
        }
    }

    public async Task PublishBatchAsync(
        Guid sessionId,
        IReadOnlyList<HotStreamMessageEnvelope> envelopes,
        CancellationToken cancellationToken = default)
    {
        if (envelopes.Count == 0) return;

        var partition = GetPartition(sessionId);
        var streamName = GetStreamName(partition);
        var slot = _slots[partition];
        var props = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json"
        };
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(envelopes);

        await slot.Gate.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (slot.Channel is not { IsOpen: true })
                {
                    if (slot.Channel != null)
                    {
                        await slot.Channel.DisposeAsync();
                        slot.Channel = null;
                    }
                    slot.Declared = false;
                    var conn = await GetConnectionAsync(cancellationToken);
                    slot.Channel = await conn.CreateChannelAsync(
                        new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                        cancellationToken);
                }

                try
                {
                    if (!slot.Declared)
                    {
                        await slot.Channel.QueueDeclareAsync(
                            queue: streamName,
                            durable: true,
                            exclusive: false,
                            autoDelete: false,
                            arguments: new Dictionary<string, object>
                            {
                                ["x-queue-type"] = "stream",
                                ["x-max-age"] = "1D"
                            },
                            cancellationToken: cancellationToken);
                        slot.Declared = true;
                    }

                    await slot.Channel.BasicPublishAsync(
                        exchange: string.Empty,
                        routingKey: streamName,
                        mandatory: true,
                        basicProperties: props,
                        body: payloadBytes,
                        cancellationToken: cancellationToken);
                    break;
                }
                catch when (attempt == 1)
                {
                    if (slot.Channel != null)
                    {
                        await slot.Channel.DisposeAsync();
                        slot.Channel = null;
                    }
                }
            }
        }
        finally
        {
            slot.Gate.Release();
        }

        logger.LogDebug("Published {Count} hot stream envelopes to {Stream} for session {SessionId}",
            envelopes.Count, streamName, sessionId);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var slot in _slots)
        {
            if (slot.Channel != null)
            {
                await slot.Channel.DisposeAsync();
                slot.Channel = null;
            }
            slot.Gate.Dispose();
        }
        if (_connection != null)
        {
            await _connection.DisposeAsync();
        }
        _connectGate.Dispose();
    }
}
