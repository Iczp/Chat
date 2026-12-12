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

    [Fact]
    public async Task Initial_reorder_timeout_cannot_release_a_second_gap()
    {
        var key = (Guid.NewGuid(), Guid.NewGuid());
        var order = new List<int>();
        Task Push(int seq) => Deliver(key, seq, () => { order.Add(seq); return Task.CompletedTask; });
        var first = Push(11);
        await Task.Delay(100);
        var third = Push(13);
        await first.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(350);
        var second = Push(12);
        await Task.WhenAll(second, third).WaitAsync(TimeSpan.FromSeconds(5));
        order.ShouldBe(new[] { 11, 12, 13 });
    }

    [Fact]
    public async Task Active_burst_keeps_missing_predecessor_past_quiet_timeout()
    {
        var key = (Guid.NewGuid(), Guid.NewGuid());
        var order = new List<int>();
        Task Push(int seq) => Deliver(key, seq, () => { order.Add(seq); return Task.CompletedTask; });
        await Push(21);
        var third = Push(23);
        await Task.Delay(6000);
        var fourth = Push(24);
        await Task.Delay(6500);
        var second = Push(22);
        await Task.WhenAll(second, third, fourth).WaitAsync(TimeSpan.FromSeconds(5));
        order.ShouldBe(new[] { 21, 22, 23, 24 });
    }
}
