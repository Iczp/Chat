using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageSections.Messages.Dtos;
using IczpNet.Chat.MessageServices;
using IczpNet.Chat.SessionUnits;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Threading;
using Volo.Abp.Users;
using Xunit;

namespace IczpNet.Chat;

public class MessageSeqWindow_Tests
{
    private sealed class SeqReader
    {
        public MessageAppService Service { get; }
        public IMessageChangeRepository ChangeRepository { get; }
        public IMessageManager Manager { get; }
        public SessionUnit Unit { get; }

        public SeqReader(long ownerId = 1)
        {
            var constructor = typeof(MessageAppService).GetConstructors().Single();
            var arguments = constructor.GetParameters().Select(x => Substitute.For([x.ParameterType], [])).ToArray();
            Service = (MessageAppService)constructor.Invoke(arguments);
            Manager = arguments.OfType<IMessageManager>().Single();

            var unit = (SessionUnit)Activator.CreateInstance(typeof(SessionUnit), true)!;
            typeof(SessionUnit).GetProperty(nameof(SessionUnit.Id))!.SetValue(unit, Guid.NewGuid());
            typeof(SessionUnit).GetProperty(nameof(SessionUnit.SessionId))!.SetValue(unit, Guid.NewGuid());
            typeof(SessionUnit).GetProperty(nameof(SessionUnit.OwnerId))!.SetValue(unit, ownerId);
            var setting = (IczpNet.Chat.SessionUnitSettings.SessionUnitSetting)Activator.CreateInstance(typeof(IczpNet.Chat.SessionUnitSettings.SessionUnitSetting), true)!;
            typeof(SessionUnit).GetProperty(nameof(SessionUnit.Setting))!.SetValue(unit, setting);
            Unit = unit;

            ChangeRepository = Substitute.For<IMessageChangeRepository>();

            var lazy = Substitute.For<IAbpLazyServiceProvider>();
            var unitManager = Substitute.For<ISessionUnitManager>();
            unitManager.GetAsync(Unit.Id).Returns(Unit);
            lazy.LazyGetRequiredService<ISessionUnitManager>().Returns(unitManager);
            var authorization = Substitute.For<IAbpAuthorizationService>();
            authorization.AuthorizeAsync(Arg.Any<object>(), Arg.Any<string>()).Returns(AuthorizationResult.Success());
            lazy.LazyGetRequiredService<IAuthorizationService>().Returns(authorization);
            var currentUser = Substitute.For<ICurrentUser>();
            var userId = Guid.NewGuid();
            currentUser.Id.Returns(userId);
            lazy.LazyGetRequiredService<ICurrentUser>().Returns(currentUser);

            var objects = Substitute.For<IChatObjectManager>();
            objects.GetIdListByUserIdAsync(userId).Returns(new List<long> { ownerId });
            lazy.LazyGetRequiredService<IChatObjectManager>().Returns(objects);
            lazy.LazyGetRequiredService<IMessageChangeRepository>().Returns(ChangeRepository);
            lazy.LazyGetRequiredService<ICancellationTokenProvider>().Returns(Substitute.For<ICancellationTokenProvider>());

            var domainMapper = Substitute.For<IObjectMapper<ChatDomainModule>>();
            domainMapper.Map<Message, MessageCacheItem>(Arg.Any<Message>())
                .Returns(call =>
                {
                    var m = call.Arg<Message>();
                    return new MessageCacheItem
                    {
                        Id = m.Id,
                        SessionId = m.SessionId!.Value,
                        SessionSeq = m.SessionSeq,
                        SyncVersion = m.SyncVersion
                    };
                });
            lazy.LazyGetRequiredService<IObjectMapper<ChatDomainModule>>().Returns(domainMapper);

            var appMapper = Substitute.For<IObjectMapper>();
            appMapper.Map<MessageCacheItem, MessageFastDto>(Arg.Any<MessageCacheItem>())
                .Returns(call =>
                {
                    var c = call.Arg<MessageCacheItem>();
                    return new MessageFastDto { Id = c.Id, SessionSeq = c.SessionSeq };
                });
            lazy.LazyGetService<IObjectMapper>(Arg.Any<Func<IServiceProvider, object>>()).Returns(appMapper);
            Service.LazyServiceProvider = lazy;
        }
    }

    private static Message CreateMessage(long id, Guid sessionId, long seq)
    {
        var msg = (Message)Activator.CreateInstance(typeof(Message), true)!;
        typeof(Message).GetProperty(nameof(Message.Id))!.SetValue(msg, id);
        typeof(Message).GetProperty(nameof(Message.SessionId))!.SetValue(msg, sessionId);
        msg.SetSessionSeq(seq);
        return msg;
    }

    [Fact]
    public async Task GetLatestAsync_with_AfterSeq_returns_seq_cursors_and_empty_page_advances_scannedThroughSeq()
    {
        var reader = new SeqReader();
        var sessionId = reader.Unit.SessionId!.Value;
        var m1 = CreateMessage(9007199254740993L, sessionId, 11);
        var m2 = CreateMessage(9007199254740992L, sessionId, 12);

        reader.ChangeRepository.ReadWindowBySeqAsync(
                Arg.Any<MessageChangeUnitScope>(),
                10L, null, 20L, 2, false, Arg.Any<CancellationToken>())
            .Returns(new MessageSeqWindowResult([m1, m2], 12L, true, 12L));

        var res = await reader.Service.GetLatestAsync(new MessageGetLatestInput
        {
            SessionUnitId = reader.Unit.Id,
            AfterSeq = 10L,
            ThroughSeq = 20L,
            MaxResultCount = 2
        });

        Assert.Equal([11L, 12L], res.Items.Select(x => x.SessionSeq));
        var extraJson = JsonSerializer.Serialize(res.Extra);
        using var doc = JsonDocument.Parse(extraJson);
        Assert.True(doc.RootElement.GetProperty("HasMore").GetBoolean());
        Assert.Equal("12", doc.RootElement.GetProperty("NextCursorSeq").GetString());
        Assert.Equal("12", doc.RootElement.GetProperty("ScannedThroughSeq").GetString());

        // Empty visible page still advances scannedThroughSeq to frozen upper bound
        reader.ChangeRepository.ReadWindowBySeqAsync(
                Arg.Any<MessageChangeUnitScope>(),
                12L, null, 20L, 2, false, Arg.Any<CancellationToken>())
            .Returns(new MessageSeqWindowResult([], 20L, false, null));

        var emptyRes = await reader.Service.GetLatestAsync(new MessageGetLatestInput
        {
            SessionUnitId = reader.Unit.Id,
            AfterSeq = 12L,
            ThroughSeq = 20L,
            MaxResultCount = 2
        });

        Assert.Empty(emptyRes.Items);
        var emptyExtra = JsonSerializer.Serialize(emptyRes.Extra);
        using var emptyDoc = JsonDocument.Parse(emptyExtra);
        Assert.False(emptyDoc.RootElement.GetProperty("HasMore").GetBoolean());
        Assert.Equal("20", emptyDoc.RootElement.GetProperty("ScannedThroughSeq").GetString());
    }

    [Fact]
    public async Task GetHistoryAsync_with_BeforeSeq_returns_descending_seq_window()
    {
        var reader = new SeqReader();
        var sessionId = reader.Unit.SessionId!.Value;
        var m2 = CreateMessage(500L, sessionId, 19);
        var m1 = CreateMessage(600L, sessionId, 18);

        reader.ChangeRepository.ReadWindowBySeqAsync(
                Arg.Any<MessageChangeUnitScope>(),
                null, 20L, null, 2, true, Arg.Any<CancellationToken>())
            .Returns(new MessageSeqWindowResult([m2, m1], 19L, true, 18L));

        var res = await reader.Service.GetHistoryAsync(new MessageGetHistoryInput
        {
            SessionUnitId = reader.Unit.Id,
            BeforeSeq = 20L,
            MaxResultCount = 2
        });

        Assert.Equal([19L, 18L], res.Items.Select(x => x.SessionSeq));
        var extraJson = JsonSerializer.Serialize(res.Extra);
        using var doc = JsonDocument.Parse(extraJson);
        Assert.True(doc.RootElement.GetProperty("HasMore").GetBoolean());
        Assert.Equal("18", doc.RootElement.GetProperty("NextCursorSeq").GetString());
    }
}
