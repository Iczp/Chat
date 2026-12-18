using IczpNet.Chat.Clocks;
using IczpNet.Chat.Connections;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.RedisMapping;
using IczpNet.Chat.RedisServices;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Json;

namespace IczpNet.Chat.ConnectionPools;

public class OnlineManager : RedisService, IOnlineManager//, IHostedService
{
    private static readonly ConcurrentDictionary<string, (long LastTicks, ConnectionPoolCacheItem Item)> _refreshThrottleCache = new();
    private const long RefreshThrottleMs = 8000;
    private const long ThrottleCleanupIntervalMs = 10000;
    private static int _throttleCleanupRunning;
    private static long _lastThrottleCleanupTicks;

    public IOptions<ConnectionOptions> ConnectionOptions => LazyServiceProvider.LazyGetRequiredService<IOptions<ConnectionOptions>>();
    public ConnectionOptions Config => ConnectionOptions.Value;
    public ISessionUnitManager SessionUnitManager => LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>();
    public ISessionUnitCacheManager SessionUnitCacheManager => LazyServiceProvider.LazyGetRequiredService<ISessionUnitCacheManager>();
    public ICurrentHosted CurrentHosted => LazyServiceProvider.LazyGetRequiredService<ICurrentHosted>();
    public IJsonSerializer JsonSerializer => LazyServiceProvider.LazyGetRequiredService<IJsonSerializer>();
    public IConnectionStatManager ConnectionStatManager => LazyServiceProvider.LazyGetRequiredService<IConnectionStatManager>();
    public IRedisOverloadGuard RedisOverloadGuard => LazyServiceProvider.LazyGetRequiredService<IRedisOverloadGuard>();
    protected override TimeSpan? CacheExpire => TimeSpan.FromSeconds(ConnectionOptions.Value.ConnectionCacheExpirationSeconds);
    protected virtual string Prefix => $"{Options.Value.KeyPrefix}{ConnectionOptions.Value.AllConnectionsCacheKey}:";

    /// <summary>
    /// connKey
    /// </summary>
    /// <param name="connectionId"></param>
    /// <returns></returns>
    private RedisKey ConnHashKey(string connectionId) => $"{Prefix}Conns:{connectionId}";

    /// <summary>
    /// host -> sorted set of connection ids (score = ticks)
    /// </summary>
    /// <param name="hostName"></param>
    /// <returns></returns>
    private RedisKey HostConnZsetKey(string hostName) => $"{Prefix}Hosts:{hostName}";

    /// <summary>
    /// 会话连接
    /// key: connectionId,
    /// value: [ownerId],
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionConnHashKey(Guid sessionId) => $"{Prefix}Sessions:{sessionId}";

    /// <summary>
    /// 设备
    /// key: connectionId,
    /// value: deviceType:eviceId,
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey DeviceHashKey(long ownerId) => $"{Prefix}Devices:{ownerId}";

    /// <summary>
    /// Parse ownerId from DeviceHashKey
    /// </summary>
    /// <param name="deviceHashKey"></param>
    /// <returns>ownerId</returns>
    private static long? ParseDeviceHashKey(string deviceHashKey) => long.TryParse(deviceHashKey.Split(":").Last(), out var ownerId) ? ownerId : null;

    /// <summary>
    /// 最后连接时间
    /// element: deviceType:deviceId,
    /// score: unixTime,
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey LastOnlineZsetKey(long ownerId) => $"{Prefix}Lasts:{ownerId}";

    /// <summary>
    /// 
    /// </summary>
    /// <param name="firendOwnerId"></param>
    /// <returns></returns>
    private RedisKey FriendsConnsHashKey(long firendOwnerId) => $"{Prefix}Friends:{firendOwnerId}";

    /// <summary>
    /// 用户连接
    /// key: connectionId,
    /// value: ownerId[],
    /// </summary>
    /// <param name="userId"></param>
    /// <returns></returns>
    private RedisKey UserConnKey(Guid userId) => $"{Prefix}Users:{userId}";

    /// <summary>
    /// App连接
    /// key: connectionId,
    /// value: appId,
    /// </summary>
    /// <param name="appId"></param>
    /// <returns></returns>
    private RedisKey AppSetKey(string appId) => $"{Prefix}Apps:{appId}";

    /// <summary>
    /// Client连接
    /// key: connectionId,
    /// value: clientId,
    /// </summary>
    /// <param name="clientId"></param>
    /// <returns></returns>
    private RedisKey ClientSetKey(string clientId) => $"{Prefix}Clients:{clientId}";

    /// <summary>
    /// 所有主机
    /// </summary>
    /// <returns></returns>
    private RedisKey AllHostZsetKey() => $"{Prefix}AllHosts";

    private RedisKey ActiveUsersZsetKey() => $"{Prefix}ActiveUsers";
    private RedisKey ActiveConnsZsetKey() => $"{Prefix}ActiveConns";
    private RedisKey UserActiveDevicesZsetKey(string userIdStr) => $"{Prefix}UserActiveDevices:{userIdStr}";

    /// <summary>
    /// 100% compatible with Redis 3.2+ (ZREMRANGEBYSCORE, ZSCORE, ZCARD, ZADD, PEXPIRE).
    /// Atomically purges expired zombie connections, enforces MaxOnlineUsers (deduplicated by UserId),
    /// MaxDevicesPerUser, MaxOnlineConnections, and Admin escape bypass.
    /// </summary>
    public const string OnlineAdmissionLuaScript = @"
-- KEYS[1] = ActiveUsers ZSet (member: userId, score: expireAtMs)
-- KEYS[2] = UserActiveDevices:{userId} ZSet (member: connectionId, score: expireAtMs)
-- KEYS[3] = ActiveConns ZSet (member: connectionId, score: expireAtMs)
-- ARGV[1] = userId
-- ARGV[2] = connectionId
-- ARGV[3] = nowMs
-- ARGV[4] = expireAtMs
-- ARGV[5] = maxOnlineUsers
-- ARGV[6] = maxDevicesPerUser
-- ARGV[7] = maxOnlineConnections
-- ARGV[8] = isAdmin ('1' or '0')

local nowMs = tonumber(ARGV[3])
local expireMs = tonumber(ARGV[4])
local ttlMs = expireMs - nowMs + 10000

redis.call('ZREMRANGEBYSCORE', KEYS[1], '-inf', nowMs)
redis.call('ZREMRANGEBYSCORE', KEYS[2], '-inf', nowMs)
redis.call('ZREMRANGEBYSCORE', KEYS[3], '-inf', nowMs)

if ARGV[8] == '1' then
    return {1, redis.call('ZCARD', KEYS[1]), 'ADMIN_BYPASS'}
end

local maxConns = tonumber(ARGV[7])
local connAlready = redis.call('ZSCORE', KEYS[3], ARGV[2])
if (not connAlready) and (maxConns >= 0) and (redis.call('ZCARD', KEYS[3]) >= maxConns) then
    return {0, redis.call('ZCARD', KEYS[1]), 'MAX_CONNECTIONS'}
end

local userScore = redis.call('ZSCORE', KEYS[1], ARGV[1])
if userScore then
    local maxDevices = tonumber(ARGV[6])
    local devExists = redis.call('ZSCORE', KEYS[2], ARGV[2])
    if (not devExists) and (maxDevices > 0) and (redis.call('ZCARD', KEYS[2]) >= maxDevices) then
        return {0, redis.call('ZCARD', KEYS[1]), 'MAX_DEVICES'}
    end
    redis.call('ZADD', KEYS[1], expireMs, ARGV[1])
    redis.call('ZADD', KEYS[2], expireMs, ARGV[2])
    redis.call('ZADD', KEYS[3], expireMs, ARGV[2])
    redis.call('PEXPIRE', KEYS[2], ttlMs)
    return {1, redis.call('ZCARD', KEYS[1]), 'RENEWED'}
end

local currentOnline = redis.call('ZCARD', KEYS[1])
local maxOnline = tonumber(ARGV[5])
if (maxOnline >= 0) and (currentOnline >= maxOnline) then
    return {0, currentOnline, 'MAX_USERS'}
end

redis.call('ZADD', KEYS[1], expireMs, ARGV[1])
redis.call('ZADD', KEYS[2], expireMs, ARGV[2])
redis.call('ZADD', KEYS[3], expireMs, ARGV[2])
redis.call('PEXPIRE', KEYS[2], ttlMs)
return {1, currentOnline + 1, 'OK'}
";

    public const string OnlineReleaseLuaScript = @"
-- KEYS[1] = ActiveUsers ZSet
-- KEYS[2] = UserActiveDevices:{userId} ZSet
-- KEYS[3] = ActiveConns ZSet
-- ARGV[1] = userId
-- ARGV[2] = connectionId
-- ARGV[3] = nowMs

redis.call('ZREM', KEYS[2], ARGV[2])
redis.call('ZREM', KEYS[3], ARGV[2])
redis.call('ZREMRANGEBYSCORE', KEYS[2], '-inf', tonumber(ARGV[3]))
if redis.call('ZCARD', KEYS[2]) == 0 then
    redis.call('ZREM', KEYS[1], ARGV[1])
    redis.call('DEL', KEYS[2])
end
return 1
";

    private void HashSetConn(IBatch batch, ConnectionPoolCacheItem connectionPool)
    {
        var connKey = ConnHashKey(connectionPool.ConnectionId);
        var hashEntries = MapToHashEntries(connectionPool);
        _ = batch.HashSetAsync(connKey, hashEntries);
        Expire(batch, connKey);
    }

    private void SortedSetHostConn(IBatch batch, ConnectionPoolCacheItem connectionPool)
         => SortedSetIf(!string.IsNullOrWhiteSpace(connectionPool.Host), () => HostConnZsetKey(connectionPool.Host), connectionPool.ConnectionId, Clock.Now.ToUnixTimeMilliseconds(), batch: batch, expiry: CacheExpire);

    private void HashSetUserConn(IBatch batch, ConnectionPoolCacheItem connectionPool)
        => HashSetIf(connectionPool.UserId.HasValue, () => UserConnKey(connectionPool.UserId.Value), connectionPool.ConnectionId, JsonSerializer.Serialize(connectionPool.ChatObjectIdList ?? []), batch: batch, expiry: CacheExpire);

    private void SortedSetAppConn(IBatch batch, ConnectionPoolCacheItem connectionPool)
        => SortedSetIf(!string.IsNullOrWhiteSpace(connectionPool.AppId), () => AppSetKey(connectionPool.AppId), connectionPool.ConnectionId, Clock.Now.ToUnixTimeMilliseconds(), batch: batch, expiry: CacheExpire);

    private void SortedSetClientConn(IBatch batch, ConnectionPoolCacheItem connectionPool)
        => SortedSetIf(!string.IsNullOrWhiteSpace(connectionPool.ClientId), () => ClientSetKey(connectionPool.ClientId), connectionPool.ConnectionId, Clock.Now.ToUnixTimeMilliseconds(), batch: batch, expiry: CacheExpire);

    private void HashSetDevice(IBatch batch, ConnectionPoolCacheItem connectionPool)
    {
        var ownerIds = connectionPool.ChatObjectIdList ?? [];
        foreach (var ownerId in ownerIds)
        {
            HashSetIf(true, () => DeviceHashKey(ownerId), connectionPool.ConnectionId, DeviceElement.Create(connectionPool.DeviceType, connectionPool.DeviceId, connectionPool.Host), batch: batch, expiry: CacheExpire);
        }

    }

    private static void HashSetFriendsAction(List<long> ownerIds, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap, Action<long, SessionUnitElement> eachAction)
    {
        foreach (var ownerId in ownerIds)
        {
            //friend latest
            var friends = friendsMap.GetValueOrDefault(ownerId);
            foreach (var item in friends)
            {
                eachAction(ownerId, item);
            }
        }
    }

    private void HashSetAndRefreshFriendsConns(IBatch batch, List<long> ownerIds, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap, string connectionId)
    {
        if (!Config.IsEnableExclusiveStatFriends)
        {
            return;
        }
        HashSetFriendsAction(ownerIds, friendsMap, (ownerId, element) =>
        {
            //Friends Conns
            var friendConnsHashKey = FriendsConnsHashKey(element.DestinationId);
            if (!string.IsNullOrWhiteSpace(connectionId))
            {
                batch.HashSetAsync(friendConnsHashKey, connectionId, element);
            }
            Expire(batch, friendConnsHashKey);
        });
    }

    private void RemoveFriendsConn(IBatch batch, List<long> ownerIds, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap, string connectionId)
    {
        if (!Config.IsEnableExclusiveStatFriends)
        {
            return;
        }
        HashSetFriendsAction(ownerIds, friendsMap, (ownerId, element) =>
        {
            //Friends Conns
            var friendConnsHashKey = FriendsConnsHashKey(element.DestinationId);
            batch.HashDeleteAsync(friendConnsHashKey, connectionId);
            Expire(batch, friendConnsHashKey);
        });
    }
    private void HashSetSessionConn(IBatch batch, ConnectionPoolCacheItem connectionPool, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap)
    {
        var sessionOwnersMap = BuildSessionChatObjects(friendsMap);
        var connectionId = connectionPool.ConnectionId;
        foreach (var kv in sessionOwnersMap)
        {
            var sessionId = kv.Key;
            var ownerIds = kv.Value;
            var sessionConnKey = SessionConnHashKey(sessionId);
            var ownerIdsStr = ToJson(ownerIds);
            _ = batch.HashSetAsync(sessionConnKey, connectionId, ownerIdsStr);
            Expire(batch, sessionConnKey);
        }
    }

    private string ToJson(List<long> ownerIds)
    {
        return JsonSerializer.Serialize(ownerIds ?? []);
    }

    private static HashEntry[] MapToHashEntries(ConnectionPoolCacheItem connectionPool)
    {
        return RedisMapper.ToHashEntries(connectionPool);
    }

    /// <summary>
    /// Build dictionary: sessionId -> ownerSessions of ownerIds
    /// More efficient than repeated LINQ GroupBy
    /// </summary>
    private static Dictionary<Guid, List<long>> BuildSessionChatObjects(Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap)
    {
        var dict = new Dictionary<Guid, List<long>>(friendsMap.Count * 2);
        foreach (var kv in friendsMap)
        {
            var ownerId = kv.Key;
            var sessionList = kv.Value.Select(x => x.SessionId);
            if (sessionList == null) continue;
            foreach (var friend in sessionList)
            {
                if (!dict.TryGetValue(friend, out var owners))
                {
                    owners = new List<long>(4);
                    dict[friend] = owners;
                }
                owners.Add(ownerId);
            }
        }
        return dict;
    }

    /// <summary>
    /// 获取好友会话
    /// key: ownerId
    /// value: sessionId[]
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    private Task<Dictionary<long, IEnumerable<SessionUnitElement>>> LoadFriendsMapAsync(List<long> ownerIds)
    {
        return SessionUnitManager.LoadFriendsMapAsync(ownerIds);
    }

    public async Task<KeyValuePair<string, ConnectionPoolCacheItem>[]> GetManyAsync(IEnumerable<string> ids)
    {
        if (ids == null) return [];

        var idList = ids.ToList();
        if (idList.Count == 0) return [];

        var batch = Database.CreateBatch();
        var tasks = new List<Task<HashEntry[]>>(idList.Count);

        // pipeline 全部 HashGetAll
        foreach (var unitId in idList)
        {
            tasks.Add(batch.HashGetAllAsync(ConnHashKey(unitId)));
        }

        // 一次提交（高性能关键点）
        batch.Execute();

        // 等待全部完成
        var resultEntries = await Task.WhenAll(tasks);

        // 构建结果
        var result = new KeyValuePair<string, ConnectionPoolCacheItem>[idList.Count];

        for (int i = 0; i < idList.Count; i++)
        {
            var entries = resultEntries[i];

            var item =
                (entries == null || entries.Length == 0)
                ? null
                : RedisMapper.ToObject<ConnectionPoolCacheItem>(entries);

            result[i] = new KeyValuePair<string, ConnectionPoolCacheItem>(idList[i], item);
        }

        return result;
    }

    //[UnitOfWork]
    public async Task<bool> ConnectedAsync(ConnectionPoolCacheItem connectionPool, CancellationToken token = default)
    {
        await MeasureAsync(nameof(CreateAsync), () => CreateAsync(connectionPool, token));

        await ConnectionStatManager.RecordConnectionAsync();

        var currentOnlineCount = await GetTotalCountAsync();

        await ConnectionStatManager.RecordOnlinePeakAsync(currentOnlineCount, "OnConnected");

        return true;
    }

    protected async Task<bool> CreateAsync(ConnectionPoolCacheItem connectionPool, CancellationToken token = default)
    {
        // Read batch: try to get owner sessions from redis
        var ownerIds = connectionPool.ChatObjectIdList ?? [];
        var connectionId = connectionPool.ConnectionId;
        var userId = connectionPool.UserId;
        Logger.LogInformation($"[CreateAsync] connectionId:{connectionId},userId:{userId},ownerIds:{ownerIds.JoinAsString(",")}");



        var batch = Database.CreateBatch();

        // Host: use sorted set for timestamped connections
        SortedSetHostConn(batch, connectionPool);

        //User
        HashSetUserConn(batch, connectionPool);
        // App
        SortedSetAppConn(batch, connectionPool);
        // Client
        SortedSetClientConn(batch, connectionPool);

        // connectionPool hash
        HashSetConn(batch, connectionPool);

        // chatObject -> connection hash (owner conn mapping)
        HashSetDevice(batch, connectionPool);

        // 更新主机
        SortedSetIf(true, () => AllHostZsetKey(), CurrentHosted.Name, Clock.Now.ToUnixTimeMilliseconds(), batch: batch, expiry: CacheExpire);

        if (Config.IsEnableExclusiveStatFriends || Config.IsEnableExclusiveStatSession)
        {
            // 预加载好友会话
            var friendsMap = await LoadFriendsMapAsync(ownerIds);

            //Friends Conns
            HashSetAndRefreshFriendsConns(batch, ownerIds, friendsMap, connectionId);

            if (!Config.IsEnableExclusiveStatSession)
            {
                // session -> connection hash (session -> connId : owners joined)
                HashSetSessionConn(batch, connectionPool, friendsMap);
            }
        }

        batch.Execute();

        Logger.LogInformation($"[CreateAsync] writeBatch.Execute()");

        return true;
    }

    public virtual Task<ConnectionPoolCacheItem> UpdateActiveTimeAsync(string connectionId, CancellationToken token = default)
    {
        return MeasureAsync(nameof(RefreshExpireAsync), () => RefreshExpireAsync(connectionId, token));
    }


    protected virtual async Task<ConnectionPoolCacheItem> RefreshExpireAsync(string connectionId, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();

        var nowTicks = Environment.TickCount64;
        if (_refreshThrottleCache.TryGetValue(connectionId, out var cached) && nowTicks - cached.LastTicks < RefreshThrottleMs)
        {
            return cached.Item;
        }

        Logger.LogInformation($"[RefreshExpireAsync] connectionId={connectionId}");

        var stopwatch = Stopwatch.StartNew();

        var connectionPool = await GetAsync(connectionId, token);

        Logger.LogInformation("[RefreshExpireAsync] GetAsync connectionId={connectionId}, Elapsed: {Elapsed}ms", connectionId, stopwatch.ElapsedMilliseconds);

        if (connectionPool == null)
        {
            _refreshThrottleCache.TryRemove(connectionId, out _);
            Logger.LogInformation("connectionPool is null,connectionId={connectionId}", connectionId);
            return null;
        }

        var ownerIds = connectionPool.ChatObjectIdList;



        Logger.LogInformation("[RefreshExpireAsync] GetFriendsMapAsync ownerIds=[{ownerIds}], Elapsed: {Elapsed}ms", ownerIds.JoinAsString(","), stopwatch.ElapsedMilliseconds);

        var now = Clock.Now;

        var batch = Database.CreateBatch();

        var unixTime = now.ToUnixTimeMilliseconds();

        // Refresh expire on owner session sets, owner conn hashes, session conn hashes
        foreach (var ownerId in ownerIds)
        {
            //Expire(batch, OwnerSessionsHashKey(ownerId));
            Expire(batch, DeviceHashKey(ownerId));
            //latest
            _ = batch.SortedSetAddAsync(LastOnlineZsetKey(ownerId), DeviceElement.Create(connectionPool.DeviceType, connectionPool.DeviceId), unixTime);
        }

        // Host: update timestamp in sorted set
        SortedSetIf(!string.IsNullOrWhiteSpace(connectionPool.Host), () => HostConnZsetKey(connectionPool.Host), connectionId, unixTime, batch: batch, expiry: CacheExpire);

        // User: update 
        ExpireIf(connectionPool.UserId.HasValue, () => UserConnKey(connectionPool.UserId.Value), batch: batch);

        if (connectionPool.UserId.HasValue)
        {
            var licenseOpts = LazyServiceProvider?.LazyGetService<IOptions<IczpNet.Chat.Options.LicenseOptions>>();
            var leaseSeconds = Math.Max(15, licenseOpts?.Value?.OnlineLeaseSeconds ?? IczpNet.Chat.Licenses.LicenseConsts.DefaultOnlineLeaseSeconds);
            await RenewOnlineSlotAsync(connectionPool.UserId.Value, connectionId, leaseSeconds, token);
        }

        // App
        ExpireIf(!string.IsNullOrWhiteSpace(connectionPool.AppId), () => AppSetKey(connectionPool.AppId), batch: batch);

        // Client
        ExpireIf(!string.IsNullOrWhiteSpace(connectionPool.ClientId), () => ClientSetKey(connectionPool.ClientId), batch: batch);

        // ActiveTime
        HashSetIf(true, () => ConnHashKey(connectionId), nameof(ConnectionPoolCacheItem.ActiveTime), now.ToRedisValue(), batch: batch, expiry: CacheExpire);

        Expire(batch, AllHostZsetKey());

        if (Config.IsEnableExclusiveStatSession || Config.IsEnableExclusiveStatFriends)
        {
            var friendsMap = await LoadFriendsMapAsync(ownerIds);
            // [key多:1] Friends 如果启用,这个Key较多
            HashSetAndRefreshFriendsConns(batch, ownerIds, friendsMap, null);

            if (Config.IsEnableExclusiveStatSession)
            {
                // SessionConn
                RefreshSessionExpire(batch, friendsMap);
            }
        }

        batch.Execute();

        Logger.LogInformation("[RefreshExpireAsync]  batch.Execute, Elapsed: {Elapsed}ms", stopwatch.ElapsedMilliseconds);

        connectionPool.ActiveTime = now;

        if (_refreshThrottleCache.Count > 20000 &&
            nowTicks - Volatile.Read(ref _lastThrottleCleanupTicks) >= ThrottleCleanupIntervalMs &&
            Interlocked.CompareExchange(ref _throttleCleanupRunning, 1, 0) == 0)
        {
            try
            {
                Volatile.Write(ref _lastThrottleCleanupTicks, nowTicks);
                foreach (var kv in _refreshThrottleCache)
                {
                    if (nowTicks - kv.Value.LastTicks >= RefreshThrottleMs * 2)
                    {
                        _refreshThrottleCache.TryRemove(kv.Key, out _);
                    }
                }
            }
            finally
            {
                Volatile.Write(ref _throttleCleanupRunning, 0);
            }
        }
        _refreshThrottleCache[connectionId] = (nowTicks, connectionPool);

        return connectionPool;
    }

    private void RefreshSessionExpire(IBatch batch, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap)
    {
        var sessionChatObjectMap = BuildSessionChatObjects(friendsMap);
        foreach (var kv in sessionChatObjectMap)
        {
            Expire(batch, SessionConnHashKey(kv.Key));
        }
        Logger.LogInformation("[RefreshSessionExpire] sessionChatObjectMap count: {count}", sessionChatObjectMap.Count);
    }

    public async Task<bool> DisconnectedAsync(string connectionId, CancellationToken token = default)
    {
        _refreshThrottleCache.TryRemove(connectionId, out _);
        return await MeasureAsync(nameof(DisconnectedAsync), async () =>
        {
            var batch = Database.CreateBatch();
            await DeleteConnctionAsync(batch, connectionId, token);
            batch.Execute();
            return true;
        });
    }

    protected virtual async Task DeleteConnctionAsync(IBatch batch, string connectionId, CancellationToken token = default)
    {
        var connectionPool = await GetAsync(connectionId, token);

        if (connectionPool == null)
        {
            Logger.LogInformation("connectionPool is null,connectionId={connectionId}", connectionId);
            return;
        }

        var ownerIds = connectionPool.ChatObjectIdList ?? [];

        

        // OwnerDevice
        RemoveDevice(batch, connectionId, ownerIds);

        // Host
        SortedRemoveIf(!string.IsNullOrWhiteSpace(connectionPool.Host), () => HostConnZsetKey(connectionPool.Host), connectionId, refreshExpire: true, batch: batch);

        // User
        HashRemoveIf(connectionPool.UserId.HasValue, () => UserConnKey(connectionPool.UserId.Value), connectionId, refreshExpire: true, batch: batch);

        // AppId
        SortedRemoveIf(!string.IsNullOrEmpty(connectionPool.AppId), () => AppSetKey(connectionPool.AppId), connectionId, refreshExpire: true, batch: batch);

        // ClientId
        SortedRemoveIf(!string.IsNullOrEmpty(connectionPool.ClientId), () => ClientSetKey(connectionPool.ClientId), connectionId, refreshExpire: true, batch: batch);

        if(Config.IsEnableExclusiveStatFriends || Config.IsEnableExclusiveStatSession)
        {
            // Get sessions per owner (batched inside)
            var friendsMap = await LoadFriendsMapAsync(ownerIds);

            // Friends
            RemoveFriendsConn(batch, ownerIds, friendsMap, connectionId);

            if (Config.IsEnableExclusiveStatSession)
            {
                // SessionConn
                RemoveSessionConn(batch, connectionId, friendsMap);
            }
        }

        // Delete conn hash
        _ = batch.KeyDeleteAsync(ConnHashKey(connectionId));

        if (connectionPool.UserId.HasValue)
        {
            await ReleaseOnlineSlotAsync(connectionPool.UserId.Value, connectionId, token);
        }
    }

    private void RemoveDevice(IBatch batch, string connectionId, List<long> ownerIds)
    {
        foreach (var ownerId in ownerIds)
        {
            HashRemoveIf(true, () => DeviceHashKey(ownerId), connectionId, refreshExpire: true, batch: batch);
        }
    }

    private void RemoveSessionConn(IBatch batch, string connectionId, Dictionary<long, IEnumerable<SessionUnitElement>> friendsMap)
    {
        var sessionChatObjects = BuildSessionChatObjects(friendsMap);
        foreach (var kv in sessionChatObjects)
        {
            HashRemoveIf(true, () => SessionConnHashKey(kv.Key), connectionId, refreshExpire: true, batch: batch);
        }
    }

    public async Task<long> DeleteByHostNameAsync(string hostHame)
    {
        // get connection ids from sorted set (members only)
        var connIds = (await GetConnectionIdsByHostAsync(hostHame)).ToList();

        if (connIds == null || connIds.Count == 0)
        {
            return 0;
        }

        var batch = Database.CreateBatch();

        foreach (var connectionId in connIds)
        {
            // DeleteConnctionAsync will schedule deletes on batch
            await DeleteConnctionAsync(batch, connectionId);
        }

        // remove host in allHosts
        _ = batch.SortedSetRemoveAsync(AllHostZsetKey(), CurrentHosted.Name);
        batch.Execute();

        return connIds.Count;
    }

    // These methods implement IHostedService (if you want them enabled, uncomment interface)
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await MeasureAsync(nameof(StartAsync), async () =>
        {
            Logger.LogWarning($"[App Start] DeleteByHostNameAsync,HostName:{CurrentHosted.Name}");

            await DeleteByHostNameAsync(CurrentHosted.Name);

            //var batch = Database.CreateBatch();
            //SortedSetIf(true, () => AllHostZsetKey(), CurrentHosted.Name, Clock.Now.ToUnixTimeMilliseconds(), batch: batch);
            //batch.Execute();

            return true;
        });
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await MeasureAsync(nameof(StopAsync), async () =>
        {
            Logger.LogWarning($"[App Stop] DeleteByHostNameAsync,HostName:{CurrentHosted.Name}");

            await DeleteByHostNameAsync(CurrentHosted.Name);

            await Database.SortedSetRemoveAsync(AllHostZsetKey(), CurrentHosted.Name);

            return true;
        });

    }

    public async Task<ConnectionPoolCacheItem> GetAsync(string connectionId, CancellationToken token = default) => (await GetManyAsync([connectionId], token)).FirstOrDefault().Value;

    public Task<KeyValuePair<string, ConnectionPoolCacheItem>[]> GetManyAsync(IEnumerable<string> connectionIds, CancellationToken token = default) => GetManyHashSetAsync<string, ConnectionPoolCacheItem>(connectionIds, ConnHashKey, token);

    public async Task<Dictionary<string, string>> GetHostsByConnectionIdsAsync(IEnumerable<string> connectionIds, CancellationToken token = default)
    {
        var ids = connectionIds?
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ids == null || ids.Count == 0)
        {
            return result;
        }

        var batch = Database.CreateBatch();
        var hostField = (RedisValue)nameof(ConnectionPoolCacheItem.Host);
        var tasks = ids.ToDictionary(id => id, id => batch.HashGetAsync(ConnHashKey(id), hostField), StringComparer.Ordinal);
        batch.Execute();
        await Task.WhenAll(tasks.Values);

        foreach (var (id, task) in tasks)
        {
            var value = task.Result;
            if (value.HasValue)
            {
                var host = value.ToString();
                if (!string.IsNullOrWhiteSpace(host))
                {
                    result[id] = host;
                }
            }
        }

        return result;
    }

    public async Task<bool> IsOnlineAsync(Guid userId, CancellationToken token = default)
    {
        var length = await Database.HashLengthAsync(UserConnKey(userId));
        return length > 0;
    }

    public async Task<bool> IsOnlineAsync(long ownertId, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var length = await Database.HashLengthAsync(DeviceHashKey(ownertId));
        return length > 0;
    }
    public async Task<Dictionary<long, bool>> IsOnlineAsync(IEnumerable<long> ownerIds, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var ownerIdsList = ownerIds.Distinct().ToList();
        var keys = ownerIdsList.Select(DeviceHashKey);
        var onlineMap = await BatchKeyExistsAsync(keys);
        var onlineOwnerIds = onlineMap.Where(x => x.Value)
            .Select(x => ParseDeviceHashKey(x.Key))
            .Where(x => x.HasValue)
            .Select(x => x.Value);
        return ownerIdsList.ToDictionary(x => x, x => onlineOwnerIds.Contains(x));
    }

    public async Task<IEnumerable<LastOnline>> GetLastOnlineAsync(long ownertId, CancellationToken token = default)
    {
        var sortedSetEntries = await Database.SortedSetRangeByScoreWithScoresAsync(LastOnlineZsetKey(ownertId), order: Order.Descending);
        return sortedSetEntries.Select(x =>
        {
            var element = DeviceElement.Parse(x.Element);
            return new LastOnline()
            {
                OwnerId = ownertId,
                DeviceId = element.DeviceId,
                DeviceType = element.DeviceType,
                LastTime = x.Score.ToUtcDateTime(),
            };
        });
    }

    public async Task<IEnumerable<string>> GetDeviceTypesAsync(long ownertId, CancellationToken token = default)
    {
        var key = DeviceHashKey(ownertId);

        var values = await Database.HashValuesAsync(key);
        if (values == null || values.Length == 0)
        {
            return [];
        }

        // DeviceType:DeviceId
        return values
            .Select(DeviceElement.Parse)
            .Select(x => x.DeviceType)
            .Distinct();
    }

    public async Task<Dictionary<long, IEnumerable<string>>> GetDeviceTypesAsync(List<long> ownerIds, CancellationToken token = default)
    {
        return (await GetDevicesAsync(ownerIds, token))
            .ToDictionary(
                x => x.Key,
                x => x.Value.Select(d => d.DeviceType)
             );
    }

    public async Task<Dictionary<long, IEnumerable<DeviceModel>>> GetDevicesAsync(List<long> ownerIds, CancellationToken token = default)
    {
        var result = new Dictionary<long, IEnumerable<DeviceModel>>(ownerIds.Count);

        if (ownerIds == null || ownerIds.Count == 0)
        {
            return result;
        }

        // 批量读取
        var batch = Database.CreateBatch();
        // ownerId -> HashGetAllAsync Task
        var taskMap = ownerIds.ToDictionary(x => x, x => batch.HashGetAllAsync(DeviceHashKey(x)));

        batch.Execute();

        await Task.WhenAll(taskMap.Values);

        // ownerId -> DeviceModel[]
        return taskMap
            .Where(x => x.Value.Result.Length > 0)
            .ToDictionary(x => x.Key, x => x.Value.Result.Select(v =>
            {
                var device = DeviceElement.Parse(v.Value);
                return new DeviceModel()
                {
                    OwnerId = x.Key,
                    ConnectionId = v.Name.ToString(),
                    DeviceType = device.DeviceType,
                    DeviceId = device.DeviceId,
                    Host = device.Host,
                };
            }));
    }


    public async Task<Dictionary<long, IEnumerable<DeviceModel>>> GetDevicesByUserAsync(Guid userId, CancellationToken token = default)
    {
        var entries = await Database.HashGetAllAsync(UserConnKey(userId));

        var ownerIds = entries.SelectMany(x => x.Value.ToList<long>()).Distinct().ToList();

        return await GetDevicesAsync(ownerIds, token);
    }

    public async Task<Dictionary<long, IEnumerable<string>>> GetConnectionIdsByOwnersAsync(List<long> ownerIds, CancellationToken token = default)
    {
        return (await GetDevicesAsync(ownerIds, token))
           .ToDictionary(
               x => x.Key,
               x => x.Value
                   .Select(d => d.ConnectionId)
            );
    }

    public async Task<IEnumerable<string>> GetConnectionIdsByOwnerAsync(long ownerId, CancellationToken token = default)
    {
        return (await GetConnectionIdsByOwnersAsync([ownerId], token)).GetValueOrDefault(ownerId);
    }

    public async Task<Dictionary<long, IEnumerable<ConnectionPoolCacheItem>>> GetConnectionsByOwnerAsync(List<long> ownerIds, CancellationToken token = default)
    {
        var connIdMap = await GetConnectionIdsByOwnersAsync(ownerIds, token);

        var connIdList = connIdMap.SelectMany(x => x.Value).Distinct().ToList();

        var connMap = (await GetManyAsync(connIdList, token)).ToDictionary();

        return connIdMap.ToDictionary(x => x.Key, x => x.Value.Select(v => connMap[v]));
    }

    public async Task<IEnumerable<string>> GetConnectionIdsByUserAsync(Guid userId, CancellationToken token = default)
    {
        var values = await Database.HashKeysAsync(UserConnKey(userId));
        return values.Select(x => x.ToString());
    }

    public async Task<IEnumerable<ConnectionPoolCacheItem>> GetConnectionsByUserAsync(Guid userId, CancellationToken token = default)
    {
        var connIdList = await GetConnectionIdsByUserAsync(userId, token);
        var connMap = (await GetManyAsync(connIdList, token)).ToDictionary();
        return connMap.Select(x => x.Value);
    }

    public async Task<long> GetCountByUserAsync(Guid userId, CancellationToken token = default)
    {
        return await Database.HashLengthAsync(UserConnKey(userId));
    }

    public async Task<long> GetCountByOwnerAsync(long ownerId, CancellationToken token = default)
    {
        return await Database.HashLengthAsync(DeviceHashKey(ownerId));
    }

    public async Task<Dictionary<string, List<long>>> GetConnectionsBySessionAsync(Guid sessionId, CancellationToken token = default)
    {
        // Hash entry: field = connId, value = [1,2,3]
        var entries = await Database.HashGetAllAsync(SessionConnHashKey(sessionId));

        return entries.ToDictionary(x => x.Name.ToString(), x => x.Value.ToList<long>());
    }

    public async Task<long> GetCountBySessionAsync(Guid sessionId, CancellationToken token = default)
    {
        return await Database.HashLengthAsync(SessionConnHashKey(sessionId));
    }

    // Decimal strings preserve Int64 owner IDs without Lua double precision loss.
    private const string AddTransactionalSessionScript = @"
local existing = redis.call('HGET', KEYS[1], ARGV[1]) or '[]'
if not string.match(existing, '^%s*%[[%d,%-%s]*%]%s*$') then return redis.error_reply('Invalid session connection owner list') end
local values, present, added = {}, {}, {}
for value in string.gmatch(existing, '%-?%d+') do
    if not present[value] then present[value] = true; values[#values+1] = value end
end
if redis.call('EXISTS', KEYS[2]) == 1 then return 0 end
for i=4,#ARGV do
    local value = ARGV[i]
    if not present[value] then present[value] = true; values[#values+1] = value; added[#added+1] = value end
end
redis.call('SET', KEYS[2], table.concat(added, ','), 'EX', ARGV[3])
if #added > 0 then
    redis.call('HSET', KEYS[1], ARGV[1], '[' .. table.concat(values, ',') .. ']')
    if tonumber(ARGV[2]) > 0 then redis.call('EXPIRE', KEYS[1], ARGV[2]) end
end
return #added";

    private const string RollbackTransactionalSessionScript = @"
local added = redis.call('GET', KEYS[2])
if not added then return 0 end
local existing = redis.call('HGET', KEYS[1], ARGV[1])
if existing then
    if not string.match(existing, '^%s*%[[%d,%-%s]*%]%s*$') then return redis.error_reply('Invalid session connection owner list') end
    local remove, remaining = {}, {}
    for value in string.gmatch(added, '%-?%d+') do remove[value] = true end
    for value in string.gmatch(existing, '%-?%d+') do if not remove[value] then remaining[#remaining+1] = value end end
    if #remaining == 0 then redis.call('HDEL', KEYS[1], ARGV[1])
    else redis.call('HSET', KEYS[1], ARGV[1], '[' .. table.concat(remaining, ',') .. ']') end
end
redis.call('UNLINK', KEYS[2])
return 1";

    public async Task AddSessionInTransactionAsync(List<(Guid SessionId, long OwnerId)> ownerSessions, Volo.Abp.Uow.IUnitOfWork uow)
    {
        ArgumentNullException.ThrowIfNull(ownerSessions);
        if (uow?.Options.IsTransactional != true)
            throw new InvalidOperationException("Transactional session connection updates require a SQL transaction.");
        if (ownerSessions.Count == 0) return;
        var devices = await GetDevicesAsync(ownerSessions.Select(x => x.OwnerId).Distinct().ToList());
        var plans = ownerSessions.Where(x => devices.ContainsKey(x.OwnerId))
            .SelectMany(x => devices[x.OwnerId].Select(d => (x.SessionId, x.OwnerId, d.ConnectionId)))
            .GroupBy(x => (x.SessionId, x.ConnectionId))
            .Select(g => (Key: SessionConnHashKey(g.Key.SessionId), Connection: g.Key.ConnectionId,
                Owners: g.Select(x => x.OwnerId).Distinct().ToArray(),
                Marker: (RedisKey)$"{Prefix}RoomPending:{uow.Id:N}:{Guid.NewGuid():N}"))
            .ToList();
        if (plans.Count == 0) return;
        var database = Database;
        uow.Failed += (_, _) =>
        {
            if (uow.IsCompleted) return;
            try
            {
                Task.WhenAll(plans.Select(p => database.ScriptEvaluateAsync(RollbackTransactionalSessionScript,
                    [p.Key, p.Marker], [p.Connection]))).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Failed to roll back room connection pool updates for unit of work {UnitOfWorkId}", uow.Id);
            }
        };
        uow.OnCompleted(async () =>
        {
            try { await database.KeyDeleteAsync(plans.Select(p => p.Marker).ToArray()); }
            catch (Exception ex) { Logger.LogWarning(ex, "Failed to remove committed room connection markers for unit of work {UnitOfWorkId}", uow.Id); }
        });
        var expiry = Math.Max(1, (long)(CacheExpire?.TotalSeconds ?? 300));
        var markerExpiry = Math.Max(expiry, 86400);
        var batch = database.CreateBatch();
        var writes = plans.Select(p =>
        {
            var args = new List<RedisValue> { p.Connection, expiry, markerExpiry };
            args.AddRange(p.Owners.Select(x => (RedisValue)x));
            return batch.ScriptEvaluateAsync(AddTransactionalSessionScript, [p.Key, p.Marker], args.ToArray());
        }).ToArray();
        batch.Execute();
        await Task.WhenAll(writes);
    }

    public async Task AddSessionAsync(List<(Guid SessionId, long OwnerId)> ownerSessions)
    {
        Logger.LogInformation("AddUnitsAsync");

        foreach (var unit in ownerSessions)
        {
            Logger.LogInformation($"(Guid SessionId, long OwnerId): ({unit})");
        }

        var ownerIds = ownerSessions.Select(x => x.OwnerId).Distinct().ToList();

        var deviceDict = await GetDevicesAsync(ownerIds);

        // 全局：connectionId -> ownerId 列表
        var connOwnersMap = deviceDict
            .SelectMany(x => x.Value.Select(d => new { d.ConnectionId, OwnerId = x.Key }))
            .GroupBy(x => x.ConnectionId, x => x.OwnerId)
            .ToDictionary(x => x.Key, x => x.Distinct().ToList());

        // sessionId -> [{OwnerId}]
        var sessionDict = ownerSessions
            .GroupBy(x => x.SessionId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(u => new { u.OwnerId, }).ToList()
            );

        var batch = Database.CreateBatch();
        var writes = new List<Task>();

        foreach (var (sessionId, units) in sessionDict)
        {
            var sessionConnKey = SessionConnHashKey(sessionId);

            // 1. 当前 session 关联的 ownerIds
            var sessionOwnerIds = units.Select(x => x.OwnerId).Distinct().ToHashSet();

            // 2. 找到这些 ownerIds 所对应的 connectionId 列表
            foreach (var (connectionId, ownerIdList) in connOwnersMap)
            {
                // 得到当前 connectionId 中，属于本 session 的 ownerId 列表
                var relatedOwnerIds = ownerIdList
                    .Where(oid => sessionOwnerIds.Contains(oid))
                    .ToList();

                if (relatedOwnerIds.Count == 0)
                    continue;

                // 3. 写入到 Redis
                var ownerIdStr = ToJson(relatedOwnerIds);
                writes.Add(batch.HashSetAsync(sessionConnKey, connectionId, ownerIdStr));

                Logger.LogInformation($"HashSetAsync: sessionConnKey={sessionConnKey}, connectionId={connectionId}, ownerIdStr={ownerIdStr}");
            }
            if (CacheExpire.HasValue)
                writes.Add(batch.KeyExpireAsync(sessionConnKey, CacheExpire));
        }
        batch.Execute();
        await Task.WhenAll(writes);
    }

    public async Task<Dictionary<string, DateTime?>> GetAllHostsAsync()
    {
        var allHost = await Database.SortedSetRangeByRankWithScoresAsync(AllHostZsetKey(), order: Order.Ascending);
        return allHost.ToDictionary(x => x.Element.ToString(), x => x.Score.ToUtcDateTime());
    }

    public async Task<long> GetTotalCountAsync()
    {
        return (await GetCountByHostsAsync()).Sum(x => x.Value);
    }

    public async Task<Dictionary<string, long>> GetCountByHostsAsync(IEnumerable<string> hosts = null)
    {
        var hostList = hosts?.Distinct() ?? (await GetAllHostsAsync()).Select(x => x.Key);

        var batch = Database.CreateBatch();

        var tasks = hostList.ToDictionary(x => x, x => batch.SortedSetLengthAsync(HostConnZsetKey(x)));

        batch.Execute();

        await Task.WhenAll(tasks.Values);

        var result = tasks.ToDictionary(x => x.Key, x => x.Value.Result);

        return result;
    }

    public async Task<long> GetCountByHostAsync(string host, CancellationToken token = default)
    {
        return (await GetCountByHostsAsync([host])).Values.FirstOrDefault();
    }

    public async Task<IEnumerable<string>> GetConnectionIdsByHostAsync(string host, CancellationToken token = default)
    {
        var members = await Database.SortedSetRangeByRankAsync(HostConnZsetKey(host));
        return members.Select(x => x.ToString());
    }

    public async Task<long> GetOnlineFriendsCountAsync(long ownerId)
    {
        if (Config.IsEnableExclusiveStatFriends)
        {
            return await Database.HashLengthAsync(FriendsConnsHashKey(ownerId));
        }
        // 通过 ownerId 获取好友列表，检查每个好友的在线状态
        var friendsMap = await LoadFriendsMapAsync([ownerId]);
        var firendIds = friendsMap[ownerId].Select(x => x.DestinationId).ToHashSet();
        var keys = firendIds.Select(DeviceHashKey);
        var result = await BatchKeyExistsAsync(keys);
        return result.Where(x => x.Value).Count();
    }

    public async Task<IEnumerable<OnlineFriendInfo>> GetOnlineFriendsAsync(long ownerId)
    {
        if (Config.IsEnableExclusiveStatFriends)
        {
            var entries = await Database.HashGetAllAsync(FriendsConnsHashKey(ownerId));
            return entries.GroupBy(x => x.Value).Select(x =>
            {
                var element = SessionUnitElement.Parse(x.Key);
                return new OnlineFriendInfo()
                {
                    ConnectionId = [.. x.Select(re => re.Name.ToString())],
                    DeviceTypes = [.. x.Select(re => DeviceElement.Parse(re.Value)).Select(x => x.DeviceType)],
                    OwnerId = element.OwnerId,
                    DestinationId = element.DestinationId,
                    SessionId = element.SessionId,
                    SessionUnitId = element.SessionUnitId,
                };
            });
        }

        //通过 ownerId 获取好友列表，检查每个好友的在线状态
        var friendsMap = await LoadFriendsMapAsync([ownerId]);
        var friends = friendsMap[ownerId];
        var friendIds = friends.Select(x => x.DestinationId).ToList();
        var devicesMap = await GetDevicesAsync(friendIds);

        return devicesMap.Select(x =>
        {
            var element = friends.FirstOrDefault(f => f.DestinationId == x.Key);
            var devices = devicesMap.GetValueOrDefault(x.Key) ?? [];

            return new OnlineFriendInfo()
            {
                ConnectionId = [.. devices.Select(v => v.ConnectionId)],
                DeviceTypes = [.. devices.Select(v => v.DeviceType)],
                OwnerId = element.OwnerId,
                DestinationId = element.DestinationId,
                SessionId = element.SessionId,
                SessionUnitId = element.SessionUnitId,
            };
        });
    }

    public async Task<Dictionary<long, IEnumerable<string>>> GetOnlineFriendsConnectionIdsAsync(List<long> ownerIds)
    {
        if (RedisOverloadGuard.IsSheddingActive)
        {
            return [];
        }

        // ownerId -> friends (上线/下线瞬态广播默认只读已预热的好友缓存，避免冷启动并发上线触发回源写缓存风暴)
        var friendsMap = Config.PreloadFriendsOnPresence
            ? await LoadFriendsMapAsync(ownerIds)
            : await SessionUnitCacheManager.GetFriendsElementAsync(ownerIds);

        // 所有朋友 这里应该 DestinationId 而不是 OwnerId
        var friendIds = friendsMap
            .SelectMany(x => x.Value.Select(d => d.DestinationId))
            .Distinct()
            .ToList();

        if (friendIds.Count == 0)
        {
            return [];
        }

        return await GetConnectionIdsByOwnersAsync(friendIds);
    }

    public virtual async Task<OnlineSlotAdmissionResult> TryAcquireOnlineSlotAsync(
        Guid userId,
        string connectionId,
        int maxOnlineUsers,
        int maxDevicesPerUser,
        int maxOnlineConnections,
        int leaseSeconds,
        bool isAdmin,
        CancellationToken token = default)
    {
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var effectiveLease = Math.Max(15, leaseSeconds);
        var expireMs = nowMs + effectiveLease * 1000L;
        var userStr = userId.ToString("N");

        var res = (RedisResult[])await Database.ScriptEvaluateAsync(
            OnlineAdmissionLuaScript,
            [ActiveUsersZsetKey(), UserActiveDevicesZsetKey(userStr), ActiveConnsZsetKey()],
            [
                userStr,
                connectionId,
                nowMs,
                expireMs,
                maxOnlineUsers,
                maxDevicesPerUser,
                maxOnlineConnections,
                isAdmin ? "1" : "0"
            ]);

        return new OnlineSlotAdmissionResult
        {
            Allowed = (int)res[0] == 1,
            CurrentOnlineUsers = (long)res[1],
            CodeTag = (string)res[2]
        };
    }

    public virtual Task RenewOnlineSlotAsync(Guid userId, string connectionId, int leaseSeconds, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.CompletedTask;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var effectiveLease = Math.Max(15, leaseSeconds);
        var expireMs = nowMs + effectiveLease * 1000L;
        var userStr = userId.ToString("N");

        var batch = Database.CreateBatch();
        _ = batch.SortedSetAddAsync(ActiveUsersZsetKey(), userStr, expireMs);
        _ = batch.SortedSetAddAsync(UserActiveDevicesZsetKey(userStr), connectionId, expireMs);
        _ = batch.SortedSetAddAsync(ActiveConnsZsetKey(), connectionId, expireMs);
        _ = batch.KeyExpireAsync(UserActiveDevicesZsetKey(userStr), TimeSpan.FromSeconds(effectiveLease + 10));
        batch.Execute();
        return Task.CompletedTask;
    }

    public virtual async Task ReleaseOnlineSlotAsync(Guid userId, string connectionId, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var userStr = userId.ToString("N");

        await Database.ScriptEvaluateAsync(
            OnlineReleaseLuaScript,
            [ActiveUsersZsetKey(), UserActiveDevicesZsetKey(userStr), ActiveConnsZsetKey()],
            [userStr, connectionId, nowMs]);
    }

    public virtual async Task<(long OnlineUsers, long OnlineConnections)> GetOnlineCountsAsync(CancellationToken token = default)
    {
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        await Database.SortedSetRemoveRangeByScoreAsync(ActiveUsersZsetKey(), double.NegativeInfinity, nowMs);
        await Database.SortedSetRemoveRangeByScoreAsync(ActiveConnsZsetKey(), double.NegativeInfinity, nowMs);

        var onlineUsers = await Database.SortedSetLengthAsync(ActiveUsersZsetKey());
        var onlineConns = await Database.SortedSetLengthAsync(ActiveConnsZsetKey());
        return (onlineUsers, onlineConns);
    }

    public virtual async Task<long> CleanupExpiredOnlineSlotsAsync(CancellationToken token = default)
    {
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var usersKey = ActiveUsersZsetKey();
        var connsKey = ActiveConnsZsetKey();

        // 1. 找出已过期的用户，先清理各自设备集合再从 ActiveUsers 剔除
        var expiredUsers = await Database.SortedSetRangeByScoreAsync(usersKey, double.NegativeInfinity, nowMs);
        if (expiredUsers.Length > 0)
        {
            var batch = Database.CreateBatch();
            foreach (var userVal in expiredUsers)
            {
                if (!userVal.IsNullOrEmpty)
                {
                    var devKey = UserActiveDevicesZsetKey(userVal.ToString());
                    _ = batch.SortedSetRemoveRangeByScoreAsync(devKey, double.NegativeInfinity, nowMs);
                }
            }
            batch.Execute();
        }

        var removedUsers = await Database.SortedSetRemoveRangeByScoreAsync(usersKey, double.NegativeInfinity, nowMs);
        var removedConns = await Database.SortedSetRemoveRangeByScoreAsync(connsKey, double.NegativeInfinity, nowMs);

        return removedUsers + removedConns;
    }
}
