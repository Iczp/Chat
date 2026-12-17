namespace IczpNet.Chat.Options;

/// <summary>
/// 并发过载保护、接口限流与 Redis 熔断降级配置。
/// </summary>
public class ChatOverloadOptions
{
    public const string SectionName = "OverloadProtection";

    /// <summary>
    /// 是否启用接口并发限流（超限直接返回 HTTP 429）。
    /// </summary>
    public bool EnableRateLimiting { get; set; } = true;

    /// <summary>
    /// 单实例消息发送接口（/api/chat/message-sender/*）最大并发许可数。
    /// </summary>
    public int SendMessageConcurrencyLimit { get; set; } = 128;

    /// <summary>
    /// 单实例消息发送接口排队上限（超出即快速 429 拒绝）。
    /// </summary>
    public int SendMessageQueueLimit { get; set; } = 64;

    /// <summary>
    /// 单实例高频查询接口（history / session-unit-cache / online）最大并发许可数。
    /// </summary>
    public int QueryConcurrencyLimit { get; set; } = 128;

    /// <summary>
    /// 单实例高频查询接口排队上限。
    /// </summary>
    public int QueryQueueLimit { get; set; } = 32;

    /// <summary>
    /// 单实例其余 /api/chat/* 接口默认最大并发许可数。
    /// </summary>
    public int DefaultChatConcurrencyLimit { get; set; } = 256;

    /// <summary>
    /// 单实例其余 /api/chat/* 接口默认排队上限。
    /// </summary>
    public int DefaultChatQueueLimit { get; set; } = 64;

    /// <summary>
    /// 发送类限流分区匹配的路径前缀列表。
    /// </summary>
    public string[] SendMessagePathPrefixes { get; set; } =
    [
        "/api/chat/message-sender/"
    ];

    /// <summary>
    /// 高频查询类限流分区匹配的路径前缀列表。
    /// </summary>
    public string[] QueryPathPrefixes { get; set; } =
    [
        "/api/chat/message/history",
        "/api/chat/session-unit-cache/",
        "/api/chat/online/"
    ];

    /// <summary>
    /// 兜底限流与熔断快速拒绝匹配的路径前缀列表。
    /// </summary>
    public string[] DefaultChatPathPrefixes { get; set; } =
    [
        "/api/chat/"
    ];

    /// <summary>
    /// 是否启用过载熔断降级（Redis 连续超时时自动丢弃非核心旁路）。
    /// </summary>
    public bool EnableLoadShedding { get; set; } = true;

    /// <summary>
    /// 触发 Redis 熔断降级的连续超时/连接异常次数阈值。
    /// </summary>
    public int RedisCircuitBreakThreshold { get; set; } = 3;

    /// <summary>
    /// Redis 熔断降级持续时间（秒），期间自动跳过上下线广播等非核心负载。
    /// </summary>
    public int RedisCircuitBreakSeconds { get; set; } = 15;

    /// <summary>
    /// 是否启用大群 50ms 窗口消息帧合批推送（created@message.batch）。
    /// </summary>
    public bool LargeGroupFrameBatchEnabled { get; set; } = true;

    /// <summary>
    /// 触发消息帧合批的最小在线接收连接数阈值。
    /// </summary>
    public int LargeGroupFrameBatchMinRecipients { get; set; } = 50;

    /// <summary>
    /// 大群消息帧合批等待窗口（毫秒）。
    /// </summary>
    public int LargeGroupFrameBatchWindowMs { get; set; } = 50;

    /// <summary>
    /// 单帧最多合并的消息条数。
    /// </summary>
    public int LargeGroupFrameBatchMaxItems { get; set; } = 32;
}
