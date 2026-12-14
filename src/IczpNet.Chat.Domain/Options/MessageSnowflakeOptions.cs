using System;

namespace IczpNet.Chat.Options;

/// <summary>
/// Chat 消息 Snowflake 发号器配置
/// </summary>
public class MessageSnowflakeOptions
{
    /// <summary>
    /// 节点标识（0 ~ 1023）
    /// </summary>
    public int WorkerId { get; set; }

    /// <summary>
    /// 固定 UTC 纪元时间（默认 2025-01-01T00:00:00Z）
    /// </summary>
    public DateTime EpochUtc { get; set; } = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// 允许的微小 NTP 时钟回拨容忍阈值（毫秒），超出后拒绝发号
    /// </summary>
    public long MaxBackwardDriftMs { get; set; } = 50;

    /// <summary>
    /// 可选的节点租约时间上界（UTC 毫秒时间戳），超出时拒绝发号
    /// </summary>
    public long? LeaseUpperBoundUtcMs { get; set; }
}
