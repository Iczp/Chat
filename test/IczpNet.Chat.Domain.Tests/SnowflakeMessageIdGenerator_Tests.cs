using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using Xunit;

namespace IczpNet.Chat;

public class SnowflakeMessageIdGenerator_Tests
{
    [Fact]
    public void NextId_is_positive_strictly_increasing_and_concurrent_unique()
    {
        var generator = new SnowflakeMessageIdGenerator(
            Microsoft.Extensions.Options.Options.Create(new MessageSnowflakeOptions { WorkerId = 17 }));

        var bag = new ConcurrentBag<long>();
        Parallel.For(0, 16, _ =>
        {
            long prev = 0;
            for (var i = 0; i < 1000; i++)
            {
                var id = generator.NextId();
                Assert.True(id > 0);
                Assert.True(id > prev);
                prev = id;
                bag.Add(id);
            }
        });

        Assert.Equal(16000, bag.Distinct().Count());
    }

    [Fact]
    public void Sequence_exhaustion_waits_for_next_millisecond_without_collision()
    {
        var baseMs = new DateTimeOffset(2026, 12, 14, 1, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        var calls = 0;
        long NowMs() => ++calls <= 4097 ? baseMs : baseMs + 1;

        var generator = new SnowflakeMessageIdGenerator(new MessageSnowflakeOptions { WorkerId = 3 }, NowMs);
        var ids = Enumerable.Range(0, 4097).Select(_ => generator.NextId()).ToArray();

        Assert.Equal(4097, ids.Distinct().Count());
        for (var i = 1; i < ids.Length; i++)
        {
            Assert.True(ids[i] > ids[i - 1]);
        }
    }

    [Fact]
    public void Small_clock_rollback_uses_logical_time_and_large_rollback_throws()
    {
        var baseMs = new DateTimeOffset(2026, 12, 14, 1, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        var currentMs = baseMs;
        var generator = new SnowflakeMessageIdGenerator(
            new MessageSnowflakeOptions { WorkerId = 5, MaxBackwardDriftMs = 50 },
            () => currentMs);

        var first = generator.NextId();
        currentMs = baseMs - 20;
        var second = generator.NextId();
        Assert.True(second > first);

        currentMs = baseMs - 51;
        Assert.Throws<InvalidOperationException>(() => generator.NextId());
    }

    [Fact]
    public void Lease_expiration_and_invalid_worker_id_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SnowflakeMessageIdGenerator(new MessageSnowflakeOptions { WorkerId = 1024 }, () => 0));

        var baseMs = new DateTimeOffset(2026, 12, 14, 1, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        var nowMs = baseMs;
        var generator = new SnowflakeMessageIdGenerator(
            new MessageSnowflakeOptions { WorkerId = 1, LeaseUpperBoundUtcMs = baseMs },
            () => nowMs);

        Assert.True(generator.NextId() > 0);
        nowMs = baseMs + 1;
        Assert.Throws<InvalidOperationException>(() => generator.NextId());

        generator.ApplyLease(workerId: 9, leaseEpoch: 2, reservedFromUtcMs: baseMs + 2, reservedUntilUtcMs: baseMs + 100);
        nowMs = baseMs + 5;
        Assert.True(generator.NextId() > 0);

        generator.RevokeLease();
        Assert.Throws<InvalidOperationException>(() => generator.NextId());
    }

    [Fact]
    public void Exhausted_sequence_cannot_cross_lease_or_wrap_after_failure()
    {
        var start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var calls = 0;
        var generator = new SnowflakeMessageIdGenerator(
            new MessageSnowflakeOptions { LeaseUpperBoundUtcMs = start },
            () => ++calls <= 4097 ? start : start + 1);
        for (var i = 0; i < 4096; i++) generator.NextId();
        Assert.Throws<InvalidOperationException>(() => generator.NextId());
        calls = 4096;
        Assert.Throws<InvalidOperationException>(() => generator.NextId());
    }

    [Fact]
    public void Timestamp_overflow_is_rejected()
    {
        var options = new MessageSnowflakeOptions();
        var epoch = new DateTimeOffset(options.EpochUtc).ToUnixTimeMilliseconds();
        var generator = new SnowflakeMessageIdGenerator(options, () => epoch + (1L << 41));
        Assert.Throws<InvalidOperationException>(() => generator.NextId());
    }
}
