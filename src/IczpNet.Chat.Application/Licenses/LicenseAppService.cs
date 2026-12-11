using Microsoft.AspNetCore.Authorization;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;

namespace IczpNet.Chat.Licenses;

public class LicenseAppService(
    ILicenseStateProvider stateProvider,
    ILicenseQuotaManager quotaManager) : ApplicationService, ILicenseAppService
{
    [AllowAnonymous]
    public virtual Task<LicensePublicStatusDto> GetPublicStatusAsync()
    {
        var snap = stateProvider.GetSnapshot();
        var isAdmin = quotaManager.IsAdminBypass(CurrentUser);
        return Task.FromResult(MapToPublicDto(snap, includeRequestCode: !snap.IsOperational || isAdmin));
    }

    /// <summary>
    /// 管理员应急逃生激活入口：当授权过期导致常规业务熔断时，拥有管理员身份的账号仍可调用此接口导入新授权码并秒级恢复全集群。
    /// </summary>
    [Authorize]
    public virtual async Task<LicensePublicStatusDto> ActivateEmergencyAsync(ActivateLicenseInput input)
    {
        if (!quotaManager.IsAdminBypass(CurrentUser))
        {
            throw new AbpAuthorizationException("仅系统超级管理员可执行应急授权激活。");
        }

        var snap = await stateProvider.ActivateAsync(input.LicenseToken);
        quotaManager.InvalidateSeatCache();
        return MapToPublicDto(snap, includeRequestCode: true);
    }

    private static LicensePublicStatusDto MapToPublicDto(LicenseEvaluationSnapshot snap, bool includeRequestCode)
    {
        return new LicensePublicStatusDto
        {
            Status = snap.Status,
            EnforcementEnabled = snap.EnforcementEnabled,
            IsOperational = snap.IsOperational,
            IsWritable = snap.IsWritable,
            IsReadOnlyGrace = snap.IsReadOnlyGrace,
            Edition = snap.Payload?.Edition,
            Customer = snap.Payload?.Customer,
            ExpiresAt = snap.Payload?.ExpiresAt,
            EffectiveGraceEndsAt = snap.EffectiveGraceEndsAt,
            DaysLeft = snap.DaysLeft,
            GraceDaysLeft = snap.GraceDaysLeft,
            ErrorCode = snap.ErrorCode,
            RequestCode = includeRequestCode ? snap.RequestCode : null
        };
    }
}
