using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.MessageSections.Messages;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.DistributedEventHandlers;

public sealed class NodeDirectDeliverTarget
{
    public List<CommandPayload.ScopeUnit> Scopes { get; set; } = [];
    public List<string> ConnectionIds { get; set; } = [];
}

public sealed class NodeDirectDeliverEnvelope
{
    public string Command { get; set; }
    public SendMessageToClientDistributedEto Payload { get; set; }
    public bool IsLargeGroupBatch { get; set; }
    public List<NodeDirectDeliverTarget> Targets { get; set; } = [];
}

/// <summary>
/// 按连接所在节点 Host 直推消息的跨节点路由总线，绕开 SignalR Redis Backplane 全节点广播。
/// </summary>
public interface INodeDirectDeliverBus
{
    bool IsEnabled { get; }

    Task PublishToHostAsync(
        string host,
        NodeDirectDeliverEnvelope envelope,
        CancellationToken cancellationToken = default);
}

public sealed class NullNodeDirectDeliverBus : INodeDirectDeliverBus
{
    public bool IsEnabled => false;

    public Task PublishToHostAsync(
        string host,
        NodeDirectDeliverEnvelope envelope,
        CancellationToken cancellationToken = default) => Task.CompletedTask;
}
