using IczpNet.Chat.Licenses;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.Middlewares;

/// <summary>
/// 独立于 BackgroundWorker 的 Web 宿主内建巡检服务：防止客户通过停掉 chat-worker 容器来规避高水位时间推进与程序集完整性巡检。
/// </summary>
public sealed class LicenseHeartbeatHostedService(
    ILicenseStateProvider stateProvider,
    ILicenseQuotaManager quotaManager,
    ILogger<LicenseHeartbeatHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                quotaManager.InvalidateSeatCache();
                await stateProvider.RefreshAsync(advanceHighWaterMark: true, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Periodic license heartbeat check encountered an error.");
            }
        }
    }
}
