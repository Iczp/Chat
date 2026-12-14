using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Options;
using IczpNet.Chat.SessionUnits;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;

namespace IczpNet.Chat.Licenses;

public interface ILicenseQuotaManager
{
    bool IsAdminBypass(ICurrentUser currentUser);

    bool IsAdminBypass(ClaimsPrincipal principal);

    bool IsFeatureAllowed(string featureName);

    Task EnsureOperationalAsync(bool allowAdminEscape = false);

    Task EnsureWritableAsync(string requiredFeature = null);

    Task EnsureMessageSendAllowedAsync(SessionUnitCacheItem senderSessionUnit, string requiredFeature = null);

    Task EnsureChatObjectQuotaAsync(
        ChatObjectTypeEnums? objectType,
        Guid? appUserId,
        bool isStatic,
        long? updatingEntityId = null);

    Task RecordSeatDisabledAsync(long chatObjectId, ChatObjectTypeEnums? objectType, bool isStatic);

    Task<OnlineAdmissionResult> TryAcquireOnlineSlotAsync(
        Guid userId,
        string connectionId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task RenewOnlineSlotAsync(Guid userId, string connectionId, CancellationToken cancellationToken = default);

    Task ReleaseOnlineSlotAsync(Guid userId, string connectionId, CancellationToken cancellationToken = default);

    Task<LicenseQuotaUsageSnapshot> GetUsageSnapshotAsync(CancellationToken cancellationToken = default);

    void InvalidateSeatCache();
}

public class LicenseQuotaManager : DomainService, ILicenseQuotaManager
{
    /// <summary>
    /// 100% compatible with Redis 3.2+ (uses ZREMRANGEBYSCORE, ZSCORE, ZCARD, ZADD, PEXPIRE).
    /// Atomically purges timed-out zombie connections, enforces MaxOnlineUsers (deduplicated by UserId),
    /// MaxDevicesPerUser (anti account-sharing), MaxOnlineConnections, and Admin escape bypass.
    /// </summary>
    public const string OnlineAdmissionLuaScript = @"
-- KEYS[1] = OnlineUsers ZSet (member: userId, score: expireAtMs)
-- KEYS[2] = UserDevices:{userId} ZSet (member: connectionId, score: expireAtMs)
-- KEYS[3] = OnlineConnections ZSet (member: connectionId, score: expireAtMs)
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
-- KEYS[1] = OnlineUsers ZSet
-- KEYS[2] = UserDevices:{userId} ZSet
-- KEYS[3] = OnlineConnections ZSet
-- ARGV[1] = userId
-- ARGV[2] = connectionId
-- ARGV[3] = nowMs

redis.call('ZREM', KEYS[2], ARGV[2])
redis.call('ZREM', KEYS[3], ARGV[2])
redis.call('ZREMRANGEBYSCORE', KEYS[2], '-inf', tonumber(ARGV[3]))
if redis.call('ZCARD', KEYS[2]) == 0 then
    redis.call('ZREM', KEYS[1], ARGV[1])
    redis.call('UNLINK', KEYS[2])
end
return 1
";

    private static readonly SemaphoreSlim LocalQuotaLock = new(1, 1);

    // In-memory fallback state when Redis IConnectionMultiplexer is not registered (e.g. SQLite unit tests)
    private static readonly object InMemoryOnlineSync = new();
    private static readonly Dictionary<string, long> InMemoryOnlineUsers = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Dictionary<string, long>> InMemoryUserDevices = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, long> InMemoryConnections = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> InMemoryCooldownPersonal = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> InMemoryCooldownShop = new(StringComparer.Ordinal);
    private static long _inMemoryRejectedToday;

    // 30-second cached anti-SQL-insert seat snapshot
    private static volatile CachedSeatAllowlist _cachedSeatAllowlist;

    private readonly ILicenseStateProvider _stateProvider;
    private readonly IChatObjectRepository _chatObjectRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOptions<LicenseOptions> _licenseOptions;
    private readonly IOptions<AbpDistributedCacheOptions> _cacheOptions;

    public LicenseQuotaManager(
        ILicenseStateProvider stateProvider,
        IChatObjectRepository chatObjectRepository,
        ICurrentUser currentUser,
        IOptions<LicenseOptions> licenseOptions,
        IOptions<AbpDistributedCacheOptions> cacheOptions)
    {
        _stateProvider = stateProvider;
        _chatObjectRepository = chatObjectRepository;
        _currentUser = currentUser;
        _licenseOptions = licenseOptions;
        _cacheOptions = cacheOptions;
    }

    private string KeyPrefix => $"{_cacheOptions.Value.KeyPrefix}License:";
    private IConnectionMultiplexer GetConnectedRedis()
    {
        var mux = LazyServiceProvider?.LazyGetService<IConnectionMultiplexer>();
        return mux is { IsConnected: true } ? mux : null;
    }
    private RedisKey OnlineUsersKey => $"{KeyPrefix}OnlineUsers";
    private RedisKey OnlineConnsKey => $"{KeyPrefix}OnlineConns";
    private RedisKey UserDevicesKey(Guid userId) => $"{KeyPrefix}UserDevices:{userId:N}";
    private RedisKey CooldownPersonalKey => $"{KeyPrefix}Cooldown:Personal";
    private RedisKey CooldownShopKey => $"{KeyPrefix}Cooldown:Shop";
    private RedisKey RejectedCounterKey(DateTimeOffset now) => $"{KeyPrefix}Rejected:{now:yyyyMMdd}";

    public void InvalidateSeatCache()
    {
        _cachedSeatAllowlist = null;
    }

    public bool IsAdminBypass(ICurrentUser currentUser)
    {
        if (currentUser == null || !currentUser.IsAuthenticated)
        {
            return false;
        }

        var opts = _licenseOptions.Value;
        if (opts.AdminUserNames != null &&
            !string.IsNullOrWhiteSpace(currentUser.UserName) &&
            opts.AdminUserNames.Any(u => string.Equals(u, currentUser.UserName, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (opts.AdminRoles != null && currentUser.Roles != null)
        {
            foreach (var role in currentUser.Roles)
            {
                if (opts.AdminRoles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool IsAdminBypass(ClaimsPrincipal principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var opts = _licenseOptions.Value;
        var userName = principal.FindFirst(AbpClaimTypes.UserName)?.Value
                       ?? principal.FindFirst(ClaimTypes.Name)?.Value
                       ?? principal.Identity.Name;

        if (opts.AdminUserNames != null &&
            !string.IsNullOrWhiteSpace(userName) &&
            opts.AdminUserNames.Any(u => string.Equals(u, userName, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (opts.AdminRoles != null)
        {
            foreach (var adminRole in opts.AdminRoles)
            {
                if (principal.IsInRole(adminRole) ||
                    principal.Claims.Any(c =>
                        (c.Type == AbpClaimTypes.Role || c.Type == ClaimTypes.Role || c.Type == "role") &&
                        string.Equals(c.Value, adminRole, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool IsFeatureAllowed(string featureName)
    {
        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled)
        {
            return true;
        }

        if (!snap.IsWritable)
        {
            return false;
        }

        return snap.Payload?.HasFeature(featureName) ?? false;
    }

    public Task EnsureOperationalAsync(bool allowAdminEscape = false)
    {
        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled)
        {
            return Task.CompletedTask;
        }

        if (allowAdminEscape && IsAdminBypass(_currentUser))
        {
            return Task.CompletedTask;
        }

        if (!snap.IsOperational)
        {
            throw new BusinessException(snap.ErrorCode ?? ChatErrorCodes.Licenses.Expired);
        }

        return Task.CompletedTask;
    }

    public Task EnsureWritableAsync(string requiredFeature = null)
    {
        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled)
        {
            return Task.CompletedTask;
        }

        if (snap.Status == LicenseStatus.GraceReadOnly)
        {
            throw new BusinessException(ChatErrorCodes.Licenses.GraceReadOnly);
        }

        if (!snap.IsWritable)
        {
            throw new BusinessException(snap.ErrorCode ?? ChatErrorCodes.Licenses.Expired);
        }

        if (!string.IsNullOrWhiteSpace(requiredFeature) && !(snap.Payload?.HasFeature(requiredFeature) ?? false))
        {
            throw new BusinessException(ChatErrorCodes.Licenses.FeatureDisabled)
                .WithData("Feature", requiredFeature);
        }

        return Task.CompletedTask;
    }

    public async Task EnsureMessageSendAllowedAsync(SessionUnitCacheItem senderSessionUnit, string requiredFeature = null)
    {
        await EnsureWritableAsync(requiredFeature);

        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled || senderSessionUnit == null || snap.Payload?.Quotas == null)
        {
            return;
        }

        var maxUsers = snap.Payload.Quotas.MaxUsers;
        if (maxUsers < 0)
        {
            return;
        }

        // Only verify against anti-SQL-insert seat allowlist for Personal human seats
        if (senderSessionUnit.OwnerObjectType == ChatObjectTypeEnums.Personal)
        {
            if (IsAdminBypass(_currentUser))
            {
                return;
            }

            var allowlist = await GetOrBuildSeatAllowlistAsync(maxUsers);
            if (allowlist.IsOverLimit && !allowlist.AllowedPersonalChatObjectIds.Contains(senderSessionUnit.OwnerId))
            {
                throw new BusinessException(ChatErrorCodes.Licenses.MaxUsersExceeded);
            }
        }
        else if (senderSessionUnit.OwnerObjectType is ChatObjectTypeEnums.Anonymous or ChatObjectTypeEnums.Customer)
        {
            if (!snap.Payload.Quotas.AllowAnonymousCustomer)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.AnonymousNotAllowed);
            }
        }
    }

    public async Task EnsureChatObjectQuotaAsync(
        ChatObjectTypeEnums? objectType,
        Guid? appUserId,
        bool isStatic,
        long? updatingEntityId = null)
    {
        await EnsureWritableAsync();

        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled || isStatic || snap.Payload?.Quotas == null || !objectType.HasValue)
        {
            return;
        }

        var quotas = snap.Payload.Quotas;

        if (objectType.Value is ChatObjectTypeEnums.Anonymous or ChatObjectTypeEnums.Customer)
        {
            if (!quotas.AllowAnonymousCustomer)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.AnonymousNotAllowed);
            }
            return;
        }

        if (objectType.Value is not (ChatObjectTypeEnums.Personal
            or ChatObjectTypeEnums.ShopKeeper
            or ChatObjectTypeEnums.ShopWaiter
            or ChatObjectTypeEnums.Robot))
        {
            // Room, Official, Subscription, Square do not consume user/seat quotas
            return;
        }

        if (objectType.Value is ChatObjectTypeEnums.ShopKeeper or ChatObjectTypeEnums.ShopWaiter)
        {
            if (!snap.Payload.HasFeature(LicenseConsts.Features.Shop))
            {
                throw new BusinessException(ChatErrorCodes.Licenses.FeatureDisabled)
                    .WithData("Feature", LicenseConsts.Features.Shop);
            }
        }

        var distLock = LazyServiceProvider.LazyGetService<IAbpDistributedLock>();
        IAsyncDisposable distHandle = null;
        var localLocked = false;

        if (distLock != null && distLock is not NullAbpDistributedLock)
        {
            distHandle = await distLock.TryAcquireAsync("Chat:License:SeatQuotaLock", TimeSpan.FromSeconds(10));
            if (distHandle == null)
            {
                throw new UserFriendlyException("系统正在核算授权席位，请稍后重试。");
            }
        }
        else
        {
            await LocalQuotaLock.WaitAsync();
            localLocked = true;
        }

        try
        {
            var query = (await _chatObjectRepository.GetQueryableAsync()).AsNoTracking()
                .Where(x => x.IsEnabled && !x.IsStatic);

            if (updatingEntityId.HasValue)
            {
                query = query.Where(x => x.Id != updatingEntityId.Value);
            }

            switch (objectType.Value)
            {
                case ChatObjectTypeEnums.Personal:
                {
                    if (quotas.MaxUsers < 0)
                    {
                        break;
                    }

                    var personalCount = await query.CountAsync(x => x.ObjectType == ChatObjectTypeEnums.Personal);
                    var distinctUsers = await query
                        .Where(x => x.AppUserId != null)
                        .Select(x => x.AppUserId.Value)
                        .Distinct()
                        .CountAsync();

                    var isExistingUser = appUserId.HasValue && await query.AnyAsync(x => x.AppUserId == appUserId.Value);
                    var projectedUsers = isExistingUser ? distinctUsers : (appUserId.HasValue ? distinctUsers + 1 : distinctUsers);

                    // Subtract self from cooldown if re-enabling the exact same ChatObject
                    var cooldownSeats = await GetActiveCooldownCountAsync(isShopSeat: false, excludeChatObjectId: updatingEntityId);
                    var effectiveUsed = Math.Max(personalCount + 1, projectedUsers) + cooldownSeats;

                    if (effectiveUsed > quotas.MaxUsers)
                    {
                        throw new BusinessException(ChatErrorCodes.Licenses.MaxUsersExceeded);
                    }
                    break;
                }

                case ChatObjectTypeEnums.ShopKeeper:
                case ChatObjectTypeEnums.ShopWaiter:
                {
                    if (quotas.MaxShopWaiters < 0)
                    {
                        break;
                    }

                    var shopCount = await query.CountAsync(x =>
                        x.ObjectType == ChatObjectTypeEnums.ShopKeeper ||
                        x.ObjectType == ChatObjectTypeEnums.ShopWaiter);

                    var cooldownSeats = await GetActiveCooldownCountAsync(isShopSeat: true, excludeChatObjectId: updatingEntityId);
                    if (shopCount + 1 + cooldownSeats > quotas.MaxShopWaiters)
                    {
                        throw new BusinessException(ChatErrorCodes.Licenses.MaxShopWaitersExceeded);
                    }
                    break;
                }

                case ChatObjectTypeEnums.Robot:
                {
                    if (quotas.MaxRobots < 0)
                    {
                        break;
                    }

                    var robotCount = await query.CountAsync(x => x.ObjectType == ChatObjectTypeEnums.Robot);
                    if (robotCount + 1 > quotas.MaxRobots)
                    {
                        throw new BusinessException(ChatErrorCodes.Licenses.MaxRobotsExceeded);
                    }
                    break;
                }
            }

            InvalidateSeatCache();
        }
        finally
        {
            if (distHandle != null)
            {
                await distHandle.DisposeAsync();
            }
            if (localLocked)
            {
                LocalQuotaLock.Release();
            }
        }
    }

    public async Task RecordSeatDisabledAsync(long chatObjectId, ChatObjectTypeEnums? objectType, bool isStatic)
    {
        InvalidateSeatCache();

        if (isStatic || !objectType.HasValue)
        {
            return;
        }

        var cooldownHours = _licenseOptions.Value.SeatCooldownHours;
        if (cooldownHours <= 0)
        {
            return;
        }

        var isPersonal = objectType.Value == ChatObjectTypeEnums.Personal;
        var isShop = objectType.Value is ChatObjectTypeEnums.ShopKeeper or ChatObjectTypeEnums.ShopWaiter;
        if (!isPersonal && !isShop)
        {
            return;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var expireMs = nowMs + (long)TimeSpan.FromHours(cooldownHours).TotalMilliseconds;
        var member = chatObjectId.ToString();

        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            var key = isShop ? CooldownShopKey : CooldownPersonalKey;
            await db.SortedSetRemoveRangeByScoreAsync(key, double.NegativeInfinity, nowMs);
            await db.SortedSetAddAsync(key, member, expireMs);
            await db.KeyExpireAsync(key, TimeSpan.FromHours(cooldownHours + 1));
        }
        else
        {
            lock (InMemoryOnlineSync)
            {
                var dict = isShop ? InMemoryCooldownShop : InMemoryCooldownPersonal;
                PurgeExpiredLocked(dict, nowMs);
                dict[member] = expireMs;
            }
        }
    }

    public async Task<OnlineAdmissionResult> TryAcquireOnlineSlotAsync(
        Guid userId,
        string connectionId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var snap = _stateProvider.GetSnapshot();
        if (!snap.EnforcementEnabled)
        {
            return new OnlineAdmissionResult { Allowed = true, Reason = LicenseRejectReason.None };
        }

        if (!snap.IsOperational)
        {
            if (isAdmin)
            {
                return new OnlineAdmissionResult
                {
                    Allowed = true,
                    Reason = LicenseRejectReason.None,
                    Message = "Admin emergency escape channel."
                };
            }

            await IncrementRejectedCounterAsync();
            return new OnlineAdmissionResult
            {
                Allowed = false,
                Reason = LicenseRejectReason.Expired,
                ErrorCode = snap.ErrorCode ?? ChatErrorCodes.Licenses.Expired,
                Message = "系统授权已过期或无效，当前仅允许管理员登录激活新授权。"
            };
        }

        var quotas = snap.Payload?.Quotas ?? new LicenseQuotas();

        // Anti-direct-SQL-insert seat cap check before admitting to SignalR
        if (!isAdmin && quotas.MaxUsers >= 0)
        {
            var allowlist = await GetOrBuildSeatAllowlistAsync(quotas.MaxUsers);
            if (allowlist.IsOverLimit && !allowlist.AllowedUserIds.Contains(userId))
            {
                await IncrementRejectedCounterAsync();
                return new OnlineAdmissionResult
                {
                    Allowed = false,
                    Reason = LicenseRejectReason.MaxUsersExceeded,
                    ErrorCode = ChatErrorCodes.Licenses.MaxUsersExceeded,
                    Message = "系统总用户数已超出授权席位上限，当前账号未分配有效席位。"
                };
            }
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var leaseSeconds = Math.Max(15, _licenseOptions.Value.OnlineLeaseSeconds);
        var expireMs = nowMs + leaseSeconds * 1000L;
        var userStr = userId.ToString("N");

        bool allowed;
        long currentOnline;
        string codeTag;

        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            var res = (RedisResult[])await db.ScriptEvaluateAsync(
                OnlineAdmissionLuaScript,
                [OnlineUsersKey, UserDevicesKey(userId), OnlineConnsKey],
                [
                    userStr,
                    connectionId,
                    nowMs,
                    expireMs,
                    quotas.MaxOnlineUsers,
                    quotas.MaxDevicesPerUser,
                    quotas.MaxOnlineConnections,
                    isAdmin ? "1" : "0"
                ]);

            allowed = (int)res[0] == 1;
            currentOnline = (long)res[1];
            codeTag = (string)res[2];
        }
        else
        {
            (allowed, currentOnline, codeTag) = TryAcquireInMemory(
                userStr,
                connectionId,
                nowMs,
                expireMs,
                quotas.MaxOnlineUsers,
                quotas.MaxDevicesPerUser,
                quotas.MaxOnlineConnections,
                isAdmin);
        }

        if (allowed)
        {
            var statMgr = LazyServiceProvider.LazyGetService<IConnectionStatManager>();
            if (statMgr != null && mux != null)
            {
                _ = statMgr.RecordOnlinePeakAsync(currentOnline, "LicenseOnlineAdmission");
            }

            return new OnlineAdmissionResult
            {
                Allowed = true,
                Reason = LicenseRejectReason.None,
                CurrentOnlineUsers = currentOnline,
                MaxOnlineUsers = quotas.MaxOnlineUsers,
                MaxDevicesPerUser = quotas.MaxDevicesPerUser
            };
        }

        await IncrementRejectedCounterAsync();

        return codeTag switch
        {
            "MAX_DEVICES" => new OnlineAdmissionResult
            {
                Allowed = false,
                Reason = LicenseRejectReason.MaxDevicesPerUserExceeded,
                ErrorCode = ChatErrorCodes.Licenses.MaxDevicesPerUserExceeded,
                Message = $"当前账号同时在线设备数已达上限（最多 {quotas.MaxDevicesPerUser} 台），请先退出其他设备。",
                CurrentOnlineUsers = currentOnline,
                MaxOnlineUsers = quotas.MaxOnlineUsers,
                MaxDevicesPerUser = quotas.MaxDevicesPerUser
            },
            "MAX_CONNECTIONS" => new OnlineAdmissionResult
            {
                Allowed = false,
                Reason = LicenseRejectReason.MaxOnlineConnectionsExceeded,
                ErrorCode = ChatErrorCodes.Licenses.MaxOnlineConnectionsExceeded,
                Message = "当前系统总并发连接数已达授权上限，请稍后再试。",
                CurrentOnlineUsers = currentOnline,
                MaxOnlineUsers = quotas.MaxOnlineUsers,
                MaxDevicesPerUser = quotas.MaxDevicesPerUser
            },
            _ => new OnlineAdmissionResult
            {
                Allowed = false,
                Reason = LicenseRejectReason.MaxOnlineUsersExceeded,
                ErrorCode = ChatErrorCodes.Licenses.MaxOnlineUsersExceeded,
                Message = $"当前同时在线人数已达授权上限（{quotas.MaxOnlineUsers} 人），请稍后再试或联系管理员扩容。",
                CurrentOnlineUsers = currentOnline,
                MaxOnlineUsers = quotas.MaxOnlineUsers,
                MaxDevicesPerUser = quotas.MaxDevicesPerUser
            }
        };
    }

    public async Task RenewOnlineSlotAsync(Guid userId, string connectionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var leaseSeconds = Math.Max(15, _licenseOptions.Value.OnlineLeaseSeconds);
        var expireMs = nowMs + leaseSeconds * 1000L;
        var userStr = userId.ToString("N");

        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            var batch = db.CreateBatch();
            _ = batch.SortedSetAddAsync(OnlineUsersKey, userStr, expireMs);
            _ = batch.SortedSetAddAsync(UserDevicesKey(userId), connectionId, expireMs);
            _ = batch.SortedSetAddAsync(OnlineConnsKey, connectionId, expireMs);
            _ = batch.KeyExpireAsync(UserDevicesKey(userId), TimeSpan.FromSeconds(leaseSeconds + 10));
            batch.Execute();
            await Task.CompletedTask;
        }
        else
        {
            lock (InMemoryOnlineSync)
            {
                if (InMemoryOnlineUsers.ContainsKey(userStr))
                {
                    InMemoryOnlineUsers[userStr] = expireMs;
                }
                if (InMemoryUserDevices.TryGetValue(userStr, out var devs) && devs.ContainsKey(connectionId))
                {
                    devs[connectionId] = expireMs;
                }
                if (InMemoryConnections.ContainsKey(connectionId))
                {
                    InMemoryConnections[connectionId] = expireMs;
                }
            }
        }
    }

    public async Task ReleaseOnlineSlotAsync(Guid userId, string connectionId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var userStr = userId.ToString("N");

        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            await db.ScriptEvaluateAsync(
                OnlineReleaseLuaScript,
                [OnlineUsersKey, UserDevicesKey(userId), OnlineConnsKey],
                [userStr, connectionId, nowMs]);
        }
        else
        {
            lock (InMemoryOnlineSync)
            {
                InMemoryConnections.Remove(connectionId);
                if (InMemoryUserDevices.TryGetValue(userStr, out var devs))
                {
                    devs.Remove(connectionId);
                    PurgeExpiredLocked(devs, nowMs);
                    if (devs.Count == 0)
                    {
                        InMemoryUserDevices.Remove(userStr);
                        InMemoryOnlineUsers.Remove(userStr);
                    }
                }
            }
        }
    }

    public async Task<LicenseQuotaUsageSnapshot> GetUsageSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var query = (await _chatObjectRepository.GetQueryableAsync()).AsNoTracking()
            .Where(x => x.IsEnabled && !x.IsStatic);

        var activeUsers = await query
            .Where(x => x.AppUserId != null)
            .Select(x => x.AppUserId.Value)
            .Distinct()
            .CountAsync(cancellationToken);

        var activePersonal = await query.CountAsync(x => x.ObjectType == ChatObjectTypeEnums.Personal, cancellationToken);
        var activeShop = await query.CountAsync(
            x => x.ObjectType == ChatObjectTypeEnums.ShopKeeper || x.ObjectType == ChatObjectTypeEnums.ShopWaiter,
            cancellationToken);
        var activeRobots = await query.CountAsync(x => x.ObjectType == ChatObjectTypeEnums.Robot, cancellationToken);

        var cooldownPersonal = await GetActiveCooldownCountAsync(isShopSeat: false, excludeChatObjectId: null);

        long onlineUsers;
        long onlineConns;
        long rejectedToday;
        var now = DateTimeOffset.UtcNow;
        var nowMs = now.ToUnixTimeMilliseconds();

        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            await db.SortedSetRemoveRangeByScoreAsync(OnlineUsersKey, double.NegativeInfinity, nowMs);
            await db.SortedSetRemoveRangeByScoreAsync(OnlineConnsKey, double.NegativeInfinity, nowMs);
            onlineUsers = await db.SortedSetLengthAsync(OnlineUsersKey);
            onlineConns = await db.SortedSetLengthAsync(OnlineConnsKey);
            var rejVal = await db.StringGetAsync(RejectedCounterKey(now));
            rejectedToday = rejVal.HasValue && long.TryParse(rejVal.ToString(), out var parsed) ? parsed : 0;
        }
        else
        {
            lock (InMemoryOnlineSync)
            {
                PurgeExpiredLocked(InMemoryOnlineUsers, nowMs);
                PurgeExpiredLocked(InMemoryConnections, nowMs);
                onlineUsers = InMemoryOnlineUsers.Count;
                onlineConns = InMemoryConnections.Count;
                rejectedToday = Interlocked.Read(ref _inMemoryRejectedToday);
            }
        }

        return new LicenseQuotaUsageSnapshot
        {
            ActiveUsers = activeUsers,
            ActivePersonalChatObjects = activePersonal,
            ActiveShopWaiters = activeShop,
            ActiveRobots = activeRobots,
            SeatCooldownOccupiedToday = cooldownPersonal,
            CurrentOnlineUsers = onlineUsers,
            CurrentOnlineConnections = onlineConns,
            TodayRejectedConnections = rejectedToday
        };
    }

    private async Task<int> GetActiveCooldownCountAsync(bool isShopSeat, long? excludeChatObjectId)
    {
        if (_licenseOptions.Value.SeatCooldownHours <= 0)
        {
            return 0;
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            var key = isShopSeat ? CooldownShopKey : CooldownPersonalKey;
            await db.SortedSetRemoveRangeByScoreAsync(key, double.NegativeInfinity, nowMs);
            if (excludeChatObjectId.HasValue)
            {
                await db.SortedSetRemoveAsync(key, excludeChatObjectId.Value.ToString());
            }
            return (int)await db.SortedSetLengthAsync(key);
        }

        lock (InMemoryOnlineSync)
        {
            var dict = isShopSeat ? InMemoryCooldownShop : InMemoryCooldownPersonal;
            PurgeExpiredLocked(dict, nowMs);
            if (excludeChatObjectId.HasValue)
            {
                dict.Remove(excludeChatObjectId.Value.ToString());
            }
            return dict.Count;
        }
    }

    private async Task IncrementRejectedCounterAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var mux = GetConnectedRedis();
        if (mux != null)
        {
            var db = mux.GetDatabase();
            var key = RejectedCounterKey(now);
            await db.StringIncrementAsync(key);
            await db.KeyExpireAsync(key, TimeSpan.FromDays(7));
        }
        else
        {
            Interlocked.Increment(ref _inMemoryRejectedToday);
        }
    }

    private async Task<CachedSeatAllowlist> GetOrBuildSeatAllowlistAsync(int maxUsers)
    {
        var nowTicks = DateTimeOffset.UtcNow.UtcTicks;
        var current = _cachedSeatAllowlist;
        if (current != null && current.MaxUsers == maxUsers && nowTicks < current.ExpiresAtTicks)
        {
            return current;
        }

        var query = (await _chatObjectRepository.GetQueryableAsync()).AsNoTracking()
            .Where(x => x.IsEnabled && !x.IsStatic && x.ObjectType == ChatObjectTypeEnums.Personal);

        var totalPersonal = await query.CountAsync();
        var distinctUsers = await query
            .Where(x => x.AppUserId != null)
            .Select(x => x.AppUserId.Value)
            .Distinct()
            .CountAsync();

        if (totalPersonal <= maxUsers && distinctUsers <= maxUsers)
        {
            var fastSnap = new CachedSeatAllowlist
            {
                MaxUsers = maxUsers,
                IsOverLimit = false,
                ExpiresAtTicks = nowTicks + TimeSpan.FromSeconds(30).Ticks
            };
            _cachedSeatAllowlist = fastSnap;
            return fastSnap;
        }

        // Direct SQL INSERT detected (total > maxUsers): allow only earliest `maxUsers` seats ordered by CreationTime, Id
        var allowedRows = await query
            .OrderBy(x => x.CreationTime)
            .ThenBy(x => x.Id)
            .Take(maxUsers)
            .Select(x => new { x.Id, x.AppUserId })
            .ToListAsync();

        var overLimitSnap = new CachedSeatAllowlist
        {
            MaxUsers = maxUsers,
            IsOverLimit = true,
            AllowedPersonalChatObjectIds = allowedRows.Select(x => x.Id).ToHashSet(),
            AllowedUserIds = allowedRows.Where(x => x.AppUserId.HasValue).Select(x => x.AppUserId.Value).ToHashSet(),
            ExpiresAtTicks = nowTicks + TimeSpan.FromSeconds(30).Ticks
        };
        _cachedSeatAllowlist = overLimitSnap;
        return overLimitSnap;
    }

    private static (bool Allowed, long CurrentOnline, string CodeTag) TryAcquireInMemory(
        string userStr,
        string connectionId,
        long nowMs,
        long expireMs,
        int maxOnlineUsers,
        int maxDevicesPerUser,
        int maxOnlineConnections,
        bool isAdmin)
    {
        lock (InMemoryOnlineSync)
        {
            PurgeExpiredLocked(InMemoryOnlineUsers, nowMs);
            PurgeExpiredLocked(InMemoryConnections, nowMs);
            if (InMemoryUserDevices.TryGetValue(userStr, out var existingDevs))
            {
                PurgeExpiredLocked(existingDevs, nowMs);
                if (existingDevs.Count == 0)
                {
                    InMemoryUserDevices.Remove(userStr);
                    InMemoryOnlineUsers.Remove(userStr);
                }
            }

            if (isAdmin)
            {
                return (true, InMemoryOnlineUsers.Count, "ADMIN_BYPASS");
            }

            if (!InMemoryConnections.ContainsKey(connectionId) &&
                maxOnlineConnections >= 0 &&
                InMemoryConnections.Count >= maxOnlineConnections)
            {
                return (false, InMemoryOnlineUsers.Count, "MAX_CONNECTIONS");
            }

            if (InMemoryOnlineUsers.ContainsKey(userStr))
            {
                if (!InMemoryUserDevices.TryGetValue(userStr, out var userDevs))
                {
                    userDevs = new Dictionary<string, long>(StringComparer.Ordinal);
                    InMemoryUserDevices[userStr] = userDevs;
                }

                if (!userDevs.ContainsKey(connectionId) &&
                    maxDevicesPerUser > 0 &&
                    userDevs.Count >= maxDevicesPerUser)
                {
                    return (false, InMemoryOnlineUsers.Count, "MAX_DEVICES");
                }

                InMemoryOnlineUsers[userStr] = expireMs;
                userDevs[connectionId] = expireMs;
                InMemoryConnections[connectionId] = expireMs;
                return (true, InMemoryOnlineUsers.Count, "RENEWED");
            }

            if (maxOnlineUsers >= 0 && InMemoryOnlineUsers.Count >= maxOnlineUsers)
            {
                return (false, InMemoryOnlineUsers.Count, "MAX_USERS");
            }

            InMemoryOnlineUsers[userStr] = expireMs;
            InMemoryUserDevices[userStr] = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                [connectionId] = expireMs
            };
            InMemoryConnections[connectionId] = expireMs;
            return (true, InMemoryOnlineUsers.Count, "OK");
        }
    }

    private static void PurgeExpiredLocked(Dictionary<string, long> dict, long nowMs)
    {
        if (dict.Count == 0)
        {
            return;
        }
        List<string> expired = null;
        foreach (var kv in dict)
        {
            if (kv.Value <= nowMs)
            {
                expired ??= [];
                expired.Add(kv.Key);
            }
        }
        if (expired != null)
        {
            foreach (var k in expired)
            {
                dict.Remove(k);
            }
        }
    }

    private sealed class CachedSeatAllowlist
    {
        public int MaxUsers { get; set; }
        public bool IsOverLimit { get; set; }
        public HashSet<long> AllowedPersonalChatObjectIds { get; set; } = [];
        public HashSet<Guid> AllowedUserIds { get; set; } = [];
        public long ExpiresAtTicks { get; set; }
    }
}

public class LicenseChangedDistributedEventHandler(
    ILicenseStateProvider stateProvider,
    ILicenseQuotaManager quotaManager)
    : IDistributedEventHandler<LicenseChangedEto>, ITransientDependency
{
    public async Task HandleEventAsync(LicenseChangedEto eventData)
    {
        quotaManager.InvalidateSeatCache();
        await stateProvider.RefreshAsync(advanceHighWaterMark: false);
    }
}
