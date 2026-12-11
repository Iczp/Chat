using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.Licenses;

public static class LicenseConsts
{
    public const string TokenPrefix = "ICZP1.";
    public const string CsrPrefix = "ICZPCSR1.";

    public const int DefaultExpiringWarningDays = 7;
    public const int DefaultOnlineLeaseSeconds = 120;
    public const int DefaultMaxDevicesPerUser = 3;
    public const int DefaultClockSkewToleranceMinutes = 10;
    public const int DefaultSeatCooldownHours = 24;

    public const string HttpHeaderStatus = "X-License-Status";
    public const string HttpHeaderDaysLeft = "X-License-Days-Left";
    public const string HttpHeaderReadOnly = "X-License-ReadOnly";

    public const string RedisRefreshChannel = "Chat:License:RefreshChannel";

    public static class Features
    {
        public const string Core = "Chat.Core";
        public const string Ai = "Chat.Ai";
        public const string Shop = "Chat.Shop";
        public const string Call = "Chat.Call";
        public const string Wallet = "Chat.Wallet";
    }
}

[EventName("IczpNet.Chat.Licenses.LicenseChanged")]
public class LicenseChangedEto
{
    public string LicenseId { get; set; }

    public long Sequence { get; set; }

    public DateTimeOffset ActivatedAt { get; set; }
}
