using System;
using System.Threading.Tasks;
using IczpNet.Chat.Enums;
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
            var unit = Guid.NewGuid();
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnitSetting>(db,
                new() { ["SessionUnitId"] = unit, ["SessionId"] = Guid.NewGuid() });
            var repository = ServiceProvider.GetRequiredService<ISessionUnitSettingRepository>();
            var sent = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            await repository.UpdateLastSendsAsync([(unit, 12L, sent), (unit, 10L, sent.AddMinutes(1))], default);
            await repository.UpdateLastSendsAsync([(unit, 11L, sent.AddMinutes(2))], default);
            await repository.UpdateLastSendsAsync([(unit, 12L, sent.AddMinutes(3))], default);

            var stored = await db.SessionUnitSetting.AsNoTracking().SingleAsync(x => x.SessionUnitId == unit);
            Assert.Equal(12L, stored.LastSendMessageId);
            Assert.Equal(sent, stored.LastSendTime);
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
