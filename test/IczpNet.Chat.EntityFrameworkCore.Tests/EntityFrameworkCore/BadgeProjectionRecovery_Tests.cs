using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

public class BadgeProjectionRecovery_Tests : ChatTestBase<MessageQueryReviewTestModule>
{
    [Fact]
    public async Task FindStaleBadgeUnitIdsAsync_and_RestoreBadgeProjectionsAsync_recompute_unread_from_sql_messages()
    {
        var sessionId = Guid.NewGuid();
        var staleUnitId = Guid.NewGuid();
        var upToDateUnitId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=OFF");

            await MessageVisibilityQuery_Tests.InsertAsync<Session>(db, new()
            {
                ["Id"] = sessionId,
                ["LastMessageSeq"] = 3L,
                ["LastMessageId"] = 103L,
                ["LastActiveTime"] = now,
                ["IsDeleted"] = false
            });

            // Stale unit: ReadMessageId=101, BadgeAppliedSeq=1 (< Session.LastMessageSeq=3), PublicBadge=0 (lost in Redis crash)
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnit>(db, new()
            {
                ["Id"] = staleUnitId,
                ["SessionId"] = sessionId,
                ["OwnerId"] = 1001L,
                ["DestinationId"] = 2001L,
                ["PublicBadge"] = 0,
                ["LastMessageId"] = 101L,
                ["IsDeleted"] = false
            });
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnitSetting>(db, new()
            {
                ["SessionUnitId"] = staleUnitId,
                ["ReadMessageId"] = 101L,
                ["BadgeAppliedSeq"] = 1L,
                ["IsEnabled"] = true,
                ["IsKilled"] = false,
                ["IsWaiter"] = false
            });

            // Up-to-date unit: BadgeAppliedSeq=3 (== Session.LastMessageSeq=3)
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnit>(db, new()
            {
                ["Id"] = upToDateUnitId,
                ["SessionId"] = sessionId,
                ["OwnerId"] = 1002L,
                ["DestinationId"] = 2001L,
                ["PublicBadge"] = 0,
                ["LastMessageId"] = 103L,
                ["IsDeleted"] = false
            });
            await MessageVisibilityQuery_Tests.InsertAsync<SessionUnitSetting>(db, new()
            {
                ["SessionUnitId"] = upToDateUnitId,
                ["ReadMessageId"] = 103L,
                ["BadgeAppliedSeq"] = 3L,
                ["IsEnabled"] = true,
                ["IsKilled"] = false,
                ["IsWaiter"] = false
            });

            // 3 messages in session: seq 1 (by 1001), seq 2 (by 1002), seq 3 (by 1002)
            // Expected unread for staleUnit (ReadMessageId=101 => seq 1): seq 2 and seq 3 => 2 unread, LastMessageId=103
            await MessageVisibilityQuery_Tests.InsertAsync<Message>(db, new()
            {
                ["Id"] = 101L,
                ["SessionId"] = sessionId,
                ["SenderId"] = 1001L,
                ["SessionSeq"] = 1L,
                ["MessageType"] = (int)MessageTypes.Text,
                ["CreationTime"] = now.AddMinutes(-3),
                ["IsPrivate"] = false,
                ["IsRollbacked"] = false,
                ["IsDeleted"] = false
            });
            await MessageVisibilityQuery_Tests.InsertAsync<Message>(db, new()
            {
                ["Id"] = 102L,
                ["SessionId"] = sessionId,
                ["SenderId"] = 1002L,
                ["SessionSeq"] = 2L,
                ["MessageType"] = (int)MessageTypes.Text,
                ["CreationTime"] = now.AddMinutes(-2),
                ["IsPrivate"] = false,
                ["IsRollbacked"] = false,
                ["IsDeleted"] = false
            });
            await MessageVisibilityQuery_Tests.InsertAsync<Message>(db, new()
            {
                ["Id"] = 103L,
                ["SessionId"] = sessionId,
                ["SenderId"] = 1002L,
                ["SessionSeq"] = 3L,
                ["MessageType"] = (int)MessageTypes.Text,
                ["CreationTime"] = now.AddMinutes(-1),
                ["IsPrivate"] = false,
                ["IsRollbacked"] = false,
                ["IsDeleted"] = false
            });
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var repo = ServiceProvider.GetRequiredService<ISessionUnitRepository>();
            var staleIds = await repo.FindStaleBadgeUnitIdsAsync(maxCount: 100);
            Assert.Contains(staleUnitId, staleIds);
            Assert.DoesNotContain(upToDateUnitId, staleIds);

            var updated = await repo.RestoreBadgeProjectionsAsync(new List<Guid> { staleUnitId });
            Assert.Equal(1, updated);
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var restored = await db.SessionUnit.Include(x => x.Setting).AsNoTracking().SingleAsync(x => x.Id == staleUnitId);
            Assert.Equal(2, restored.PublicBadge);
            Assert.Equal(3L, restored.Setting.BadgeAppliedSeq);
            Assert.Equal(103L, restored.LastMessageId);
        });
    }
}
