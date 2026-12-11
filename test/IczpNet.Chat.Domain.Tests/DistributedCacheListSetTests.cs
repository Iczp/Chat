using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.ListSets;
using NSubstitute;
using Volo.Abp.Caching;
using Xunit;

namespace IczpNet.Chat;

public class DistributedCacheListSetTests
{
    [Fact]
    public async Task Batch_timeout_does_not_retry_each_key()
    {
        var cache = Substitute.For<IDistributedCache<IEnumerable<string>, string>>();
        cache.GetManyAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<KeyValuePair<string, IEnumerable<string>>[]>(new TimeoutException()));
        var sut = new DistributedCacheListSet<string, string>(cache);

        await Assert.ThrowsAsync<TimeoutException>(() => sut.GetManyAsync(["a", "b"]));
        await cache.DidNotReceive().GetAsync(Arg.Any<string>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unsupported_batch_falls_back_to_individual_reads()
    {
        var cache = Substitute.For<IDistributedCache<IEnumerable<string>, string>>();
        cache.GetManyAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<KeyValuePair<string, IEnumerable<string>>[]>(new NotSupportedException()));
        cache.GetAsync(Arg.Any<string>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IEnumerable<string>>(["value"]));
        var sut = new DistributedCacheListSet<string, string>(cache);

        var result = await sut.GetManyAsync(["a", "b"]);
        Assert.Equal(2, result.Length);
        await cache.Received(2).GetAsync(Arg.Any<string>(), Arg.Any<bool?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }
}
