using System.Collections.Generic;

namespace IczpNet.Chat.Options;

/// <summary>
/// 并发过载保护、通用路径通配符限流与 Redis 熔断降级配置。
/// </summary>
public class ChatOverloadOptions
{
    public const string SectionName = "OverloadProtection";

    /// <summary>
    /// 是否启用接口限流（超限直接返回 HTTP 429）。
    /// </summary>
    public bool EnableRateLimiting { get; set; } = true;

    /// <summary>
    /// 触发限流或熔断时返回的 HTTP 状态码，默认 429。
    /// </summary>
    public int RejectionStatusCode { get; set; } = 429;

    /// <summary>
    /// 限流响应 Retry-After 秒数。
    /// </summary>
    public int RetryAfterSeconds { get; set; } = 2;

    /// <summary>
    /// 限流拒绝提示消息。
    /// </summary>
    public string RejectionMessage { get; set; } = "请求过于频繁，请稍后再试";

    /// <summary>
    /// 通用限流规则列表（按顺序匹配第一条命中的规则；后续新增限流规则只需修改 appsettings.json，无需改代码）。
    /// </summary>
    public List<ChatRateLimitRule> RateLimitRules { get; set; } = [];

    /// <summary>
    /// 全局默认未命中任何规则时的策略：true 表示放行，false 表示使用兜底规则。
    /// </summary>
    public int SendMessageConcurrencyLimit { get; set; } = 128;

    public int SendMessageQueueLimit { get; set; } = 64;

    public int QueryConcurrencyLimit { get; set; } = 128;

    public int QueryQueueLimit { get; set; } = 32;

    public int DefaultChatConcurrencyLimit { get; set; } = 256;

    public int DefaultChatQueueLimit { get; set; } = 64;

    public string[] SendMessagePathPrefixes { get; set; } = ["/api/chat/message-sender/"];

    public string[] QueryPathPrefixes { get; set; } =
    [
        "/api/chat/message/history",
        "/api/chat/session-unit-cache/",
        "/api/chat/online/"
    ];

    public string[] DefaultChatPathPrefixes { get; set; } = ["/api/chat/"];

    /// <summary>
    /// 是否启用过载熔断降级（Redis 连续超时时自动丢弃非核心旁路并快速拒绝命中路径）。
    /// </summary>
    public bool EnableLoadShedding { get; set; } = true;

    /// <summary>
    /// Redis 熔断快速拒绝匹配的路径通配符列表（支持 * / ** / ? 及前缀）。
    /// </summary>
    public string[] LoadSheddingPathPatterns { get; set; } = ["/api/chat/**"];

    /// <summary>
    /// Redis 熔断快速拒绝排除的路径通配符列表（例如健康检查或关键接口）。
    /// </summary>
    public string[] LoadSheddingExcludePatterns { get; set; } = [];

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

/// <summary>
/// 单条通用限流规则配置（支持通配符、HTTP 方法、限流算法与分区维度）。
/// </summary>
public class ChatRateLimitRule
{
    public string Name { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 限流算法：Concurrency（默认）| FixedWindow | SlidingWindow | TokenBucket。
    /// </summary>
    public string Algorithm { get; set; } = "Concurrency";

    /// <summary>
    /// 分区维度：Global（按规则共享）| UserOrIp | User | Ip。
    /// </summary>
    public string PartitionBy { get; set; } = "Global";

    /// <summary>
    /// 匹配的 HTTP 方法（如 ["POST", "PUT"]），为空表示匹配所有方法。
    /// </summary>
    public string[] Methods { get; set; } = [];

    /// <summary>
    /// 匹配的路径模式（支持 * 单段通配、** 跨段通配、? 单字符通配，或以 / 结尾的前缀）。
    /// </summary>
    public string[] PathPatterns { get; set; } = [];

    /// <summary>
    /// 排除的路径模式（优先级高于 PathPatterns）。
    /// </summary>
    public string[] ExcludePathPatterns { get; set; } = [];

    public int PermitLimit { get; set; } = 128;

    public int QueueLimit { get; set; } = 32;

    public int WindowSeconds { get; set; } = 60;

    public int SegmentsPerWindow { get; set; } = 4;

    public int TokenLimit { get; set; } = 100;

    public int TokensPerPeriod { get; set; } = 20;

    public int ReplenishmentPeriodSeconds { get; set; } = 10;

    public bool AutoReplenishment { get; set; } = true;
}
