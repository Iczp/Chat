using System.ComponentModel;

namespace IczpNet.Chat.Licenses;

[Description("系统授权状态")]
public enum LicenseStatus
{
    [Description("未授权")]
    Unlicensed = 0,

    [Description("正常有效")]
    Valid = 1,

    [Description("临期预警")]
    ExpiringSoon = 2,

    [Description("到期只读宽限期")]
    GraceReadOnly = 3,

    [Description("已过期")]
    Expired = 4,

    [Description("签名无效")]
    InvalidSignature = 5,

    [Description("环境指纹不匹配")]
    BindingMismatch = 6,

    [Description("系统时钟异常或回拨")]
    ClockTampered = 7,

    [Description("核心组件完整性校验失败")]
    IntegrityTampered = 8
}

[Description("授权环境绑定模式")]
public enum LicenseBindingMode
{
    [Description("不绑定")]
    None = 0,

    [Description("仅绑定数据库实例")]
    DbOnly = 1,

    [Description("绑定宿主机与数据库双因子")]
    HostAndDb = 2
}

[Description("授权或配额拒绝原因")]
public enum LicenseRejectReason
{
    None = 0,
    Unlicensed = 1,
    InvalidOrTampered = 2,
    BindingMismatch = 3,
    ClockTampered = 4,
    Expired = 5,
    GracePeriodReadOnly = 6,
    MaxUsersExceeded = 7,
    MaxShopWaitersExceeded = 8,
    MaxRobotsExceeded = 9,
    AnonymousNotAllowed = 10,
    MaxOnlineUsersExceeded = 11,
    MaxDevicesPerUserExceeded = 12,
    MaxOnlineConnectionsExceeded = 13,
    FeatureDisabled = 14
}
