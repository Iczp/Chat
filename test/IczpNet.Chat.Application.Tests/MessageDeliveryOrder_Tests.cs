using IczpNet.Chat.DistributedEventHandlers;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;

namespace IczpNet.Chat;

public class MessageDeliveryOrder_Tests
{
    private static readonly Func<(Guid?, Guid), long, Func<Task>, Task> Deliver =
        typeof(SendMessageToClientDistributedEventHandler)
            .GetMethod("DeliverOrderedAsync", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Func<(Guid?, Guid), long, Func<Task>, Task>>();

    [Fact]
    public async Task Reorders_initial_burst_and_waits_for_in_flight_socket_write()
    {
        var key = (Guid.NewGuid(), Guid.NewGuid());
        var order = new List<int>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var third = Deliver(key, 13, () => { order.Add(13); return Task.CompletedTask; });
        var first = Deliver(key, 11, async () =>
        {
            started.SetResult();
            await gate.Task;
            order.Add(11);
        });
        var second = Deliver(key, 12, () => { order.Add(12); return Task.CompletedTask; });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        gate.SetResult();
        await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(5));
        order.ShouldBe(new[] { 11, 12, 13 });
    }

    [Fact]
    public async Task Socket_error_releases_successor_and_tenants_do_not_block_each_other()
    {
        var session = Guid.NewGuid();
        var key = (Guid.NewGuid(), session);
        var failed = Deliver(key, 21, () => throw new InvalidOperationException());
        var next = Deliver(key, 22, () => Task.CompletedTask);
        var other = Deliver((Guid.NewGuid(), session), 100, () => Task.CompletedTask);
        await Assert.ThrowsAsync<InvalidOperationException>(() => failed);
        await Task.WhenAll(next, other).WaitAsync(TimeSpan.FromSeconds(5));
    }
}
