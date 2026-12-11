using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace IczpNet.Chat.Licenses;

public class LicensePublicStatusDto
{
    public LicenseStatus Status { get; set; }

    public bool EnforcementEnabled { get; set; }

    public bool IsOperational { get; set; }

    public bool IsWritable { get; set; }

    public bool IsReadOnlyGrace { get; set; }

    public string Edition { get; set; }

    public string Customer { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? EffectiveGraceEndsAt { get; set; }

    public int DaysLeft { get; set; }

    public int GraceDaysLeft { get; set; }

    public string ErrorCode { get; set; }

    /// <summary>
    /// 当系统未激活或已过期（或当前调用者为管理员）时返回环境申请码 CSR，便于直接在激活页复制给厂商发证。
    /// </summary>
    public string RequestCode { get; set; }
}

public class ActivateLicenseInput
{
    [Required]
    [MaxLength(4096)]
    public string LicenseToken { get; set; }
}

public interface ILicenseAppService : IApplicationService
{
    Task<LicensePublicStatusDto> GetPublicStatusAsync();

    Task<LicensePublicStatusDto> ActivateEmergencyAsync(ActivateLicenseInput input);
}
