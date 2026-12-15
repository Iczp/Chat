using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using StackExchange.Redis;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace IczpNet.Chat.Domain.Tests.MessageSections;

public class RedisWatermarkAndHotWindow_Tests : ChatDomainTestBase
{
    private static IAbpLazyServiceProvider CreateLazy(ConnectionMultiplexer redis, string prefix)
    {
        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetRequiredService<IConnectionMultiplexer>().Returns(redis);
        lazy.LazyGetRequiredService<IOptions<AbpDistributedCacheOptions>>()
            .Returns(Microsoft.Extensions.Options.Options.Create(new AbpDistributedCacheOptions { KeyPrefix = prefix }));
        lazy.LazyGetService<ILoggerFactory>().Returns(NullLoggerFactory.Instance);
        return lazy;
    }

    private static RedisWatermarkMessageIdAllocator CreateAllocator(ConnectionMultiplexer redis, string prefix, IIdWatermarkRepository watermarkRepo)
        => new(watermarkRepo) { LazyServiceProvider = CreateLazy(redis, prefix) };

    [Fact]
    public void Restore_preserves_text_identity_and_quote()
    {
        var id = Guid.NewGuid();
        var env = new HotStreamMessageEnvelope
        {
            SessionId = Guid.NewGuid(), SenderSessionUnitId = Guid.NewGuid(), SenderId = 12,
            MessageId = 258613456789012481, SessionSeq = 4, ClientMessageId = "retry",
            ShortId = "abc", MessageType = IczpNet.Chat.Enums.MessageTypes.Text, QuoteMessageId = 123, QuotePath = "/123",
            ContentJson = System.Text.Json.JsonSerializer.Serialize(new IczpNet.Chat.MessageSections.Templates.TextContent(id) { Text = "恢复" }),
            StoredContentJson = "{\"text\":\"恢复\"}"
        };
        var result = Message.RestoreHotMessage(env);
        Assert.Equal(env.StoredContentJson, result.ContentJson);
        Assert.Equal("恢复", Assert.Single(result.TextContentList).Text);
        Assert.Equal(id, Assert.Single(result.TextContentList).Id);
        Assert.Equal(123L, result.QuoteMessageId);
        Assert.Equal(1L, result.QuoteDepth);
    }

    [Fact]
    public async Task Watermark_allocator_recovers_after_redis_flush_and_maintains_strict_monotonic_ids()
    {
        var conn = Environment.GetEnvironmentVariable("CHAT_REVIEW_REDIS");
        if (string.IsNullOrWhiteSpace(conn)) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync(conn);
        var prefix = "v6-wm-test:" + Guid.NewGuid().ToString("N") + ":";
        var db = redis.GetDatabase();

        long nextAvailable = 258_208_971_360_333_824L;
        var watermarkRepo = Substitute.For<IIdWatermarkRepository>();
        watermarkRepo.ReserveRangeAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var step = ci.Arg<int?>() ?? 100_000;
                var start = Interlocked.Add(ref nextAvailable, step) - step;
                return Task.FromResult(new IdWatermarkRange(start, start + step - 1));
            });

        var allocator = CreateAllocator(redis, prefix, watermarkRepo);

        var sessionId = Guid.NewGuid();
        var a1 = await allocator.AllocateBatchAsync(sessionId, 3, _ => Task.FromResult(new SessionSeqBaseline(10, 10, 999L)));
        Assert.Equal(258_208_971_360_333_824L, a1.StartMessageId);
        Assert.Equal(258_208_971_360_333_826L, a1.EndMessageId);
        Assert.Equal(11L, a1.StartSessionSeq);
        Assert.Equal(13L, a1.EndSessionSeq);

        // Simulate Redis restart/flush of the allocator state keys
        await db.KeyDeleteAsync([allocator.GlobalIdStateKey, allocator.SessionSeqMetaKey(sessionId)]);

        var a2 = await allocator.AllocateBatchAsync(sessionId, 2, _ => Task.FromResult(new SessionSeqBaseline(13, 13, a1.EndMessageId)));
        Assert.True(a2.StartMessageId > a1.EndMessageId);
        Assert.Equal(14L, a2.StartSessionSeq);
        Assert.Equal(15L, a2.EndSessionSeq);
    }

    [Fact]
    public async Task Hot_window_commits_reads_rollbacks_and_expires_flushed_entries_with_redis8_hpexpire()
    {
        var conn = Environment.GetEnvironmentVariable("CHAT_REVIEW_REDIS");
        if (string.IsNullOrWhiteSpace(conn)) return;
        using var redis = await ConnectionMultiplexer.ConnectAsync(conn);
        var prefix = "v6-hot-test:" + Guid.NewGuid().ToString("N") + ":";
        var db = redis.GetDatabase();

        long nextAvailable = 2_000_000L;
        var watermarkRepo = Substitute.For<IIdWatermarkRepository>();
        watermarkRepo.ReserveRangeAsync(Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var step = ci.Arg<int?>() ?? 100_000;
                var start = Interlocked.Add(ref nextAvailable, step) - step;
                return Task.FromResult(new IdWatermarkRange(start, start + step - 1));
            });

        var allocator = CreateAllocator(redis, prefix, watermarkRepo);
        var store = new RedisHotMessageWindowStore(allocator)
        {
            LazyServiceProvider = CreateLazy(redis, prefix)
        };

        var sessionId = Guid.NewGuid();
        var items = new List<MessageCacheItem>
        {
            new() { SessionId = sessionId, ClientMessageId = "c-1", IsRollbacked = false },
            new() { SessionId = sessionId, ClientMessageId = "c-2", IsRollbacked = false }
        };

        var committed = await store.CommitHotBatchAsync(sessionId, items, _ => Task.FromResult(new SessionSeqBaseline(4, 4, 2000L)));
        Assert.Equal(2, committed.Count);
        Assert.Equal(5L, committed[0].SessionSeq);
        Assert.Equal(6L, committed[1].SessionSeq);
        Assert.Equal(2_000_000L, committed[0].Id);
        Assert.Equal(2_000_001L, committed[1].Id);

        var wm = await store.GetWatermarkAsync(sessionId);
        Assert.True(wm.Exists);
        Assert.Equal(4L, wm.FlushedSeq);
        Assert.Equal(6L, wm.MaxSeq);
        Assert.Equal(committed[1].Id, wm.LastMessageId);

        var range = await store.GetHotRangeAsync(sessionId, 5L, 6L);
        Assert.Equal(2, range.Count);
        Assert.Equal(committed[0].Id, range[5L].Id);

        await store.MarkHotRollbackedAsync(sessionId, committed[0].Id, 5L, DateTime.UtcNow);
        var afterRollback = await store.GetHotRangeAsync(sessionId, 5L, 6L);
        Assert.True(afterRollback[5L].IsRollbacked);

        await store.AdvanceFlushedSeqAsync(sessionId, flushedSeq: 5L, lastMessageId: committed[0].Id);
        var projected = Guid.NewGuid();
        await store.ProjectAsync(projected, [new MessageCacheItem { Id = 258613456789012482, SessionSeq = 7 }], 5, default);
        await store.ProjectAsync(projected, [new MessageCacheItem { Id = 258613456789012481, SessionSeq = 6 }], 5, default);
        var projectedHead = await store.GetWatermarkAsync(projected);
        Assert.Equal(258613456789012482L, projectedHead.LastMessageId);
        Assert.Equal(7L, projectedHead.MaxSeq);
        Assert.Equal(2, (await store.GetHotRangeAsync(projected, 6, 7)).Count);
        var wm2 = await store.GetWatermarkAsync(sessionId);
        Assert.Equal(5L, wm2.FlushedSeq);

        // Verify Redis 8 HPEXPIRE applied field-level TTL (> 0 ms) on SeqWindow field "5", while field "6" remains persistent (-1)
        var ttlResult = (RedisResult[])await db.ExecuteAsync("HPTTL", store.SeqWindowKey(sessionId), "FIELDS", 2, "5", "6");
        var ttl5 = (long)ttlResult[0];
        var ttl6 = (long)ttlResult[1];
        Assert.True(ttl5 > 0, $"Expected field 5 to have positive HPTTL, got {ttl5}");
        Assert.Equal(-1L, ttl6);
    }
}
