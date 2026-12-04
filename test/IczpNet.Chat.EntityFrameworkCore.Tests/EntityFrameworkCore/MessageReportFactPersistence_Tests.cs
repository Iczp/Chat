using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

[Collection("MessageQueryReview")]
public class MessageReportFactPersistence_Tests : ChatTestBase<MessageQueryReviewTestModule>
{
    [Fact]
    public async Task Totals_include_pending_buckets_and_remain_stable_after_a_bounded_flush()
    {
        var repository = ServiceProvider.GetRequiredService<IMessageReportFactRepository>();
        var sessionId = Guid.NewGuid();
        var period = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        const long dateBucket = 20261128;
        var messageType = (MessageTypes)0;

        await WithUnitOfWorkAsync(async () =>
        {
            var context = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            context.Add(new Session(sessionId, sessionId.ToString("N"), (Channels)0));
            var baseline = new MessageReportDay
            {
                SessionId = sessionId,
                DateBucket = dateBucket,
                MessageType = messageType,
                Count = 7
            };
            baseline.SetId(Guid.NewGuid());
            context.Add(baseline);
            context.AddRange(
                new MessageReportFact(1, MessageReportTypes.Day, sessionId, messageType, dateBucket, period),
                new MessageReportFact(2, MessageReportTypes.Day, sessionId, messageType, dateBucket, period),
                new MessageReportFact(3, MessageReportTypes.Day, sessionId, messageType, dateBucket + 1, period.AddDays(1)));
        });

        await AssertTotalsAsync();
        Assert.Equal(1, await repository.ApplyPendingAsync(1, MessageReportTypes.Day, dateBucket));
        await AssertTotalsAsync();
        Assert.Equal(2, await repository.ApplyPendingAsync(10));
        Assert.Equal(0, await repository.ApplyPendingAsync(10));
        await AssertTotalsAsync();

        await WithUnitOfWorkAsync(async () =>
        {
            var context = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var totals = await context.MessageReportDay.Where(total => total.SessionId == sessionId)
                .OrderBy(total => total.DateBucket).ToListAsync();
            Assert.Equal(new long[] { 9, 1 }, totals.Select(total => total.Count));
            Assert.Equal(new long[] { 2, 1 }, totals.Select(total => total.AppliedThroughBatchId));

            var applied = await context.MessageReportFacts.OrderBy(fact => fact.MessageId).ToListAsync();
            Assert.Equal(new long?[] { 1, 2, 1 }, applied.Select(fact => fact.AppliedBatchId));
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => WithUnitOfWorkAsync(async () =>
        {
            await repository.InsertAsync(
                new MessageReportFact(1, MessageReportTypes.Day, sessionId, messageType, dateBucket, period),
                autoSave: true);
        }));

        Task AssertTotalsAsync() => WithUnitOfWorkAsync(async () =>
        {
            var totals = await repository.GetTotalsAsync(MessageReportTypes.Day, includePending: true);
            var rows = await totals.Where(total => total.SessionId == sessionId)
                .OrderBy(total => total.DateBucket).ToListAsync();
            Assert.Equal(new[] { dateBucket, dateBucket + 1 }, rows.Select(total => total.DateBucket));
            Assert.Equal(new long[] { 9, 1 }, rows.Select(total => total.Count));
        });
    }
}
