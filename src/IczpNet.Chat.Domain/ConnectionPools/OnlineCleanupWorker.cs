using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Threading.Tasks;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;

namespace IczpNet.Chat.ConnectionPools;

/// <summary>
/// 定时清理 Redis ZSet 中已过期的在线用户、连接与设备残留记录（防止无人连接/无人查询时长期残留）。
/// </summary>
public class OnlineCleanupWorker : AsyncPeriodicBackgroundWorkerBase
{
    public OnlineCleanupWorker(
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        // 每 60 秒清理一次过期在线槽位
        Timer.Period = 60 * 1000;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var mux = workerContext.ServiceProvider.GetService<IConnectionMultiplexer>();
        if (mux is not { IsConnected: true })
        {
            return;
        }

        var onlineManager = workerContext.ServiceProvider.GetRequiredService<IOnlineManager>();
        var removed = await onlineManager.CleanupExpiredOnlineSlotsAsync(workerContext.CancellationToken);
        if (removed > 0)
        {
            Logger.LogDebug("OnlineCleanupWorker removed {RemovedCount} expired online slot entries from Redis.", removed);
        }
    }
}
