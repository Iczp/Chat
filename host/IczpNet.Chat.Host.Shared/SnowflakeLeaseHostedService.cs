using System;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IczpNet.Chat;

/// <summary>
/// Snowflake 节点租约托管服务（仅在启用 UseSnowflakeMessageId 时激活，负责启动抢占、定时续租与优雅归还）
/// </summary>
public class SnowflakeLeaseHostedService(
    IServiceScopeFactory scopeFactory,
    IMessageIdGenerator messageIdGenerator,
    IOptions<MessageOptions> messageOptions,
    ILogger<SnowflakeLeaseHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan RenewInterval = TimeSpan.FromSeconds(30);

    private readonly string _ownerInstance = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}"[..Math.Min(64, $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}".Length)];
    private SnowflakeLeaseGrant _currentLease;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!messageOptions.Value.UseSnowflakeMessageId)
        {
            await base.StartAsync(cancellationToken);
            return;
        }

        await AcquireLeaseAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!messageOptions.Value.UseSnowflakeMessageId)
        {
            return;
        }

        using var timer = new PeriodicTimer(RenewInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (_currentLease == null)
            {
                continue;
            }

            try
            {
                using var scope = scopeFactory.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<ISnowflakeNodeLeaseStore>();
                var renewed = await store.RenewAsync(
                    _currentLease.WorkerId,
                    _currentLease.LeaseEpoch,
                    _ownerInstance,
                    LeaseDuration,
                    stoppingToken);
                _currentLease = renewed;
                if (messageIdGenerator is SnowflakeMessageIdGenerator snowflake)
                {
                    snowflake.ApplyLease(renewed.WorkerId, renewed.LeaseEpoch, renewed.ReservedFromUtcMs, renewed.ReservedUntilUtcMs);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to renew Snowflake node lease WorkerId={WorkerId} Epoch={Epoch}. Revoking generator.",
                    _currentLease.WorkerId, _currentLease.LeaseEpoch);
                if (messageIdGenerator is SnowflakeMessageIdGenerator snowflake)
                {
                    snowflake.RevokeLease();
                }
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (_currentLease == null)
        {
            return;
        }

        try
        {
            if (messageIdGenerator is SnowflakeMessageIdGenerator snowflake)
            {
                snowflake.RevokeLease();
            }

            using var scope = scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<ISnowflakeNodeLeaseStore>();
            await store.ReleaseAsync(_currentLease.WorkerId, _currentLease.LeaseEpoch, _ownerInstance, cancellationToken);
            logger.LogInformation("Released Snowflake node lease WorkerId={WorkerId} Epoch={Epoch}.",
                _currentLease.WorkerId, _currentLease.LeaseEpoch);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to release Snowflake node lease WorkerId={WorkerId} on shutdown.",
                _currentLease.WorkerId);
        }
    }

    private async Task AcquireLeaseAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<ISnowflakeNodeLeaseStore>();
        var grant = await store.AcquireAsync(_ownerInstance, LeaseDuration, cancellationToken);
        _currentLease = grant;
        if (messageIdGenerator is SnowflakeMessageIdGenerator snowflake)
        {
            snowflake.ApplyLease(grant.WorkerId, grant.LeaseEpoch, grant.ReservedFromUtcMs, grant.ReservedUntilUtcMs);
        }

        logger.LogInformation("Acquired Snowflake node lease WorkerId={WorkerId} Epoch={Epoch} UntilUtcMs={Until}.",
            grant.WorkerId, grant.LeaseEpoch, grant.ReservedUntilUtcMs);
    }
}
