using System;
using System.Threading.Tasks;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

public class SessionSequenceRepository_Tests : ChatTestBase<MessageQueryReviewTestModule>
{
    [Fact]
    public async Task Single_sender_batch_keeps_time_of_highest_message_on_replay()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=OFF");
            var sessionId = Guid.NewGuid();
            var unit = Guid.NewGuid();
            await MessageVisibilityQuery_Tests.InsertAsync<Session>(db,
                new() { ["Id"] = sessionId, ["LastMessageSeq"] = 4L, ["LastMessageId"] = 12L });
            long seq = 0;
            foreach (var id in new long[] { 10, 11, 12, 9 })
                await MessageVisibilityQuery_Tests.InsertAsync<Message>(db,
                    new() { ["Id"] = id, ["SessionId"] = sessionId, ["SessionSeq"] = ++seq });
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnitSetting>(db,
                new() { ["SessionUnitId"] = unit, ["SessionId"] = sessionId });
            var repository = ServiceProvider.GetRequiredService<ISessionUnitSettingRepository>();
            var sent = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            await repository.UpdateLastSendsAsync([(unit, 12L, sent), (unit, 10L, sent.AddMinutes(1))], default);
            await repository.UpdateLastSendsAsync([(unit, 11L, sent.AddMinutes(2))], default);
            await repository.UpdateLastSendsAsync([(unit, 12L, sent.AddMinutes(3))], default);

            var stored = await db.SessionUnitSetting.AsNoTracking().SingleAsync(x => x.SessionUnitId == unit);
            Assert.Equal(12L, stored.LastSendMessageId);
            Assert.Equal(sent, stored.LastSendTime);

            // Sequence-aware overload updates monotonically without incoming Chat_Message table join.
            await repository.UpdateLastSendsAsync([(unit, sessionId, 11L, 2L, sent.AddMinutes(2))], default);
            stored = await db.SessionUnitSetting.AsNoTracking().SingleAsync(x => x.SessionUnitId == unit);
            Assert.Equal(12L, stored.LastSendMessageId);

            await repository.UpdateLastSendsAsync([
                (unit, sessionId, 9L, 4L, sent.AddMinutes(4)),
                (unit, sessionId, 12L, 3L, sent)
            ], default);
            var seqUpdated = await db.SessionUnitSetting.AsNoTracking().SingleAsync(x => x.SessionUnitId == unit);
            Assert.Equal(9L, seqUpdated.LastSendMessageId);
            Assert.Equal(sent.AddMinutes(4), seqUpdated.LastSendTime);

            var sessions = ServiceProvider.GetRequiredService<ISessionRepository>();
            Assert.Equal(0, await sessions.UpdateLastMessageIdAsync(sessionId, 9, expectedLastMessageSeq: 3));
            Assert.Equal(12L, (await db.Session.AsNoTracking().SingleAsync(x => x.Id == sessionId)).LastMessageId);
            Assert.Equal(1, await sessions.UpdateLastMessageIdAsync(sessionId, 9, expectedLastMessageSeq: 4));
            Assert.Equal(0, await sessions.UpdateLastMessageIdAsync(sessionId, 12, expectedLastMessageSeq: 3));
            Assert.Equal(0, await sessions.UpdateLastMessageIdAsync(sessionId, 12));
            Assert.Equal(9L, (await db.Session.AsNoTracking().SingleAsync(x => x.Id == sessionId)).LastMessageId);
            await repository.UpdateLastSendsAsync([(unit, 9L, sent.AddMinutes(4)), (unit, 12L, sent)], default);
            Assert.Equal(0, await repository.UpdateLastSendMessageAsync(unit, 12, sent));
            var latest = await db.SessionUnitSetting.AsNoTracking().SingleAsync(x => x.SessionUnitId == unit);
            Assert.Equal(9L, latest.LastSendMessageId);
            Assert.Equal(sent.AddMinutes(4), latest.LastSendTime);
        });
    }

    [Fact]
    public async Task Ranges_and_single_writes_share_one_counter_and_rollback_reuses_the_range()
    {
        var id = Guid.NewGuid();
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            db.Set<Session>().Add(new Session(id, Guid.NewGuid().ToString(), default(Channels)));
            await db.SaveChangesAsync();
            var repository = ServiceProvider.GetRequiredService<ISessionRepository>();
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.AllocateMessageRangeAsync(id, 0));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => repository.AllocateMessageRangeAsync(id, -1));
            Assert.Equal(4L, await repository.AllocateMessageRangeAsync(id, 4));
            Assert.Equal(5L, await repository.UpdateLastMessageSeqAsync(id));
        });
        using (var scope = ServiceProvider.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var uow = manager.Begin(new AbpUnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
            Assert.Equal(69L, await scope.ServiceProvider.GetRequiredService<ISessionRepository>().AllocateMessageRangeAsync(id, 64));
            await uow.RollbackAsync();
        }
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            Assert.Equal(7L, await ServiceProvider.GetRequiredService<ISessionRepository>().AllocateMessageRangeAsync(id, 2));
        });
    }

    [Fact]
    public async Task Allocation_rejects_non_transactional_unit_of_work()
    {
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = false }, async () =>
        {
            var repository = ServiceProvider.GetRequiredService<ISessionRepository>();
            await Assert.ThrowsAsync<InvalidOperationException>(() => repository.UpdateLastMessageSeqAsync(Guid.NewGuid()));
        });
    }

    [Fact]
    public async Task Allocation_rolls_back_with_its_unit_of_work()
    {
        var id = Guid.NewGuid();
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            db.Set<Session>().Add(new Session(id, Guid.NewGuid().ToString(), default(Channels)));
            await db.SaveChangesAsync();
        });
        using (var scope = ServiceProvider.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using var uow = manager.Begin(new AbpUnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
            Assert.Equal(1L, await scope.ServiceProvider.GetRequiredService<ISessionRepository>().UpdateLastMessageSeqAsync(id));
            await uow.RollbackAsync();
        }
        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            Assert.Equal(0L, (await db.Set<Session>().SingleAsync(x => x.Id == id)).LastMessageSeq);
        });
    }

    [Fact]
    public async Task Repeated_allocations_return_strictly_increasing_sequences()
    {
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var session = new Session(Guid.NewGuid(), Guid.NewGuid().ToString(), default(Channels));
            db.Set<Session>().Add(session);
            await db.SaveChangesAsync();
            var repository = ServiceProvider.GetRequiredService<ISessionRepository>();
            Assert.Equal(1L, await repository.UpdateLastMessageSeqAsync(session.Id));
            Assert.Equal(2L, await repository.UpdateLastMessageSeqAsync(session.Id));
            Assert.Equal(2L, session.LastMessageSeq);
        });
    }

    [Fact]
    public async Task Allocation_updates_tracked_session_without_losing_other_changes()
    {
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var session = new Session(Guid.NewGuid(), Guid.NewGuid().ToString(), default(Channels)) { Title = "before" };
            db.Set<Session>().Add(session);
            await db.SaveChangesAsync();
            var repository = ServiceProvider.GetRequiredService<ISessionRepository>();
            Assert.Equal(1L, await repository.UpdateLastMessageSeqAsync(session.Id));
            Assert.Equal(1L, session.LastMessageSeq);
            session.Title = "after";
            db.Update(session);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var stored = await db.Set<Session>().SingleAsync(x => x.Id == session.Id);
            Assert.Equal(1L, stored.LastMessageSeq);
            Assert.Equal("after", stored.Title);
        });
    }
}
