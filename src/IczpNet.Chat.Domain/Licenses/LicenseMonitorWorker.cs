using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;

namespace IczpNet.Chat.Licenses;

/// <summary>
/// 定时巡检系统授权状态、推进带签名的防回拨高水位时间戳、清理过期席位缓存。
/// </summary>
public class LicenseMonitorWorker : AsyncPeriodicBackgroundWorkerBase
{
    public LicenseMonitorWorker(
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        // 每 5 分钟巡检一次并推进防时钟回拨高水位时间
        Timer.Period = 5 * 60 * 1000;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var stateProvider = workerContext.ServiceProvider.GetRequiredService<ILicenseStateProvider>();
        var quotaManager = workerContext.ServiceProvider.GetRequiredService<ILicenseQuotaManager>();

        quotaManager.InvalidateSeatCache();
        var snapshot = await stateProvider.RefreshAsync(advanceHighWaterMark: true, workerContext.CancellationToken);

        if (snapshot.EnforcementEnabled && !snapshot.IsOperational)
        {
            Logger.LogWarning(
                "License monitor detected non-operational license state: Status={Status}, ErrorCode={ErrorCode}, Detail={Detail}",
                snapshot.Status,
                snapshot.ErrorCode,
                snapshot.StatusDetail);
        }
    }
}
