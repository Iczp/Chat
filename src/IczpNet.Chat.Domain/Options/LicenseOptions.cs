using IczpNet.Chat.Licenses;

namespace IczpNet.Chat.Options;

public class LicenseOptions
{
    public const string SectionName = "License";

    /// <summary>
    /// 是否启用授权强制拦截。注意：在 NativeAOT Sealed 生产镜像中，此项始终强制为 true，无法通过环境变量关闭。
    /// </summary>
    public bool EnforcementEnabled { get; set; } = true;

    /// <summary>
    /// 是否强制要求 NativeAOT 原生动态库 (libiczp_license.so / iczp_license.dll) 存在并通过程序集哈希自检。
    /// 容器运行环境 (DOTNET_RUNNING_IN_CONTAINER=true) 下默认强制开启。
    /// </summary>
    public bool? RequireNativeVerifier { get; set; }

    /// <summary>
    /// 可选显式指定 NativeAOT 动态库路径（为空则自动在 AppContext.BaseDirectory 下探测）。
    /// </summary>
    public string NativeLibraryPath { get; set; }

    /// <summary>
    /// 可选显式指定待校验程序集所在目录（默认 AppContext.BaseDirectory）。
    /// </summary>
    public string ProtectedAssembliesDirectory { get; set; }

    /// <summary>
    /// 宿主机挂载的授权文件路径（支持离线运维挂载自动加载）。
    /// </summary>
    public string LicenseFilePath { get; set; } = "/etc/iczpchat/license/license.lic";

    /// <summary>
    /// 宿主机只读挂载的 machine-id 路径（docker-compose: /etc/machine-id:/host/machine-id:ro）。
    /// </summary>
    public string HostMachineIdPath { get; set; } = "/host/machine-id";

    /// <summary>
    /// 临期预警天数（默认 7 天）。
    /// </summary>
    public int ExpiringWarningDays { get; set; } = LicenseConsts.DefaultExpiringWarningDays;

    /// <summary>
    /// 在线名额心跳租约秒数（超时未续期自动作为僵尸连接清理，默认 120 秒）。
    /// </summary>
    public int OnlineLeaseSeconds { get; set; } = LicenseConsts.DefaultOnlineLeaseSeconds;

    /// <summary>
    /// 允许的系统时钟偏差容忍分钟数（默认 10 分钟）。
    /// </summary>
    public int ClockSkewToleranceMinutes { get; set; } = LicenseConsts.DefaultClockSkewToleranceMinutes;

    /// <summary>
    /// 禁用员工后席位释放冷却小时数（防止脚本高频启停轮换账号，默认 24 小时）。
    /// </summary>
    public int SeatCooldownHours { get; set; } = LicenseConsts.DefaultSeatCooldownHours;

    /// <summary>
    /// 拥有“逃生通道”白名单的超级管理员角色（满员或过期后仍可登录进入后台上传新授权）。
    /// </summary>
    public string[] AdminRoles { get; set; } = ["admin"];

    /// <summary>
    /// 拥有“逃生通道”白名单的超级管理员用户名。
    /// </summary>
    public string[] AdminUserNames { get; set; } = ["admin"];
}
