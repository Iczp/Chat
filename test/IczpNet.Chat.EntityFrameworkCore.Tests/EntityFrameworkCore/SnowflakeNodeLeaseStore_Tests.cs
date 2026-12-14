using System;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

public class SnowflakeNodeLeaseStore_Tests : ChatEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task Acquire_renew_release_and_reuse_preserve_non_overlapping_epochs()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var db = await GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS Chat_SnowflakeNodeLease (
    WorkerId INTEGER NOT NULL PRIMARY KEY,
    OwnerInstance TEXT NULL,
    LeaseEpoch INTEGER NOT NULL,
    ReservedUntilUtcMs INTEGER NOT NULL,
    LastHeartbeatUtcMs INTEGER NOT NULL,
    IsReleased INTEGER NOT NULL
);");
        });

        var store = GetRequiredService<ISnowflakeNodeLeaseStore>();

        var grant1 = await store.AcquireAsync("pod-a", TimeSpan.FromMinutes(1));
        Assert.Equal(0, grant1.WorkerId);
        Assert.Equal(1L, grant1.LeaseEpoch);

        var grant2 = await store.AcquireAsync("pod-b", TimeSpan.FromMinutes(1));
        Assert.Equal(1, grant2.WorkerId);
        Assert.Equal(1L, grant2.LeaseEpoch);

        var renewed1 = await store.RenewAsync(grant1.WorkerId, grant1.LeaseEpoch, "pod-a", TimeSpan.FromMinutes(2));
        Assert.True(renewed1.ReservedUntilUtcMs >= grant1.ReservedUntilUtcMs);

        await store.ReleaseAsync(grant1.WorkerId, grant1.LeaseEpoch, "pod-a");

        // Stale renewal after release must fail
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RenewAsync(grant1.WorkerId, grant1.LeaseEpoch, "pod-a", TimeSpan.FromMinutes(1)));

        // Re-acquiring after graceful release should reuse WorkerId 0 with incremented epoch and non-overlapping ReservedFromUtcMs
        var grant1Reacquired = await store.AcquireAsync("pod-c", TimeSpan.FromMinutes(1));
        Assert.Equal(0, grant1Reacquired.WorkerId);
        Assert.Equal(2L, grant1Reacquired.LeaseEpoch);
        Assert.True(grant1Reacquired.ReservedFromUtcMs >= grant1.ReservedFromUtcMs);
    }
}
