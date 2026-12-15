using System;
using System.Threading.Tasks;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnits;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

public class IdWatermark_Tests : ChatTestBase<MessageQueryReviewTestModule>
{
    [Fact]
    public async Task Stream_checkpoint_advances_monotonically_and_rolls_back_with_transaction()
    {
        var stream = "review." + Guid.NewGuid().ToString("N");
        var manager = ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var repo = ServiceProvider.GetRequiredService<IIdWatermarkRepository>();

        using (var tx = manager.Begin(requiresNew: true, isTransactional: true))
        {
            Assert.Null(await repo.ReadOffsetAsync(stream, default));
            await repo.SaveOffsetAsync(stream, 42, default);
            await tx.RollbackAsync();
        }

        using (var tx = manager.Begin(requiresNew: true, isTransactional: true))
        {
            Assert.Null(await repo.ReadOffsetAsync(stream, default));
            await repo.SaveOffsetAsync(stream, 42, default);
            await repo.SaveOffsetAsync(stream, 40, default);
            Assert.Equal(43L, await repo.ReadOffsetAsync(stream, default));
            await tx.CompleteAsync();
        }
    }

    [Fact]
    public async Task Initializes_above_max_existing_message_id_and_reserves_disjoint_ranges()
    {
        const long existingMaxId = 258_208_971_360_333_824L;
        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=OFF");
            var sessionId = Guid.NewGuid();
            await MessageVisibilityQuery_Tests.InsertAsync<Session>(db,
                new() { ["Id"] = sessionId, ["LastMessageSeq"] = 1L, ["LastMessageId"] = existingMaxId });
            await MessageVisibilityQuery_Tests.InsertAsync<Message>(db,
                new() { ["Id"] = existingMaxId, ["SessionId"] = sessionId, ["SessionSeq"] = 1L });
        });

        var repo = ServiceProvider.GetRequiredService<IIdWatermarkRepository>();
        var r1 = await repo.ReserveRangeAsync(IdWatermark.MessageIdKey, stepSize: 100);
        var r2 = await repo.ReserveRangeAsync(IdWatermark.MessageIdKey, stepSize: 100);

        Assert.True(r1.StartId >= existingMaxId + 1_000_000L);
        Assert.Equal(r1.StartId + 99, r1.EndId);
        Assert.Equal(r1.EndId + 1, r2.StartId);
        Assert.Equal(r2.StartId + 99, r2.EndId);

        await WithUnitOfWorkAsync(async () =>
        {
            var db = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var stored = await db.IdWatermark.AsNoTracking().SingleAsync(x => x.Key == IdWatermark.MessageIdKey);
            Assert.Equal(r2.EndId + 1, stored.NextAvailableId);
        });
    }
}
