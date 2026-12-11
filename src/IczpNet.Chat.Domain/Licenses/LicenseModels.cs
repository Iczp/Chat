using System;
using System.Collections.Generic;
using System.Linq;

namespace IczpNet.Chat.Licenses;

public class LicensePayload
{
    public string LicenseId { get; set; }

    public long Sequence { get; set; } = 1;

    public string Customer { get; set; }

    public string Edition { get; set; } = "Trial";

    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public int GraceDays { get; set; } = 3;

    public LicenseBinding Binding { get; set; } = new();

    public LicenseQuotas Quotas { get; set; } = new();

    public string[] Features { get; set; } = [];

    public bool HasFeature(string feature)
    {
        if (string.IsNullOrWhiteSpace(feature))
        {
            return true;
        }
        return Features != null && Features.Any(x => string.Equals(x, feature, StringComparison.OrdinalIgnoreCase));
    }
}

public class LicenseBinding
{
    public string Mode { get; set; } = nameof(LicenseBindingMode.None);

    public string Fingerprint { get; set; }

    public LicenseBindingMode GetParsedMode()
    {
        if (string.IsNullOrWhiteSpace(Mode))
        {
            return LicenseBindingMode.None;
        }
        return Enum.TryParse<LicenseBindingMode>(Mode, ignoreCase: true, out var parsed)
            ? parsed
            : LicenseBindingMode.HostAndDb;
    }
}

public class LicenseQuotas
{
    public int MaxUsers { get; set; } = 50;

    public int MaxShopWaiters { get; set; } = 10;

    public int MaxOnlineUsers { get; set; } = 20;

    public int MaxDevicesPerUser { get; set; } = LicenseConsts.DefaultMaxDevicesPerUser;

    public int MaxOnlineConnections { get; set; } = 60;

    public int MaxRobots { get; set; } = 5;

    public bool AllowAnonymousCustomer { get; set; }
}

public class LicenseCsrInfo
{
    public string RequestCode { get; set; }

    public string InstallationId { get; set; }

    public bool HasHostMachineId { get; set; }

    public string DbOnlyFingerprint { get; set; }

    public string HostAndDbFingerprint { get; set; }

    public string HostName { get; set; }

    public DateTimeOffset GeneratedAt { get; set; }
}

public class LicenseEvaluationSnapshot
{
    public bool EnforcementEnabled { get; set; } = true;

    public bool IsNativeVerifierLoaded { get; set; }

    public bool IsSealedBuild { get; set; }

    public LicenseStatus Status { get; set; } = LicenseStatus.Unlicensed;

    public string ErrorCode { get; set; }

    public string StatusDetail { get; set; }

    public LicensePayload Payload { get; set; }

    public DateTimeOffset EvaluatedAt { get; set; }

    public DateTimeOffset? EffectiveGraceEndsAt { get; set; }

    public int DaysLeft { get; set; }

    public int GraceDaysLeft { get; set; }

    public string InstallationId { get; set; }

    public bool HasHostMachineId { get; set; }

    public string DbOnlyFingerprint { get; set; }

    public string HostAndDbFingerprint { get; set; }

    public string RequestCode { get; set; }

    public bool IsOperational =>
        !EnforcementEnabled ||
        Status is LicenseStatus.Valid or LicenseStatus.ExpiringSoon or LicenseStatus.GraceReadOnly;

    public bool IsWritable =>
        !EnforcementEnabled ||
        Status is LicenseStatus.Valid or LicenseStatus.ExpiringSoon;

    public bool IsReadOnlyGrace =>
        EnforcementEnabled && Status == LicenseStatus.GraceReadOnly;
}

public class OnlineAdmissionResult
{
    public bool Allowed { get; set; }

    public LicenseRejectReason Reason { get; set; }

    public string ErrorCode { get; set; }

    public string Message { get; set; }

    public long CurrentOnlineUsers { get; set; }

    public int MaxOnlineUsers { get; set; }

    public int MaxDevicesPerUser { get; set; }
}

public class LicenseQuotaUsageSnapshot
{
    public int ActiveUsers { get; set; }

    public int ActivePersonalChatObjects { get; set; }

    public int ActiveShopWaiters { get; set; }

    public int ActiveRobots { get; set; }

    public int SeatCooldownOccupiedToday { get; set; }

    public long CurrentOnlineUsers { get; set; }

    public long CurrentOnlineConnections { get; set; }

    public long TodayRejectedConnections { get; set; }
}
