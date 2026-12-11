using IczpNet.Chat.Licenses;
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace IczpNet.Chat.Admin.Licenses;

public class LicenseCsrDto
{
    public string RequestCode { get; set; }

    public string InstallationId { get; set; }

    public bool HasHostMachineId { get; set; }

    public string DbOnlyFingerprint { get; set; }

    public string HostAndDbFingerprint { get; set; }

    public string HostName { get; set; }

    public DateTimeOffset GeneratedAt { get; set; }
}

public class LicenseAdminStatusDto
{
    public LicenseStatus Status { get; set; }

    public bool EnforcementEnabled { get; set; }

    public bool IsNativeVerifierLoaded { get; set; }

    public bool IsSealedBuild { get; set; }

    public bool IsOperational { get; set; }

    public bool IsWritable { get; set; }

    public bool IsReadOnlyGrace { get; set; }

    public string ErrorCode { get; set; }

    public string StatusDetail { get; set; }

    public string LicenseId { get; set; }

    public long Sequence { get; set; }

    public string Customer { get; set; }

    public string Edition { get; set; }

    public DateTimeOffset? IssuedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public int GraceDays { get; set; }

    public DateTimeOffset? EffectiveGraceEndsAt { get; set; }

    public int DaysLeft { get; set; }

    public int GraceDaysLeft { get; set; }

    public string BindingMode { get; set; }

    public string InstallationId { get; set; }

    public bool HasHostMachineId { get; set; }

    public string RequestCode { get; set; }

    public string[] Features { get; set; } = [];

    // 配额上限
    public int MaxUsers { get; set; }

    public int MaxShopWaiters { get; set; }

    public int MaxOnlineUsers { get; set; }

    public int MaxDevicesPerUser { get; set; }

    public int MaxOnlineConnections { get; set; }

    public int MaxRobots { get; set; }

    public bool AllowAnonymousCustomer { get; set; }

    // 当前实时用量与运营指标（辅助扩容决策）
    public int ActiveUsers { get; set; }

    public int ActivePersonalChatObjects { get; set; }

    public int SeatCooldownOccupiedToday { get; set; }

    public int ActiveShopWaiters { get; set; }

    public int ActiveRobots { get; set; }

    public long CurrentOnlineUsers { get; set; }

    public long CurrentOnlineConnections { get; set; }

    public long TodayRejectedConnections { get; set; }

    public long? HistoricalOnlinePeak { get; set; }

    public DateTimeOffset? HistoricalOnlinePeakTime { get; set; }
}

public class LicenseAdminActivateInput
{
    [Required]
    [MaxLength(4096)]
    public string LicenseToken { get; set; }
}

public interface ILicenseAdminAppService : IApplicationService
{
    Task<LicenseAdminStatusDto> GetStatusAsync();

    Task<LicenseCsrDto> GetRequestCodeAsync();

    Task<LicenseAdminStatusDto> ActivateAsync(LicenseAdminActivateInput input);
}
