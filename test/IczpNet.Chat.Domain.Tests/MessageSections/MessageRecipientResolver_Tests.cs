using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.SessionUnits;
using NSubstitute;
using Xunit;

namespace IczpNet.Chat.MessageSections;

public class MessageRecipientResolver_Tests
{
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly Guid _sender = Guid.NewGuid();
    private readonly Guid _receiver = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private readonly ISessionUnitCacheManager _units = Substitute.For<ISessionUnitCacheManager>();
    private readonly IOnlineManager _online = Substitute.For<IOnlineManager>();
    private readonly IMessageChangeRepository _messages = Substitute.For<IMessageChangeRepository>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Private_send_and_forward_only_reach_the_permitted_scopes(bool forwarded)
    {
        _units.GetManyAsync(Arg.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { _sender, _receiver })),
                Arg.Any<CancellationToken>())
            .Returns(new[] { Cached(_sender, 1), Cached(_receiver, 2) });
        _online.GetDevicesAsync(Arg.Any<List<long>>(), Arg.Any<CancellationToken>()).Returns(Devices());
        _messages.GetVisibleRecipientsAsync(_sessionId, 10, Arg.Is<List<Guid>>(ids => ids.SequenceEqual(new[] { _sender, _receiver })),
            Arg.Any<CancellationToken>()).Returns(new List<Guid> { _sender, _receiver });

        var notification = CreateNotification(forwarded ? CommandConsts.MessageForwarded : CommandConsts.MessageCreated);
        notification.Message.IsPrivate = true;
        var result = await new MessageRecipientResolver(_units, _online, _messages).ResolveOnlineAsync(notification);

        Assert.Equal(2, result.Count);
        Assert.Equal(_sender, Assert.Single(result["sender-node"]).SessionUnitId);
        Assert.Equal(_receiver, Assert.Single(result["shared-connection"]).SessionUnitId);
        Assert.DoesNotContain("other-node", result.Keys);
    }

    [Fact]
    public async Task Delayed_public_message_respects_authoritative_recipient_decision()
    {
        _units.GetMembersAsync(_sessionId).Returns(new[]
        {
            new MemberModel { Id = _sender, OwnerId = 1 },
            new MemberModel { Id = _receiver, OwnerId = 2 },
            new MemberModel { Id = _other, OwnerId = 3 }
        });
        _online.GetDevicesAsync(Arg.Any<List<long>>(), Arg.Any<CancellationToken>()).Returns(Devices());
        _messages.GetVisibleRecipientsAsync(_sessionId, 10, Arg.Any<List<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _sender }, new List<Guid>());

        var resolver = new MessageRecipientResolver(_units, _online, _messages);
        var notification = CreateNotification(CommandConsts.MessageCreated);

        Assert.Equal("sender-node", Assert.Single(await resolver.ResolveOnlineAsync(notification)).Key);
        Assert.Empty(await resolver.ResolveOnlineAsync(notification));
    }

    [Fact]
    public async Task Personal_clear_without_target_does_not_fall_back_to_the_room()
    {
        var notification = CreateNotification(CommandConsts.MessageCleared);
        var result = await new MessageRecipientResolver(_units, _online, _messages).ResolveOnlineAsync(notification);

        Assert.Empty(result);
        await _online.DidNotReceiveWithAnyArgs().GetDevicesAsync(default!);
    }

    private SendMessageToClientDistributedEto CreateNotification(string command) => new()
    {
        Command = command,
        MessageId = 10,
        Message = new MessageInfo<object>
        {
            Id = 10, SessionId = _sessionId, SenderSessionUnitId = _sender, ReceiverSessionUnitId = _receiver
        }
    };

    private KeyValuePair<Guid, SessionUnitCacheItem> Cached(Guid id, long ownerId) =>
        new(id, new SessionUnitCacheItem { Id = id, SessionId = _sessionId, OwnerId = ownerId });

    private static Dictionary<long, IEnumerable<DeviceModel>> Devices() => new()
    {
        [1] = [new() { OwnerId = 1, ConnectionId = "sender-node" }],
        [2] = [new() { OwnerId = 2, ConnectionId = "shared-connection" }],
        [3] = [new() { OwnerId = 3, ConnectionId = "shared-connection" }, new() { OwnerId = 3, ConnectionId = "other-node" }]
    };
}
