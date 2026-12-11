using IczpNet.Chat.Admin.Permissions;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.Licenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.Admin.Licenses;

[Authorize]
[ExposeServices(typeof(LicenseAppService), typeof(ILicenseAdminAppService))]
public class LicenseAppService(
    ILicenseStateProvider stateProvider,
    ILicenseQuotaManager quotaManager) : ApplicationService, ILicenseAdminAppService
{
    public virtual async Task<LicenseAdminStatusDto> GetStatusAsync()
    {
        await EnsureLicensePermissionOrAdminEscapeAsync(ChatAdminPermissions.Licenses.GetStatus);
        var snap = await stateProvider.RefreshAsync(advanceHighWaterMark: false);
        return await BuildAdminStatusDtoAsync(snap);
    }

    public virtual async Task<LicenseCsrDto> GetRequestCodeAsync()
    {
        await EnsureLicensePermissionOrAdminEscapeAsync(ChatAdminPermissions.Licenses.GetStatus);
        var csr = await stateProvider.GetRequestCodeAsync();
        return new LicenseCsrDto
        {
            RequestCode = csr.RequestCode,
            InstallationId = csr.InstallationId,
            HasHostMachineId = csr.HasHostMachineId,
            DbOnlyFingerprint = csr.DbOnlyFingerprint,
            HostAndDbFingerprint = csr.HostAndDbFingerprint,
            HostName = csr.HostName,
            GeneratedAt = csr.GeneratedAt
        };
    }

    public virtual async Task<LicenseAdminStatusDto> ActivateAsync(LicenseAdminActivateInput input)
    {
        await EnsureLicensePermissionOrAdminEscapeAsync(ChatAdminPermissions.Licenses.Activate);
        var snap = await stateProvider.ActivateAsync(input.LicenseToken);
        quotaManager.InvalidateSeatCache();
        return await BuildAdminStatusDtoAsync(snap);
    }

    private async Task EnsureLicensePermissionOrAdminEscapeAsync(string permissionName)
    {
        if (quotaManager.IsAdminBypass(CurrentUser))
        {
            return;
        }

        if (!await AuthorizationService.IsGrantedAsync(permissionName))
        {
            throw new AbpAuthorizationException(code: AbpAuthorizationErrorCodes.GivenPolicyHasNotGrantedWithPolicyName)
                .WithData("PolicyName", permissionName);
        }
    }

    private async Task<LicenseAdminStatusDto> BuildAdminStatusDtoAsync(LicenseEvaluationSnapshot snap)
    {
        var usage = await quotaManager.GetUsageSnapshotAsync();
        OnlinePeakInfo peak = null;

        if (LazyServiceProvider.LazyGetService<IConnectionMultiplexer>() != null)
        {
            var statMgr = LazyServiceProvider.LazyGetService<IConnectionStatManager>();
            if (statMgr != null)
            {
                try
                {
                    peak = await statMgr.GetOnlinePeakAsync();
                }
                catch
                {
                    // Ignore optional peak telemetry read failures
                }
            }
        }

        var payload = snap.Payload;
        var quotas = payload?.Quotas;

        return new LicenseAdminStatusDto
        {
            Status = snap.Status,
            EnforcementEnabled = snap.EnforcementEnabled,
            IsNativeVerifierLoaded = snap.IsNativeVerifierLoaded,
            IsSealedBuild = snap.IsSealedBuild,
            IsOperational = snap.IsOperational,
            IsWritable = snap.IsWritable,
            IsReadOnlyGrace = snap.IsReadOnlyGrace,
            ErrorCode = snap.ErrorCode,
            StatusDetail = snap.StatusDetail,
            LicenseId = payload?.LicenseId,
            Sequence = payload?.Sequence ?? 0,
            Customer = payload?.Customer,
            Edition = payload?.Edition,
            IssuedAt = payload?.IssuedAt,
            ExpiresAt = payload?.ExpiresAt,
            GraceDays = payload?.GraceDays ?? 0,
            EffectiveGraceEndsAt = snap.EffectiveGraceEndsAt,
            DaysLeft = snap.DaysLeft,
            GraceDaysLeft = snap.GraceDaysLeft,
            BindingMode = payload?.Binding?.Mode,
            InstallationId = snap.InstallationId,
            HasHostMachineId = snap.HasHostMachineId,
            RequestCode = snap.RequestCode,
            Features = payload?.Features ?? [],
            MaxUsers = quotas?.MaxUsers ?? 0,
            MaxShopWaiters = quotas?.MaxShopWaiters ?? 0,
            MaxOnlineUsers = quotas?.MaxOnlineUsers ?? 0,
            MaxDevicesPerUser = quotas?.MaxDevicesPerUser ?? 0,
            MaxOnlineConnections = quotas?.MaxOnlineConnections ?? 0,
            MaxRobots = quotas?.MaxRobots ?? 0,
            AllowAnonymousCustomer = quotas?.AllowAnonymousCustomer ?? false,
            ActiveUsers = usage.ActiveUsers,
            ActivePersonalChatObjects = usage.ActivePersonalChatObjects,
            SeatCooldownOccupiedToday = usage.SeatCooldownOccupiedToday,
            ActiveShopWaiters = usage.ActiveShopWaiters,
            ActiveRobots = usage.ActiveRobots,
            CurrentOnlineUsers = usage.CurrentOnlineUsers,
            CurrentOnlineConnections = usage.CurrentOnlineConnections,
            TodayRejectedConnections = usage.TodayRejectedConnections,
            HistoricalOnlinePeak = peak?.Count,
            HistoricalOnlinePeakTime = peak?.Time
        };
    }
}
