using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.ConnectionPools;

public interface IOnlineManager //: IConnectionPoolManager
{
    /// <summary>
    /// 添加连接
    /// </summary>
    /// <param name="connectionPool"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<bool> ConnectedAsync(ConnectionPoolCacheItem connectionPool, CancellationToken token = default);

    /// <summary>
    /// 设置活跃时间
    /// </summary>
    /// <param name="connectionId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<ConnectionPoolCacheItem> UpdateActiveTimeAsync(string connectionId, CancellationToken token = default);

    /// <summary>
    /// 移除连接
    /// </summary>
    /// <param name="connectionId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<bool> DisconnectedAsync(string connectionId, CancellationToken token = default);

    /// <summary>
    /// 删除主机所有连接
    /// </summary>
    /// <param name="hostHame"></param>
    /// <returns></returns>
    Task<long> DeleteByHostNameAsync(string hostHame);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task StopAsync(CancellationToken cancellationToken);

    /// <summary>
    /// 获取连接信息
    /// </summary>
    /// <param name="connectionId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<ConnectionPoolCacheItem> GetAsync(string connectionId, CancellationToken token = default);

    /// <summary>
    /// 获取连接信息(多个)
    /// </summary>
    /// <param name="connectionIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<KeyValuePair<string, ConnectionPoolCacheItem>[]> GetManyAsync(IEnumerable<string> connectionIds, CancellationToken token = default);

    /// <summary>
    /// 是否在线（用户）
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<bool> IsOnlineAsync(Guid userId, CancellationToken token = default);

    /// <summary>
    /// 是否在线（聊天对象）
    /// </summary>
    /// <param name="ownertId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<bool> IsOnlineAsync(long ownertId, CancellationToken token = default);

    /// <summary>
    /// 是否在线（聊天对象）
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, bool>> IsOnlineAsync(IEnumerable<long> ownerIds, CancellationToken token = default);

    /// <summary>
    /// 获取最后在线时间（聊天对象）
    /// </summary>
    /// <param name="ownertId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<LastOnline>> GetLastOnlineAsync(long ownertId, CancellationToken token = default);

    /// <summary>
    /// 获取设备类型 聊天对象
    /// </summary>
    /// <param name="ownertId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<string>> GetDeviceTypesAsync(long ownertId, CancellationToken token = default);

    /// <summary>
    /// 获取设备类型 聊天对象
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<string>>> GetDeviceTypesAsync(List<long> ownerIds, CancellationToken token = default);

    /// <summary>
    /// 获取设备信息(DeviceId,DeviceType) 聊天对象
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<DeviceModel>>> GetDevicesAsync(List<long> ownerIds, CancellationToken token = default);


    /// <summary>
    /// 获取设备类型 用户
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<DeviceModel>>> GetDevicesByUserAsync(Guid userId, CancellationToken token = default);

    /// <summary>
    /// 获取连接Id
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<string>>> GetConnectionIdsByOwnersAsync(List<long> ownerIds, CancellationToken token = default);

    /// <summary>
    /// 获取连接Id
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<string>> GetConnectionIdsByOwnerAsync(long ownerId, CancellationToken token = default);

    /// <summary>
    /// 获取连接信息
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<ConnectionPoolCacheItem>>> GetConnectionsByOwnerAsync(List<long> ownerIds, CancellationToken token = default);

    /// <summary>
    /// 获取连接数量(用户)
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<long> GetCountByUserAsync(Guid userId, CancellationToken token = default);

    /// <summary>
    /// 获取连接(用户)
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<string>> GetConnectionIdsByUserAsync(Guid userId, CancellationToken token = default);

    /// <summary>
    /// 获取连接(用户)
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<ConnectionPoolCacheItem>> GetConnectionsByUserAsync(Guid userId, CancellationToken token = default);

    /// <summary>
    /// 获取连接数量(聊天对象)
    /// </summary>
    /// <param name="ownertId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<long> GetCountByOwnerAsync(long ownertId, CancellationToken token = default);

    /// <summary>
    /// 获取会话连接
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="token"></param>
    /// <returns>Dictionary: key = connId, value = chatObjectList</returns>
    Task<Dictionary<string, List<long>>> GetConnectionsBySessionAsync(Guid sessionId, CancellationToken token = default);

    /// <summary>
    /// 获取会话在线人数
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<long> GetCountBySessionAsync(Guid sessionId, CancellationToken token = default);

    /// <summary>
    /// 添加到连接池
    /// </summary>
    /// <param name="ownerSessions"></param>
    /// <returns></returns>
    Task AddSessionAsync(List<(Guid SessionId, long OwnerId)> ownerSessions);

    Task AddSessionInTransactionAsync(List<(Guid SessionId, long OwnerId)> ownerSessions, Volo.Abp.Uow.IUnitOfWork uow);

    /// <summary>
    /// 获取主机最后在线时间
    /// </summary>
    /// <returns></returns>
    Task<Dictionary<string, DateTime?>> GetAllHostsAsync();

    /// <summary>
    /// 获取总连接数
    /// </summary>
    /// <returns></returns>
    Task<long> GetTotalCountAsync();

    /// <summary>
    /// 获取主机在线连接数
    /// </summary>
    /// <param name="hosts"></param>
    /// <returns></returns>
    Task<Dictionary<string, long>> GetCountByHostsAsync(IEnumerable<string> hosts = null);

    /// <summary>
    /// 获取连接数量(主机)
    /// </summary>
    /// <param name="host"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<long> GetCountByHostAsync(string host, CancellationToken token = default);

    /// <summary>
    /// 获取连接(主机)
    /// </summary>
    /// <param name="host"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<IEnumerable<string>> GetConnectionIdsByHostAsync(string host, CancellationToken token = default);

    /// <summary>
    /// 获取在线好友数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<long> GetOnlineFriendsCountAsync(long ownerId);

    /// <summary>
    /// 获取在线好友
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<IEnumerable<OnlineFriendInfo>> GetOnlineFriendsAsync(long ownerId);

    /// <summary>
    /// 获取在线好友连接列表
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<string>>> GetOnlineFriendsConnectionIdsAsync(List<long> ownerIds);

    /// <summary>
    /// 原子检查并占用在线用户与设备槽位（自动剔除超时僵尸连接）
    /// </summary>
    Task<OnlineSlotAdmissionResult> TryAcquireOnlineSlotAsync(
        Guid userId,
        string connectionId,
        int maxOnlineUsers,
        int maxDevicesPerUser,
        int maxOnlineConnections,
        int leaseSeconds,
        bool isAdmin,
        CancellationToken token = default);

    /// <summary>
    /// 续期在线用户与设备槽位租约
    /// </summary>
    Task RenewOnlineSlotAsync(Guid userId, string connectionId, int leaseSeconds, CancellationToken token = default);

    /// <summary>
    /// 释放指定连接的在线槽位
    /// </summary>
    Task ReleaseOnlineSlotAsync(Guid userId, string connectionId, CancellationToken token = default);

    /// <summary>
    /// 清理过期成员后，获取当前去重在线用户数与在线连接数
    /// </summary>
    Task<(long OnlineUsers, long OnlineConnections)> GetOnlineCountsAsync(CancellationToken token = default);

    /// <summary>
    /// 批量查询连接所属的节点 Host 名称（单次 Redis Batch 读取 Hash 字段 Host）
    /// </summary>
    Task<Dictionary<string, string>> GetHostsByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken token = default);

    /// <summary>
    /// 清理 Redis ZSet 中已过期的在线用户、连接与设备残留记录
    /// </summary>
    Task<long> CleanupExpiredOnlineSlotsAsync(CancellationToken token = default);
}

public class OnlineSlotAdmissionResult
{
    public bool Allowed { get; set; }

    public long CurrentOnlineUsers { get; set; }

    public string CodeTag { get; set; }
}
