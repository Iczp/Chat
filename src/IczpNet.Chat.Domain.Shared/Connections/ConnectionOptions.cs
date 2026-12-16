namespace IczpNet.Chat.Connections;

public class ConnectionOptions
{
    /// <summary>
    /// 活跃时间(秒)
    /// </summary>
    public int InactiveSeconds { get; set; } = 120;

    /// <summary>
    /// 在线检查定时器周期(秒)
    /// </summary>
    public int TimerPeriodSeconds { get; set; } = 10;

    /// <summary>
    /// 缓存Key
    /// </summary>
    public string AllConnectionsCacheKey { get; set; } = $"Online";

    /// <summary>
    /// 缓存过期时间(秒)
    /// </summary>
    public int ConnectionCacheExpirationSeconds { get; set; } = 60 * 5;

    /// <summary>
    /// 是否启用 单独 好友在线状态统计（单独Key）
    /// </summary>
    public bool IsEnableExclusiveStatFriends { get; set; } = false;

    /// <summary>
    /// 是否启用 单独 会话在线状态统计（单独Key）-- 用于统计会话在线状态
    /// </summary>
    public bool IsEnableExclusiveStatSession{ get; set; } = false;

    /// <summary>
    /// 上下线广播（FriendOnline / FriendOffline）时是否强制回源加载冷账号好友缓存；
    /// 关闭时仅读取已存在的 Redis 好友缓存，避免大规模并发上线时触发缓存雪崩。
    /// </summary>
    public bool PreloadFriendsOnPresence { get; set; } = false;
}
