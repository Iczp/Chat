﻿using IczpNet.AbpCommons.Extensions;
using IczpNet.Chat.DataFilters;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.RedisMapping;
using IczpNet.Chat.RedisServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Reactive;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Json;
using Volo.Abp.Uow;

namespace IczpNet.Chat.SessionUnits;

public class SessionUnitCacheManager : RedisService, ISessionUnitCacheManager
{
    protected IOptions<SessionUnitOptions> SessionUnitOptions => LazyServiceProvider.LazyGetRequiredService<IOptions<SessionUnitOptions>>();
    protected IJsonSerializer JsonSerializer => LazyServiceProvider.LazyGetRequiredService<IJsonSerializer>();

    protected SessionUnitOptions Config => SessionUnitOptions.Value;

    protected override TimeSpan? CacheExpire => Config.CacheExpire;

    private delegate Task SessionMemberLoader(Guid sessionId, IBatch batch, MemberMaps maps);

    protected string SessionUnitsPrefix => $"{Options.Value.KeyPrefix}SessionUnits:";
    protected string MessagesPrefix => $"{Options.Value.KeyPrefix}Messages:";

    private const string UnitKeyPattern = "Units:";

    /// <summary>
    /// 会话单元详情信息
    /// </summary>
    /// <param name="unitId"></param>
    /// <returns></returns>
    private RedisKey UnitHashKey(Guid unitId) => $"{SessionUnitsPrefix}{UnitKeyPattern}{unitId}";
    private RedisKey BadgeDoneKey(Guid sessionId, long messageId) => $"{SessionUnitsPrefix}BadgeDone:{sessionId}:{messageId}";
    private RedisKey BadgeChunkKey(Guid sessionId, long messageId) => $"{SessionUnitsPrefix}BadgeChunk:{sessionId}:{messageId}";
    private static readonly TimeSpan BadgeIdempotencyTtl = TimeSpan.FromDays(2);

    /// <summary>
    /// 变更的Units,用于同步到数据库
    /// </summary>
    /// <returns></returns>
    private RedisKey DirtySetKey() => $"{SessionUnitsPrefix}Dirty";

    private RedisKey DirtyProcessingRegistryKey() => $"{SessionUnitsPrefix}Dirty:ProcessingKeys";

    /// <summary>
    /// TryParse UnitId
    /// </summary>
    /// <param name="key"></param>
    /// <param name="unitId"></param>
    /// <returns></returns>
    private bool TryParseUnitId(RedisKey key, out Guid unitId)
    {
        var keyStr = key.ToString();

        unitId = Guid.Empty;

        if (!keyStr.StartsWith(SessionUnitsPrefix + UnitKeyPattern))
            return false;

        var guidPart = keyStr[(SessionUnitsPrefix.Length + UnitKeyPattern.Length)..];

        return Guid.TryParse(guidPart, out unitId);
    }

    /// <summary>
    /// 会话单元集合
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionMembersSetKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Members:{sessionId}";

    /// <summary>
    /// 置顶的会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionPinnedSortingHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:PinnedSorting:{sessionId}";

    /// <summary>
    /// 静默会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionImmersedHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Immersed:{sessionId}";

    /// <summary>
    /// 创建人
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionCreatorHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Creator:{sessionId}";

    /// <summary>
    /// 非公开会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionPrivateHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Private:{sessionId}";

    /// <summary>
    /// 成员索引
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionIndexedHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Indexed:{sessionId}";

    /// <summary>
    /// 固定的会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionStaticHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Static:{sessionId}";

    /// <summary>
    /// 创建人
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    private RedisKey SessionBoxHashKey(Guid sessionId) => $"{SessionUnitsPrefix}Sessions:Box:{sessionId}";

    /// <summary>
    /// 好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerFriendsSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Friends:{ownerId}";

    /// <summary>
    /// 好友分类
    /// </summary>
    /// <param name="friendType"></param>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerFriendsMapZsetKey(long ownerId, ChatObjectTypeEnums? friendType) => $"{SessionUnitsPrefix}Owners:FriendsMap:{friendType}:{ownerId}";

    /// <summary>
    /// 置顶的会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerPinnedBadgeSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:PinnedBadge:{ownerId}";

    /// <summary>
    /// 有未读消息的会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerHasBadgeSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:HasBadge:{ownerId}";

    /// <summary>
    /// 静默会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerImmersedSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Immersed:{ownerId}";

    /// <summary>
    /// 关注会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerFollowingSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Following:{ownerId}";

    /// <summary>
    /// @所有人 会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerRemindAllSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:RemindAll:{ownerId}";

    /// <summary>
    /// @所有人 会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerRemindMeSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:RemindMe:{ownerId}";

    /// <summary>
    /// 创建人 会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerCreatorSetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Creator:{ownerId}";

    /// <summary>
    /// 消息盒子
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="boxId"></param>
    /// <returns></returns>
    private RedisKey OwnerBoxFriendsSetKey(long ownerId, Guid boxId) => $"{SessionUnitsPrefix}Owners:BoxFriends:{ownerId}:{boxId}";

    /// <summary>
    /// 消息盒子角标统计
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerBoxBadgeZsetKey(long ownerId) => $"{SessionUnitsPrefix}Owners:BoxBadge:{ownerId}";

    /// <summary>
    /// 消息统计
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnerStatisticHashKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Statistic:{ownerId}";

    /// <summary>
    /// 消息统计(分类)
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey StatisticMapHashKey(long ownerId) => $"{SessionUnitsPrefix}Owners:StatisticMap:{ownerId}";

    /// <summary>
    /// 好友索引
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    private RedisKey OwnersIndexedHashKey(long ownerId) => $"{SessionUnitsPrefix}Owners:Indexed:{ownerId}";

    /// <summary>
    /// 
    /// </summary>
    /// <returns></returns>
    private RedisKey SessionMessageSetKey(Guid sessionId) => $"{MessagesPrefix}SessionMessage:{sessionId}";

    /// <summary>
    /// RedisKey： Element
    /// </summary>
    /// <param name="unit"></param>
    /// <returns></returns>
    private static SessionUnitElement GetElement(SessionUnitCacheItem unit)
    {
        return SessionUnitElement.Create(unit.OwnerId, unit.OwnerObjectType, unit.DestinationId.GetValueOrDefault(), unit.DestinationObjectType, unit.Id, unit.SessionId.GetValueOrDefault());
    }

    /// <summary>
    /// RedisScore FriendScore
    /// </summary>
    private static double GetFriendScore(double sorting, double ticks)
    {
        return FriendScore.Create(sorting, ticks);
    }

    public static string GetIndexKey(string str)
    {
        //var str = unit.RenameSpellingAbbreviation ?? unit.DestinationSpellingAbbreviation;

        if (string.IsNullOrWhiteSpace(str))
        {
            return "#";
        }

        var first = char.ToUpper(str[0]);

        if (first >= 'A' && first <= 'Z')
        {
            return first.ToString();
        }

        return "#";
    }

    #region Field names
    //private static string F_Id => nameof(SessionUnitCacheItem.Id);
    //private static string F_SessionId => nameof(SessionUnitCacheItem.SessionId);
    //private static string F_OwnerId => nameof(SessionUnitCacheItem.OwnerId);
    //private static string F_OwnerObjectType => nameof(SessionUnitCacheItem.OwnerObjectType);
    //private static string F_DestinationId => nameof(SessionUnitCacheItem.DestinationId);
    //private static string F_DestinationObjectType => nameof(SessionUnitCacheItem.DestinationObjectType);
    //private static string F_IsStatic => nameof(SessionUnitCacheItem.IsStatic);
    //private static string F_IsPublic => nameof(SessionUnitCacheItem.IsPublic);
    //private static string F_IsVisible => nameof(SessionUnitCacheItem.IsVisible);
    //private static string F_IsEnabled => nameof(SessionUnitCacheItem.IsEnabled);
    //private static string F_ReadMessageId => nameof(SessionUnitCacheItem.ReadMessageId);
    private static string F_LastMessageId => nameof(SessionUnitCacheItem.LastMessageId);
    private static string F_LastSendMessageId => nameof(SessionUnitCacheItem.LastSendMessageId);
    private static string F_LastSendTime => nameof(SessionUnitCacheItem.LastSendTime);
    private static string F_PublicBadge => nameof(SessionUnitCacheItem.PublicBadge);
    private static string F_PrivateBadge => nameof(SessionUnitCacheItem.PrivateBadge);
    private static string F_RemindAllCount => nameof(SessionUnitCacheItem.RemindAllCount);
    private static string F_RemindMeCount => nameof(SessionUnitCacheItem.RemindMeCount);
    private static string F_FollowingCount => nameof(SessionUnitCacheItem.FollowingCount);
    private static string F_Ticks => nameof(SessionUnitCacheItem.Ticks);
    private static string F_Sorting => nameof(SessionUnitCacheItem.Sorting);
    private static string F_Immersed => nameof(SessionUnitCacheItem.IsImmersed);
    private static string F_BoxId => nameof(SessionUnitCacheItem.BoxId);

    private static string F_Total_Public => nameof(SessionUnitStatistic.PublicBadge);
    private static string F_Total_Private => nameof(SessionUnitStatistic.PrivateBadge);
    private static string F_Total_Following => nameof(SessionUnitStatistic.Following);
    private static string F_Total_RemindMe => nameof(SessionUnitStatistic.RemindMe);
    private static string F_Total_RemindAll => nameof(SessionUnitStatistic.RemindAll);
    private static string F_Total_Immersed => nameof(SessionUnitStatistic.Immersed);
    private static string F_Total_Pinned => nameof(SessionUnitStatistic.Pinned);

    #endregion

    // Message-created events can be delivered concurrently by separate hosts.
    // Keep the unit hash and every list index on the same message version so a
    // delayed event cannot leave a newer score paired with older hash fields.
    private const string SetLastMessageStateScript = @"
local seq = tonumber(ARGV[9])
local currentSeq = tonumber(redis.call('HGET', KEYS[1], 'LastMessageSeq')) or 0
if seq < currentSeq then return 0 end
if seq == 0 then
    local previous = redis.call('HGET', KEYS[1], ARGV[2])
    local incoming = ARGV[4]
    if previous and (#previous > #incoming or (#previous == #incoming and previous > incoming)) then
        return 0
    end
end
-- Redis 8 multi-field HSET updates sequence, message id and ticks in one command.
local sorting = tonumber(redis.call('HGET', KEYS[1], ARGV[6]))
if not sorting then
    sorting = tonumber(ARGV[7])
end
local score = sorting * tonumber(ARGV[8]) + tonumber(ARGV[5])

redis.call('HSET', KEYS[1], 'LastMessageSeq', ARGV[9], ARGV[2], ARGV[4], ARGV[3], ARGV[5])
redis.call('ZADD', KEYS[2], score, ARGV[1])
redis.call('ZADD', KEYS[3], ARGV[4], ARGV[1])

if #KEYS > 3 then
    redis.call('ZADD', KEYS[4], score, ARGV[1])
end

return 1";

    private static void SetLastMessageState(
        IBatch batch,
        RedisKey unitKey,
        RedisKey ownerFriendsSetKey,
        RedisKey dirtySetKey,
        RedisKey? ownerBoxFriendsSetKey,
        SessionUnitElement element,
        long lastMessageId,
        long sessionSeq,
        long ticks,
        long sorting)
    {
        var keys = ownerBoxFriendsSetKey.HasValue
            ? new RedisKey[] { unitKey, ownerFriendsSetKey, dirtySetKey, ownerBoxFriendsSetKey.Value }
            : new RedisKey[] { unitKey, ownerFriendsSetKey, dirtySetKey };

        _ = batch.ScriptEvaluateAsync(
            SetLastMessageStateScript,
            keys,
            [element, F_LastMessageId, F_Ticks, lastMessageId, ticks, F_Sorting, sorting, FriendScore.Multiplier, sessionSeq]);
    }

    private const string SetPinningScript = @"
local oldScore = redis.call('ZSCORE', KEYS[2], ARGV[1])
if not oldScore then
    return 0
end

local multiplier = tonumber(ARGV[4])
local ticks = (ARGV[6] and tonumber(ARGV[6]) > 0) and tonumber(ARGV[6]) or (tonumber(oldScore) - math.floor(tonumber(oldScore) / multiplier) * multiplier)
local score = tonumber(ARGV[3]) * multiplier + ticks

if redis.call('EXISTS', KEYS[1]) == 1 then
    if ARGV[6] and tonumber(ARGV[6]) > 0 and ARGV[7] then
        redis.call('HSET', KEYS[1], ARGV[2], ARGV[3], ARGV[7], ARGV[6])
    else
        redis.call('HSET', KEYS[1], ARGV[2], ARGV[3])
    end
end

if tonumber(ARGV[3]) == 0 then
    redis.call('ZREM', KEYS[3], ARGV[1])
    redis.call('HDEL', KEYS[4], ARGV[1])
else
    redis.call('ZADD', KEYS[3], ARGV[5], ARGV[1])
    redis.call('HSET', KEYS[4], ARGV[1], ARGV[3])
end

redis.call('ZADD', KEYS[2], score, ARGV[1])
if #KEYS > 4 then
    redis.call('ZADD', KEYS[5], score, ARGV[1])
end
return 1";

    #region Initialize / Ensure helpers


    private static HashEntry[] MapToHashEntries(SessionUnitCacheItem unit)
    {
        return RedisMapper.ToHashEntries(unit);
    }

    private void SetOwnerStatistic(IBatch batch, long ownerId, SessionUnitStatistic statistic)
    {
        var ownerStatisticSetKey = OwnerStatisticHashKey(ownerId);
        var entries = RedisMapper.ToHashEntries(statistic);
        _ = batch.HashSetAsync(ownerStatisticSetKey, entries);
        Expire(batch, ownerStatisticSetKey, CacheExpire);
    }

    private void SetOwnerStatisticTypedMap(IBatch batch, long ownerId, Dictionary<ChatObjectTypeEnums, long> statTypedMap)
    {
        //destinations
        var statisticTypedSetKey = StatisticMapHashKey(ownerId);
        foreach (var item in statTypedMap)
        {
            _ = batch.HashSetAsync(statisticTypedSetKey, item.Key.ToString(), item.Value);
        }
        Expire(batch, statisticTypedSetKey, CacheExpire);
    }

    private void SetOwnerBoxBadge(IBatch batch, long ownerId, Dictionary<Guid, long> statBoxMap)
    {
        var ownerBoxBadgeZsetKey = OwnerBoxBadgeZsetKey(ownerId);
        foreach (var item in statBoxMap)
        {
            var boxId = item.Key;
            _ = batch.SortedSetAddAsync(ownerBoxBadgeZsetKey, boxId.ToString(), statBoxMap.GetValueOrDefault(boxId));
        }
        Expire(batch, ownerBoxBadgeZsetKey, CacheExpire);
    }


    private void SetOwnerPinning(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.Sorting > 0, () => OwnerPinnedBadgeSetKey(unit.OwnerId), element, unit.PublicBadge, batch: batch, expiry: CacheExpire);

    private void SetOwnerHasBadge(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.PublicBadge > 0, () => OwnerHasBadgeSetKey(unit.OwnerId), element, unit.PublicBadge, batch: batch, expiry: CacheExpire);

    private void SetOwnerImmersed(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.IsImmersed, () => OwnerImmersedSetKey(unit.OwnerId), element, unit.PublicBadge, batch: batch, expiry: CacheExpire);

    private void SetOwnerFollowing(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.FollowingCount > 0, () => OwnerFollowingSetKey(unit.OwnerId), element, unit.FollowingCount, batch: batch, expiry: CacheExpire);

    private void SetOwnerRemindAll(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.RemindAllCount > 0, () => OwnerRemindAllSetKey(unit.OwnerId), element, unit.RemindAllCount, batch: batch, expiry: CacheExpire);

    private void SetOwnerRemindMe(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.RemindMeCount > 0, () => OwnerRemindMeSetKey(unit.OwnerId), element, unit.RemindMeCount, batch: batch, expiry: CacheExpire);

    private void SetOwnerCreator(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => SortedSetIf(unit.IsCreator, () => OwnerCreatorSetKey(unit.OwnerId), element, unit.PublicBadge, batch: batch, expiry: CacheExpire);

    private void SetOwnerBoxFriends(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit, double score)
         => SortedSetIf(unit.BoxId.HasValue, () => OwnerBoxFriendsSetKey(unit.OwnerId, unit.BoxId.Value), element, score, batch: batch, expiry: CacheExpire);

    private void SetOwnerBoxFriends(IBatch batch, long ownerId, Guid? boxId, SessionUnitElement element, double score)
         => SortedSetIf(boxId.HasValue, () => OwnerBoxFriendsSetKey(ownerId, boxId.Value), element, score, batch: batch, expiry: CacheExpire);

    private void SetOwnerFriends(IBatch batch, long ownerId, SessionUnitElement element, double score)
        => SortedSetIf(true, () => OwnerFriendsSetKey(ownerId), element, score, batch: batch, expiry: CacheExpire);

    private void SetOwnerFriendMap(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit, double score)
        => SortedSetIf(true, () => OwnerFriendsMapZsetKey(unit.OwnerId, unit.DestinationObjectType), element, score, batch: batch, expiry: CacheExpire);

    private void SetOwnerIndexed(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
    {
        var abbr = unit.RenameSpellingAbbreviation ?? unit.DestinationNameSpellingAbbreviation ?? string.Empty;
        var index = GetIndexKey(abbr);
        var contact = new ContactValue()
        {
            Index = index,
            Abbr = abbr,
            Rename = unit.Rename,
            Name = unit.DestinationName,
            NameSpelling = unit.RenameSpellingAbbreviation ?? unit.DestinationNameSpelling ?? string.Empty,
            Portrait = unit.DestinationPortrait,
            Thumbnail = unit.DestinationThumbnail,
            Mobile = null,
        };
        HashSetIf(true, () => OwnersIndexedHashKey(unit.OwnerId), element, JsonSerializer.Serialize(contact), batch: batch, expiry: null);
    }

    private void SetSessionPinnedSorting(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(unit.Sorting > 0, () => SessionPinnedSortingHashKey(unit.SessionId.Value), element, unit.Sorting, batch: batch, expiry: CacheExpire);

    private void SetSessionImmersed(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(unit.IsImmersed, () => SessionImmersedHashKey(unit.SessionId.Value), element, unit.IsImmersed, batch: batch, expiry: CacheExpire);

    private void SetSessionCreator(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(unit.IsCreator, () => SessionImmersedHashKey(unit.SessionId.Value), element, unit.IsCreator, batch: batch, expiry: CacheExpire);

    private void SetSessionPrivate(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(!unit.IsPublic, () => SessionPrivateHashKey(unit.SessionId.Value), element, !unit.IsPublic, batch: batch, expiry: CacheExpire);

    private void SetSessionStatic(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(unit.IsStatic, () => SessionStaticHashKey(unit.SessionId.Value), element, unit.IsStatic, batch: batch, expiry: CacheExpire);

    private void SetSessionBox(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit)
        => HashSetIf(unit.BoxId.HasValue, () => SessionBoxHashKey(unit.SessionId.Value), element, unit.BoxId.ToString(), batch: batch, expiry: CacheExpire);


    private void SetUnit(IBatch batch, SessionUnitCacheItem unit, bool refreshExpire)
    {
        var unitKey = UnitHashKey(unit.Id);
        var entries = MapToHashEntries(unit);
        _ = batch.HashSetAsync(unitKey, entries);
        //if (refreshExpire)
        //{
        //    Expire(batch, unitKey, CacheExpire);
        //}
    }

    private string GetFriendTypeKey(FriendViews friendView, long ownerId, Guid? boxId = null)
    {
        return friendView switch
        {
            FriendViews.All => boxId.HasValue ? OwnerBoxFriendsSetKey(ownerId, boxId.Value) : OwnerFriendsSetKey(ownerId),
            FriendViews.HasBadge => OwnerHasBadgeSetKey(ownerId),
            FriendViews.Pinned => OwnerPinnedBadgeSetKey(ownerId),
            FriendViews.Following => OwnerFollowingSetKey(ownerId),
            FriendViews.RemindAll => OwnerRemindAllSetKey(ownerId),
            FriendViews.RemindMe => OwnerRemindMeSetKey(ownerId),
            FriendViews.Immersed => OwnerImmersedSetKey(ownerId),
            FriendViews.Creator => OwnerCreatorSetKey(ownerId),
            _ => throw new UserFriendlyException($"Non handle FriendTypes:{friendView}"),
        };
    }

    private static Task<Dictionary<SessionUnitElement, TValue>> GetSessionMembersMapAsync<TValue>(IBatch batch, string redisKey, Func<RedisValue, TValue> valueSelector)
    {
        // 注意这里不 await，而是直接返回 Task
        var entriesTask = batch.HashGetAllAsync(redisKey);

        return entriesTask.ContinueWith(t =>
            t.Result.ToDictionary(
                x => SessionUnitElement.Parse(x.Name),
                x => valueSelector(x.Value)
            )
        );
    }

    private async Task<IEnumerable<KeyValuePair<SessionUnitElement, TValue>>> GetSessionMembersAsync<TValue>(string redisKey, Func<RedisValue, TValue> valueSelector)
    {
        var entries = await Database.HashGetAllAsync(redisKey);
        return entries.Select(x =>
            new KeyValuePair<SessionUnitElement, TValue>(
                SessionUnitElement.Parse(x.Name),
                valueSelector(x.Value)
            ));
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> SetMembersAsync(Guid sessionId, IEnumerable<SessionUnitCacheItem> units)
    {
        ArgumentNullException.ThrowIfNull(units);

        var stopwatch = Stopwatch.StartNew();

        var unitList = units.ToList();

        if (unitList.Count == 0) return [];

        var batch = Database.CreateBatch();

        //var lastMsgKey = LastMessageSetKey(sessionId);

        var unitKeys = unitList.Select(x => UnitHashKey(x.Id)).ToList();
        var unitKeysExists = await BatchKeyExistsAsync(unitKeys);
        var existsCount = unitKeysExists.Count(x => x.Value);

        var uncachedUnitIds = unitKeysExists.Where(x => !x.Value)
            .Select(x => (Guid?)(TryParseUnitId(x.Key, out Guid _unitId) ? _unitId : null))
            .Where(x => x.HasValue)
            .Select(x => x.Value)
            //.Distinct()
            .ToHashSet()
            ;

        var uncachedUnits = unitList.Where(x => uncachedUnitIds.Contains(x.Id)).ToList();

        foreach (var unit in uncachedUnits)
        {
            SetUnit(batch, unit, refreshExpire: true);
        }

        Logger.LogInformation("sessionId={sessionId},unitKeysExists:{ExistsCount}",
            sessionId,
            existsCount);


        // clear existing set to avoid stale members
        _ = batch.KeyDeleteAsync(SessionMembersSetKey(sessionId));
        // BuildSessionMembers
        BuildSessionMembers(batch, sessionId, unitList);

        batch.Execute();

        Logger.LogInformation(
           "[{Method}] sessionId={sessionId}, count:{Count},Exists:{ExistsCount} Elapsed:{Elapsed}ms",
           nameof(SetMembersAsync),
           sessionId,
           unitList.Count,
           existsCount,
           stopwatch.ElapsedMilliseconds);

        return units;
    }

    private void BuildSessionMembers(IBatch batch, Guid sessionId, List<SessionUnitCacheItem> unitList)
    {
        var sessionMembersSetKey = SessionMembersSetKey(sessionId);
        foreach (var unit in unitList)
        {
            // set session relations
            SetSessionRelations(batch, sessionMembersSetKey, unit);
        }
        Expire(batch, sessionMembersSetKey, CacheExpire);
    }

    private void SetSessionRelations(IBatch batch, RedisKey sessionMembersSetKey, SessionUnitCacheItem unit)
    {
        var element = GetElement(unit);
        var score = MemberScore.Create(unit.IsCreator, unit.IsAdmin, unit.CreationTime);
        _ = batch.SortedSetAddAsync(sessionMembersSetKey, element, score);

        // set session Topping
        SetSessionPinnedSorting(batch, element, unit);
        // set session Immersed
        SetSessionImmersed(batch, element, unit);
        // set sessuib IsCreator
        SetSessionCreator(batch, element, unit);
        // set sessuib IsPublic==false
        SetSessionPrivate(batch, element, unit);
        // set sessuib IsStatic
        SetSessionStatic(batch, element, unit);
        // set session boxId
        SetSessionBox(batch, element, unit);
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> SetMembersAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        ArgumentNullException.ThrowIfNull(fetchTask);
        var units = (await fetchTask(sessionId))?.ToList() ?? [];
        return await SetMembersAsync(sessionId, units);
    }

    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> _memberLoadLocks = new();

    public async Task<IEnumerable<SessionUnitCacheItem>> SetMembersIfNotExistsAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        if (await Database.KeyExistsAsync(SessionMembersSetKey(sessionId)))
        {
            return null;
        }

        var semaphore = _memberLoadLocks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync();
        try
        {
            if (await Database.KeyExistsAsync(SessionMembersSetKey(sessionId)))
            {
                return null;
            }
            return await SetMembersAsync(sessionId, fetchTask);
        }
        finally
        {
            semaphore.Release();
            if (semaphore.CurrentCount == 1)
            {
                _memberLoadLocks.TryRemove(sessionId, out _);
            }
        }
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> GetOrSetMembersAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        return await SetMembersIfNotExistsAsync(sessionId, fetchTask) ?? await GetMemberUnitsAsync(sessionId);
    }

    /// <summary>
    /// 批量加载成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="load"></param>
    /// <returns></returns>
    public async Task<MemberMaps> BatchGetMembersMapAsync(Guid sessionId, MemberLoad load)
    {
        var result = new MemberMaps();
        var batch = Database.CreateBatch();
        var tasks = new List<Task>();

        if (load.HasFlag(MemberLoad.Pinned))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionPinnedSortingHashKey(sessionId), x => x.ToLong()).ContinueWith(t => result.Pinned = t.Result));
        }

        if (load.HasFlag(MemberLoad.Immersed))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionImmersedHashKey(sessionId), x => x.ToBoolean()).ContinueWith(t => result.Immersed = t.Result));
        }

        if (load.HasFlag(MemberLoad.Creator))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionCreatorHashKey(sessionId), x => x.ToBoolean()).ContinueWith(t => result.Creator = t.Result));
        }

        if (load.HasFlag(MemberLoad.Private))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionPrivateHashKey(sessionId), x => x.ToBoolean()).ContinueWith(t => result.Private = t.Result));
        }

        if (load.HasFlag(MemberLoad.Static))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionStaticHashKey(sessionId), x => x.ToBoolean()).ContinueWith(t => result.Static = t.Result));
        }

        if (load.HasFlag(MemberLoad.Box))
        {
            tasks.Add(GetSessionMembersMapAsync(batch, SessionBoxHashKey(sessionId), x => x.ToGuid()).ContinueWith(t => result.Box = t.Result));
        }

        // 批量执行 Redis
        batch.Execute();

        await Task.WhenAll(tasks);

        return result;
    }

    /// <summary>
    /// 获取会话成员映射
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns>{Key:SessionUnitId, Value:OwnerId}</returns>
    public async Task<IDictionary<Guid, SessionUnitElement>> GetMembersMapAsync(Guid sessionId)
    {
        var redisZset = await Database.SortedSetRangeByScoreWithScoresAsync(SessionMembersSetKey(sessionId));
        var dict = redisZset
            .Select(x => SessionUnitElement.Parse(x.Element))
            .ToDictionary(x => x.SessionUnitId);
        return dict;
    }

    /// <summary>
    /// 获取置顶会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns>{Key:OwnerId, Value:Sorting}</returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, long>>> GetPinnedMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionPinnedSortingHashKey(sessionId), v => v.ToLong());

    /// <summary>
    /// 获取静默会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns>{Key:OwnerId, Value:PublicBadge}</returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetImmersedMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionImmersedHashKey(sessionId), v => v.ToBoolean());

    /// <summary>
    /// 获取静默会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetCreatorMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionCreatorHashKey(sessionId), v => v.ToBoolean());

    /// <summary>
    /// 获取非公开会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetPrivateMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionPrivateHashKey(sessionId), v => v.ToBoolean());

    /// <summary>
    /// 获取固定会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetStaticMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionStaticHashKey(sessionId), v => v.ToBoolean());

    /// <summary>
    /// 获取消息盒子会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public Task<IEnumerable<KeyValuePair<SessionUnitElement, Guid>>> GetBoxMembersAsync(Guid sessionId)
        => GetSessionMembersAsync(SessionBoxHashKey(sessionId), v => v.ToGuid());

    /// <summary>
    /// 获取会话单元数量
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public async Task<long> GetMembersCountAsync(Guid sessionId)
    {
        var totalCount = await Database.SortedSetLengthAsync(SessionMembersSetKey(sessionId));
        var privateCount = await Database.HashLengthAsync(SessionPrivateHashKey(sessionId));
        var result = totalCount - privateCount;
        return result;
    }

    public async Task<IEnumerable<KeyValuePair<SessionUnitElement, MemberScore>>> GetRawMembersAsync(
        Guid sessionId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var redisZset = await Database.SortedSetRangeByScoreWithScoresAsync(
            key: SessionMembersSetKey(sessionId),
            start: minScore,
            stop: maxScore,
            skip: skip,
            take: take,
            order: isDescending ? Order.Descending : Order.Ascending);
        return redisZset.Select(x => new KeyValuePair<SessionUnitElement, MemberScore>(SessionUnitElement.Parse(x.Element), new MemberScore(x.Score))); ;
    }

    public async Task<IEnumerable<MemberModel>> GetMembersAsync(
        Guid sessionId,
        bool? isCreator = null,
        bool? isPrivate = null,
        bool? isStatic = null,
        bool? isImmersed = null,

        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var redisZset = await GetRawMembersAsync(
            sessionId: sessionId,
            minScore: minScore,
            maxScore: maxScore,
            skip: skip,
            take: take,
            isDescending: isDescending);

        var memberLoad = MemberLoad.Creator;

        if (isPrivate.HasValue)
        {
            memberLoad |= MemberLoad.Private;
        }
        if (isStatic.HasValue)
        {
            memberLoad |= MemberLoad.Static;
        }
        if (isImmersed.HasValue)
        {
            memberLoad |= MemberLoad.Immersed;
        }
        var maps = await BatchGetMembersMapAsync(sessionId, memberLoad);

        return redisZset
            // Private
            .WhereIf(maps.Private.Count != 0 && isPrivate == true, x => maps.Private.Select(d => d.Key).Contains(x.Key))
            .WhereIf(maps.Private.Count != 0 && isPrivate == false, x => !maps.Private.Select(d => d.Key).Contains(x.Key))
            // Static
            .WhereIf(maps.Static.Count != 0 && isStatic == true, x => maps.Static.Select(d => d.Key).Contains(x.Key))
            .WhereIf(maps.Static.Count != 0 && isStatic == false, x => !maps.Static.Select(d => d.Key).Contains(x.Key))
            // isImmersed
            .WhereIf(maps.Immersed.Count != 0 && isImmersed == true, x => maps.Immersed.Select(d => d.Key).Contains(x.Key))
            .WhereIf(maps.Immersed.Count != 0 && isImmersed == false, x => !maps.Immersed.Select(d => d.Key).Contains(x.Key))
            .Select(x =>
            {
                var element = x.Key;
                var score = x.Value;
                return new MemberModel
                {
                    SessionId = element.SessionId,
                    OwnerId = element.OwnerId,
                    OwnerObjectType = element.OwnerObjectType,
                    DestinationId = element.DestinationId,
                    DestinationObjectType = element.DestinationObjectType,
                    Id = element.SessionUnitId,
                    CreationTime = score.CreationTime,
                    IsCreator = score.IsCreator,
                    Score = score.Value,
                };
            })
           ;
    }



    public async Task<IEnumerable<SessionUnitCacheItem>> GetMemberUnitsAsync(
       Guid sessionId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var members = await GetMembersAsync(
             sessionId: sessionId,
             minScore: minScore,
             maxScore: maxScore,
             skip: skip,
             take: take,
             isDescending: isDescending);
        var unitIds = members.Select(x => x.Id).Distinct().ToList();
        var kvs = await GetManyAsync(unitIds);
        return kvs.Where(x => x.Value != null).Select(x => x.Value);
    }

    #endregion

    #region GetListByOwnerIdAsync (DB initial values + Redis merge)

    /// <summary>
    /// 角标累积统计
    /// </summary>
    /// <param name="unit"></param>
    /// <param name="stat"></param>
    /// <param name="statTypedMap"></param>
    /// <param name="statBoxMap"></param>
    private static void AccumulateStatistics(SessionUnitCacheItem unit, SessionUnitStatistic stat, Dictionary<ChatObjectTypeEnums, long> statTypedMap, Dictionary<Guid, long> statBoxMap)
    {
        //Pinned
        if (unit.Sorting > 0)
        {
            stat.Pinned += unit.PublicBadge;
        }
        //IsImmersed
        if (unit.IsImmersed)
        {
            stat.Immersed += unit.PublicBadge;
        }
        else
        {
            //非静默统计PublicBadge
            stat.PublicBadge += unit.PublicBadge;
            // statTypedMap
            if (unit.DestinationObjectType.HasValue)
            {
                statTypedMap[unit.DestinationObjectType.Value] += unit.PublicBadge;
            }
            // statBoxMap
            if (unit.BoxId.HasValue)
            {
                if (!statBoxMap.ContainsKey(unit.BoxId.Value))
                {
                    statBoxMap[unit.BoxId.Value] = 0;
                }
                statBoxMap[unit.BoxId.Value] += unit.PublicBadge;
            }
        }
        stat.PrivateBadge += unit.PrivateBadge;
        stat.RemindMe += unit.RemindMeCount;
        stat.RemindAll += unit.RemindAllCount;
        stat.Following += unit.FollowingCount;
    }

    private sealed record StatisticContext(SessionUnitStatistic Statistic, Dictionary<ChatObjectTypeEnums, long> StatisticTypedMap, Dictionary<Guid, long> StatisticBoxMap);

    private StatisticContext BuildOwnerStatistics(IBatch batch, long ownerId, IEnumerable<SessionUnitCacheItem> units)
    {
        var stat = new SessionUnitStatistic();
        var statBoxMap = new Dictionary<Guid, long>();
        var statTypedMap = Enum.GetValues<ChatObjectTypeEnums>()
            .ToDictionary(x => x, _ => 0L);

        var ownerFriendsSetKey = OwnerFriendsSetKey(ownerId);

        foreach (var unit in units)
        {
            var element = GetElement(unit);
            var score = GetFriendScore(unit.Sorting, unit.Ticks);

            // set friends
            _ = batch.SortedSetAddAsync(ownerFriendsSetKey, element, score);

            // 刷新所有UnitKey过期时间
            //Expire(batch, UnitHashKey(unit.Id), CacheExpire);

            // 设置所有者关系
            SetOwnerRelations(batch, element, unit, score);

            // 设置索引
            SetOwnerIndexed(batch, element, unit);

            //累积统计角标
            AccumulateStatistics(unit, stat, statTypedMap, statBoxMap);
        }
        Expire(batch, ownerFriendsSetKey, CacheExpire);
        //Expire(batch, OwnersIndexedHashKey(ownerId), CacheExpire);
        // Expire(batch,ownerFriendsSetKey, CacheExpire);

        return new(stat, statTypedMap, statBoxMap);
    }
    /// <summary>
    /// 所有者统计
    /// </summary>
    /// <param name="batch"></param>
    /// <param name="ownerId"></param>
    /// <param name="context"></param>
    private void SetOwnerStatistics(IBatch batch, long ownerId, StatisticContext context)
    {
        // BoxBadge
        SetOwnerBoxBadge(batch, ownerId, context.StatisticBoxMap);
        // Statistic
        SetOwnerStatistic(batch, ownerId, context.Statistic);
        // StatisticMap
        SetOwnerStatisticTypedMap(batch, ownerId, context.StatisticTypedMap);
    }

    /// <summary>
    /// 设置所有者关系
    /// </summary>
    /// <param name="batch"></param>
    /// <param name="element"></param>
    /// <param name="unit"></param>
    /// <param name="score"></param>
    private void SetOwnerRelations(IBatch batch, SessionUnitElement element, SessionUnitCacheItem unit, double score)
    {
        // set Topping
        SetOwnerPinning(batch, element, unit);
        // set Immersed
        SetOwnerImmersed(batch, element, unit);

        SetOwnerRemindMe(batch, element, unit);
        SetOwnerRemindAll(batch, element, unit);
        SetOwnerFollowing(batch, element, unit);
        SetOwnerFriendMap(batch, element, unit, score);
        SetOwnerBoxFriends(batch, element, unit, score);
        SetOwnerCreator(batch, element, unit);
        SetOwnerHasBadge(batch, element, unit);
    }

    private async Task<(List<SessionUnitCacheItem> cached, List<SessionUnitCacheItem> uncached)> LoadCachedUnitsAsync(long ownerId, IEnumerable<SessionUnitCacheItem> units)
    {
        var unitList = units?.Where(x => x != null && x.OwnerId == ownerId).ToList() ?? [];

        //trace.Log("GetManyAsync Start");
        var unitMap = await GetManyAsync(units.Select(x => x.Id));
        //trace.Log("GetManyAsync End");

        var cachedUnits = unitMap.Where(x => x.Value != null).Select(x => x.Value).ToList();
        var uncachedUnits = unitList.ExceptBy(cachedUnits.Select(x => x.Id), x => x.Id).ToList();

        //trace.Log($"cached={cached.Count}, uncached={uncached.Count}");
        return (cachedUnits, uncachedUnits);
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> SetFriendsAsync(long ownerId, IEnumerable<SessionUnitCacheItem> units)
    {
        var stopwatch = Stopwatch.StartNew();

        var (cachedUnits, uncachedUnits) = await LoadCachedUnitsAsync(ownerId, units);

        var batch = Database.CreateBatch();

        //clear existing set to avoid stale members
        _ = batch.KeyDeleteAsync(OwnerStatisticHashKey(ownerId));

        foreach (var unit in uncachedUnits)
        {
            SetUnit(batch, unit, refreshExpire: false);
        }

        //合并
        var allList = cachedUnits.Concat(uncachedUnits);
        Logger.LogInformation("allList count={count}", allList.Count());

        // build Statistics
        var ctx = BuildOwnerStatistics(batch, ownerId, allList);

        // set Statistics
        SetOwnerStatistics(batch, ownerId, ctx);

        batch.Execute();

        Logger.LogInformation("batch.Execute() [{Elapsed}]ms", stopwatch.ElapsedMilliseconds);

        return allList;
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> SetFriendsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        ArgumentNullException.ThrowIfNull(fetchTask);
        var stopwatch = Stopwatch.StartNew();
        var index = 0;
        void Log(string log)
        {
            index++;
            Logger.LogInformation($"{nameof(SetFriendsAsync)}({index})--[{stopwatch.ElapsedMilliseconds}ms]: {log}");
        }
        Log($"fetchUnits ownerId:{ownerId} Start");
        var units = (await fetchTask(ownerId))?.ToList() ?? [];
        Log($"fetchUnits ownerId:{ownerId} End, units:{units.Count}");
        return await SetFriendsAsync(ownerId, units);
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> SetFriendsIfNotExistsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        if (!await Database.KeyExistsAsync(OwnerStatisticHashKey(ownerId)))
        {
            return await SetFriendsAsync(ownerId, fetchTask);
        }
        return null;
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> GetOrSetFriendsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask)
    {
        return await SetFriendsIfNotExistsAsync(ownerId, fetchTask) ?? await GetFriendUnitsAsync(ownerId);
    }

    public async Task<Dictionary<long, IEnumerable<SessionUnitElement>>> GetFriendsElementAsync(List<long> ownerIds)
    {
        var stopwatch = Stopwatch.StartNew();

        var batch = Database.CreateBatch();

        var ownerIdList = ownerIds.Distinct().ToList();

        var taskMap = ownerIdList.ToDictionary(x => x, x => batch.SortedSetRangeByScoreAsync(OwnerFriendsSetKey(x)));

        batch.Execute();

        await Task.WhenAll(taskMap.Values);

        var result = taskMap.ToDictionary(x => x.Key, x => x.Value.Result.Select(SessionUnitElement.Parse));

        Logger.LogInformation("GetFriendsElementAsync ownerIdList=[{ownerIdList}], totalCount={totalCount}, Elapsed:{Elapsed}ms",
            ownerIdList.JoinAsString(","),
            result.Values.Sum(x => x.Count()),
            stopwatch.ElapsedMilliseconds);

        return result;
    }

    /// <summary>
    /// 获取好友Score(可用于判断好友是否存在)
    /// </summary>
    /// <param name="elements"></param>
    /// <returns></returns>
    public async Task<Dictionary<long, Dictionary<long, double?>>> FindFriendsAsync(List<SessionUnitElement> elements)
    {
        var stopwatch = Stopwatch.StartNew();

        var batch = Database.CreateBatch();

        var elementMap = elements
            .Distinct()
            .GroupBy(x => x.OwnerId)
            .ToDictionary(x => x.Key, x => x.ToList());

        var taskMap = elementMap.ToDictionary(
            x => x.Key,
            x => x.Value.ToDictionary(
                e => e.DestinationId,
                e => batch.SortedSetScoreAsync(OwnerFriendsSetKey(x.Key), e)
            )
        );

        batch.Execute();

        await Task.WhenAll(taskMap.Values.SelectMany(v => v.Values));

        var result = taskMap.ToDictionary(
            x => x.Key,
            x => x.Value.ToDictionary(
                v => v.Key,
                v => v.Value.Result
                )
            );

        Logger.LogInformation("FindFriendsAsync Elapsed:{Elapsed}ms", stopwatch.ElapsedMilliseconds);

        return result;
    }

    public Task<double?> GetFriendScoreAsync(SessionUnitCacheItem unit)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return Database.SortedSetScoreAsync(
            OwnerFriendsSetKey(unit.OwnerId),
            GetElement(unit));
    }

    public async Task<IEnumerable<KeyValuePair<SessionUnitElement, FriendScore>>> GetRawFriendsAsync(long ownerId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var stopwatch = Stopwatch.StartNew();
        var entries = await Database.SortedSetRangeByScoreWithScoresAsync(
            key: OwnerFriendsSetKey(ownerId),
            start: minScore,
            stop: maxScore,
            exclude: Exclude.None,
            skip: skip,
            take: take,
            order: isDescending ? Order.Descending : Order.Ascending);
        Logger.LogInformation("GetRawFriendsAsync ownerId={ownerId}, count={count}, Elapsed:{Elapsed}ms", ownerId, entries.Length, stopwatch.ElapsedMilliseconds);
        return entries.Select(x => new KeyValuePair<SessionUnitElement, FriendScore>(SessionUnitElement.Parse(x.Element), FriendScore.Parse(x.Score)));
    }

    public async Task<IEnumerable<FriendModel>> GetFriendsAsync(
        long ownerId,
        Guid? boxId = null,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        return await GetTypedFriendsAsync(FriendViews.All,
            ownerId: ownerId,
            boxId: boxId,
            minScore: minScore,
            maxScore: maxScore,
            skip: skip,
            take: take,
            isDescending);
    }



    public async Task<IEnumerable<FriendModel>> GetTypedFriendsAsync(
        FriendViews friendView,
        long ownerId,
        Guid? boxId = null,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var stopwatch = Stopwatch.StartNew();
        var zsetKey = GetFriendTypeKey(friendView, ownerId, boxId);

        var entries = await Database.SortedSetRangeByScoreWithScoresAsync(
            key: zsetKey,
            start: minScore,
            stop: maxScore,
            exclude: Exclude.None,
            skip: skip,
            take: take,
            order: isDescending ? Order.Descending : Order.Ascending);

        Logger.LogInformation("GetTypedFriendsAsync[{zsetKey}]: friendView={friendView}, ownerId={ownerId}, count={count}, Elapsed:{Elapsed}ms",
            zsetKey,
            friendView,
            ownerId,
            entries.Length,
            stopwatch.ElapsedMilliseconds);

        stopwatch.Restart();

        var scoreMap = new Dictionary<RedisValue, double>();

        if (friendView != FriendViews.All && entries.Length > 0)
        {
            var elements = entries.Select(x => x.Element).ToArray();
            var scores = await GetZsetScoresAsync(OwnerFriendsSetKey(ownerId), elements);
            for (int i = 0; i < elements.Length; i++)
            {
                scoreMap[elements[i]] = scores[i].GetValueOrDefault();
            }
        }

        var result = entries.Select(x =>
        {
            var element = SessionUnitElement.Parse(x.Element);
            var finalScore = friendView == FriendViews.All ? x.Score : scoreMap.GetValueOrDefault(x.Element);
            var score = new FriendScore(finalScore);
            return new FriendModel
            {
                OwnerId = element.OwnerId,
                OwnerObjectType = element.OwnerObjectType,
                DestinationId = element.DestinationId,
                DestinationObjectType = element.DestinationObjectType,
                SessionId = element.SessionId,
                Id = element.SessionUnitId,
                Sorting = score.Sorting,
                Ticks = score.Ticks,
                Score = score,
            };
        });
        Logger.LogInformation("GetTypedFriendsAsync: friendView={friendView}, ownerId={ownerId}, count={count}, Elapsed:{Elapsed}ms",
            friendView,
            ownerId,
            entries.Length,
            stopwatch.ElapsedMilliseconds);
        return result;
    }

    public async Task<long> GetTypedFriendsCountAsync(FriendViews friendView, long ownerId)
    {
        return await Database.SortedSetLengthAsync(GetFriendTypeKey(friendView, ownerId, boxId: null));
    }

    /// <summary>
    /// 获取好友会话单元数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    public async Task<long> GetFriendsCountAsync(long ownerId)
    {
        return await Database.SortedSetLengthAsync(OwnerFriendsSetKey(ownerId));
    }

    /// <summary>
    /// 获取指定类型的好友列表
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="friendType"></param>
    /// <returns>Key:UnitId,Value:OwnerId</returns>
    public async Task<IEnumerable<KeyValuePair<SessionUnitElement, double>>> GetFriendsMapAsync(long ownerId, ChatObjectTypeEnums friendType)
    {
        var entries = await Database.SortedSetRangeByRankWithScoresAsync(OwnerFriendsMapZsetKey(ownerId, friendType));
        var result = entries.Select(x => new KeyValuePair<SessionUnitElement, double>(SessionUnitElement.Parse(x.Element), x.Score));
        return result;
    }

    public async Task<Dictionary<ChatObjectTypeEnums, long>> GetFriendsCountMapAsync(long ownerId, IEnumerable<ChatObjectTypeEnums> types = null)
    {
        var result = new Dictionary<ChatObjectTypeEnums, long>();
        var typeList = types ?? Enum.GetValues<ChatObjectTypeEnums>();
        foreach (var item in typeList)
        {
            var length = await Database.SortedSetLengthAsync(OwnerFriendsMapZsetKey(ownerId, item));
            result.TryAdd(item, length);
        }
        return result;
    }

    public async Task<IEnumerable<SessionUnitCacheItem>> GetFriendUnitsAsync(
        long ownerId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var ownerFriendsSetKey = OwnerFriendsSetKey(ownerId);

        // read owner zset (may be empty)
        var kvs = await GetFriendsAsync(
            ownerId: ownerId,
            minScore: minScore,
            maxScore: maxScore,
            skip: skip,
            take: take,
            isDescending: true);

        // 按序取
        var unitIdList = kvs.Select(x => x.Id).ToList();

        var listMap = (await GetManyAsync(unitIdList)).ToDictionary(x => x.Key, x => x.Value);

        var result = unitIdList.Select(id => listMap[id]).ToList();

        return result;
    }

    public async Task<IEnumerable<KeyValuePair<SessionUnitElement, ContactValue>>> GetFriendsIndexedAsync(long ownerId)
    {
        var entries = await Database.HashGetAllAsync(OwnersIndexedHashKey(ownerId));
        var result = entries
            .Select(x => new KeyValuePair<SessionUnitElement, ContactValue>(SessionUnitElement.Parse(x.Name), JsonSerializer.Deserialize<ContactValue>(x.Value)))
            ;
        return result;
    }

    #endregion

    #region Map / GetMany

    public Task<KeyValuePair<Guid, SessionUnitCacheItem>[]> GetManyAsync(IEnumerable<Guid> unitIds, CancellationToken token = default) => GetManyHashSetAsync<Guid, SessionUnitCacheItem>(unitIds, UnitHashKey, token);

    public async Task<SessionUnitCacheItem> GetAsync(Guid id, CancellationToken token = default) => (await GetManyAsync([id], token)).FirstOrDefault().Value;

    public async Task<KeyValuePair<Guid, SessionUnitCacheItem>[]> GetOrSetManyAsync(IEnumerable<Guid> unitIds, Func<List<Guid>, Task<KeyValuePair<Guid, SessionUnitCacheItem>[]>> func)
    {
        var list = await GetManyAsync(unitIds);

        var nullKeys = list.Where(x => x.Value == null).Select(x => x.Key).ToList();

        if (nullKeys.Count == 0)
        {
            return list;
        }
        var fetchedList = await func(nullKeys);

        var fetchedMap = fetchedList.ToDictionary(x => x.Key, x => x.Value);

        var batch = Database.CreateBatch();

        foreach (var nullKey in nullKeys)
        {
            if (!fetchedMap.TryGetValue(nullKey, out var fetchedItem) || fetchedItem == null)
            {
                continue;
            }
            SetUnit(batch, fetchedItem, refreshExpire: true);
            //var unitKey = UnitKey(nullKey);
            //var entries = MapToHashEntries(fetchedItem);
            //_ = batch.HashSetAsync(unitKey, entries);
            var index = list.FindIndex(x => x.Key == nullKey);
            if (index >= 0)
            {
                list[index] = new KeyValuePair<Guid, SessionUnitCacheItem>(nullKey, fetchedItem);
            }
        }
        batch.Execute();

        return list;
    }

    #endregion

    #region BatchIncrementBadgeAndSetLastMessageAsync (updates owner zset score)

    public async Task BatchIncrementAsync(MessageCacheItem message, List<Guid> reminderIds, List<Guid> followerIds)
    {
        ArgumentNullException.ThrowIfNull(message);

        // Use O(1) ZCARD before coalescing so 32+ concurrent large-group deliveries
        // do not flood Redis with redundant 5,803-member ZREVRANGEBYSCORE payloads.
        var memberCount = await Database.SortedSetLengthAsync(SessionMembersSetKey(message.SessionId));
        if (memberCount == 0)
        {
            await EnsureMembersLoadedAsync(message.SessionId);
            memberCount = await Database.SortedSetLengthAsync(SessionMembersSetKey(message.SessionId));
            if (memberCount == 0)
            {
                await ThrowIfSessionHasActiveDbMembersAsync(message.SessionId);
                Logger.LogWarning("[BatchIncrementAsync] Session {SessionId} has 0 members in DB; skipping MessageId={MessageId}.",
                    message.SessionId, message.Id);
                return;
            }
        }

        // Coalesce concurrent increments for groups of at least 128 members within a short window
        // so bursts of N messages perform 1 Redis pass instead of N * members.Count writes.
        if (memberCount >= LargeGroupCoalesceThreshold)
        {
            await EnqueueLargeGroupIncrementAsync(message, reminderIds ?? [], followerIds ?? []);
            return;
        }

        var members = (await EnsureAndGetRawMembersAsync(message.SessionId)).ToList();
        if (members.Count == 0) return;

        await IncrementCoalescedMembersWithLockAsync([(message, reminderIds ?? [], followerIds ?? [])], members);
    }

    private async Task EnsureMembersLoadedAsync(Guid sessionId)
    {
        var unitManager = LazyServiceProvider.LazyGetService<ISessionUnitManager>();
        if (unitManager != null)
        {
            await unitManager.LoadMembersIfNotExistsAsync(sessionId);
        }
    }

    private async Task<List<KeyValuePair<SessionUnitElement, MemberScore>>> EnsureAndGetRawMembersAsync(Guid sessionId)
    {
        var members = (await GetRawMembersAsync(sessionId)).ToList();
        if (members.Count > 0)
        {
            return members;
        }

        await EnsureMembersLoadedAsync(sessionId);
        members = (await GetRawMembersAsync(sessionId)).ToList();
        if (members.Count == 0)
        {
            await ThrowIfSessionHasActiveDbMembersAsync(sessionId);
            Logger.LogWarning("[BatchIncrementAsync] Session {SessionId} resolved 0 members in DB.", sessionId);
        }
        return members;
    }

    private async Task ThrowIfSessionHasActiveDbMembersAsync(Guid sessionId)
    {
        var repo = LazyServiceProvider.LazyGetService<ISessionUnitRepository>();
        if (repo == null) return;

        var uowManager = LazyServiceProvider.LazyGetService<IUnitOfWorkManager>();
        bool hasDbMembers;
        if (uowManager != null && uowManager.Current == null)
        {
            using var uow = uowManager.Begin(requiresNew: true, isTransactional: false);
            hasDbMembers = await repo.AnyAsync(x => x.SessionId == sessionId && x.Setting.IsEnabled && !x.Setting.IsKilled);
            await uow.CompleteAsync();
        }
        else
        {
            hasDbMembers = await repo.AnyAsync(x => x.SessionId == sessionId && x.Setting.IsEnabled && !x.Setting.IsKilled);
        }

        if (hasDbMembers)
        {
            throw new InvalidOperationException(
                $"Session {sessionId} has active members in SQL Server, but Redis member cache is still empty after reload.");
        }
    }

    private const int IncrementBatchSize = 512;
    private const int LargeGroupCoalesceThreshold = 128;
    private const int LargeGroupCoalesceWindowMs = 100;
    private const int LargeGroupMaxCoalescedMessages = 64;
    private static readonly SemaphoreSlim LargeGroupWrites = new(1, 1);
    private static readonly ConcurrentDictionary<Guid, LargeGroupCoalescer> LargeGroupCoalescers = new();

    private sealed record CoalescedIncrementRequest(
        MessageCacheItem Message,
        List<Guid> ReminderIds,
        List<Guid> FollowerIds,
        TaskCompletionSource Completion);

    private sealed class LargeGroupCoalescer
    {
        public object Sync { get; } = new();
        public List<CoalescedIncrementRequest> Pending { get; } = [];
        public bool Flushing { get; set; }
    }

    private Task EnqueueLargeGroupIncrementAsync(MessageCacheItem message, List<Guid> reminderIds, List<Guid> followerIds)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var coalescer = LargeGroupCoalescers.GetOrAdd(message.SessionId, _ => new LargeGroupCoalescer());
        var startFlusher = false;
        lock (coalescer.Sync)
        {
            coalescer.Pending.Add(new CoalescedIncrementRequest(message, reminderIds, followerIds, tcs));
            if (!coalescer.Flushing)
            {
                coalescer.Flushing = true;
                startFlusher = true;
            }
        }
        if (startFlusher)
        {
            _ = FlushLargeGroupLoopAsync(message.SessionId, coalescer);
        }
        return tcs.Task;
    }

    private async Task FlushLargeGroupLoopAsync(Guid sessionId, LargeGroupCoalescer coalescer)
    {
        while (true)
        {
            await Task.Delay(LargeGroupCoalesceWindowMs).ConfigureAwait(false);
            List<CoalescedIncrementRequest> batch;
            lock (coalescer.Sync)
            {
                if (coalescer.Pending.Count == 0)
                {
                    coalescer.Flushing = false;
                    LargeGroupCoalescers.TryRemove(new KeyValuePair<Guid, LargeGroupCoalescer>(sessionId, coalescer));
                    return;
                }
                var take = Math.Min(coalescer.Pending.Count, LargeGroupMaxCoalescedMessages);
                batch = coalescer.Pending.GetRange(0, take);
                coalescer.Pending.RemoveRange(0, take);
            }

            try
            {
                await LargeGroupWrites.WaitAsync().ConfigureAwait(false);
                try
                {
                    var members = await EnsureAndGetRawMembersAsync(sessionId);
                    if (members.Count > 0)
                    {
                        var items = batch.Select(x => (x.Message, x.ReminderIds, x.FollowerIds)).ToList();
                        await IncrementCoalescedMembersWithLockAsync(items, members);
                    }
                }
                finally
                {
                    LargeGroupWrites.Release();
                }

                foreach (var req in batch)
                {
                    req.Completion.TrySetResult();
                }
            }
            catch (Exception ex)
            {
                foreach (var req in batch)
                {
                    req.Completion.TrySetException(ex);
                }
            }
        }
    }

    private async Task IncrementCoalescedMembersWithLockAsync(
        List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)> items,
        List<KeyValuePair<SessionUnitElement, MemberScore>> members)
    {
        if (items.Count == 0 || members.Count == 0) return;

        var sessionId = items[0].Message.SessionId;
        var distributedLock = LazyServiceProvider.LazyGetService<IAbpDistributedLock>();
        if (distributedLock != null && distributedLock is not NullAbpDistributedLock)
        {
            await using var handle = await distributedLock.TryAcquireAsync($"Chat:BadgeSession:{sessionId}", TimeSpan.FromSeconds(15));
            if (handle == null)
            {
                throw new InvalidOperationException($"Failed to acquire badge increment lock for session {sessionId}.");
            }
            await IncrementCoalescedMembersIdempotentAsync(items, members);
            return;
        }

        await IncrementCoalescedMembersIdempotentAsync(items, members);
    }

    private async Task IncrementCoalescedMembersIdempotentAsync(
        List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)> items,
        List<KeyValuePair<SessionUnitElement, MemberScore>> members)
    {
        var sessionId = items[0].Message.SessionId;
        var uniqueItems = items
            .GroupBy(x => x.Message.Id)
            .Select(g => g.First())
            .ToList();

        var doneKeys = uniqueItems.Select(x => BadgeDoneKey(sessionId, x.Message.Id)).ToArray();
        var doneFlags = await Database.StringGetAsync(doneKeys);

        var pendingItems = new List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)>(uniqueItems.Count);
        for (var i = 0; i < uniqueItems.Count; i++)
        {
            if (!doneFlags[i].HasValue)
            {
                pendingItems.Add(uniqueItems[i]);
            }
        }

        if (pendingItems.Count == 0)
        {
            Logger.LogDebug("[BatchIncrementAsync] All {Count} message(s) already applied for SessionId={SessionId}; skipping duplicate.",
                uniqueItems.Count, sessionId);
            return;
        }

        // Check whether any pending message has partial chunks from an interrupted previous attempt.
        var chunkCheckBatch = Database.CreateBatch();
        var chunkTasks = pendingItems
            .Select(x => chunkCheckBatch.HashGetAllAsync(BadgeChunkKey(sessionId, x.Message.Id)))
            .ToArray();
        chunkCheckBatch.Execute();
        var chunkResults = await Task.WhenAll(chunkTasks);

        var resumeItems = new List<((MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds) Item, HashSet<int> CompletedChunks)>();
        var freshItems = new List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)>();
        for (var i = 0; i < pendingItems.Count; i++)
        {
            var entries = chunkResults[i];
            if (entries.Length > 0)
            {
                var completed = new HashSet<int>();
                foreach (var entry in entries)
                {
                    if (int.TryParse(entry.Name.ToString(), out var chunkIdx))
                    {
                        completed.Add(chunkIdx);
                    }
                }
                resumeItems.Add((pendingItems[i], completed));
            }
            else
            {
                freshItems.Add(pendingItems[i]);
            }
        }

        foreach (var (item, completedChunks) in resumeItems)
        {
            await IncrementCoalescedMembersAsync([item], members, completedChunks);
            await MarkBadgeDoneAsync(sessionId, [item.Message.Id]);
        }

        if (freshItems.Count > 0)
        {
            await IncrementCoalescedMembersAsync(freshItems, members, null);
            await MarkBadgeDoneAsync(sessionId, freshItems.Select(x => x.Message.Id).ToList());
        }
    }

    private async Task MarkBadgeDoneAsync(Guid sessionId, List<long> messageIds)
    {
        if (messageIds.Count == 0) return;
        var batch = Database.CreateBatch();
        var tasks = new List<Task>(messageIds.Count * 2);
        foreach (var msgId in messageIds)
        {
            tasks.Add(batch.StringSetAsync(BadgeDoneKey(sessionId, msgId), "1", BadgeIdempotencyTtl));
            tasks.Add(batch.KeyDeleteAsync(BadgeChunkKey(sessionId, msgId)));
        }
        batch.Execute();
        await Task.WhenAll(tasks);
    }

    private async Task IncrementCoalescedMembersAsync(
        List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)> items,
        List<KeyValuePair<SessionUnitElement, MemberScore>> members,
        HashSet<int> completedChunks = null)
    {
        if (items.Count == 0) return;

        var stopwatch = Stopwatch.StartNew();
        var latestMessage = items
            .Select(x => x.Message)
            .OrderByDescending(m => m.Id)
            .ThenByDescending(m => m.SessionSeq)
            .First();
        var sessionId = latestMessage.SessionId;
        var lastMessageId = latestMessage.Id;

        var totalPublic = 0;
        var totalPrivate = 0;
        var totalRemindAll = 0;
        var senderPublicCounts = new Dictionary<Guid, int>();
        var senderPrivateCounts = new Dictionary<Guid, int>();
        var senderRemindAllCounts = new Dictionary<Guid, int>();
        var latestSentByUnit = new Dictionary<Guid, MessageCacheItem>();
        var remindMeCounts = new Dictionary<Guid, int>();
        var followerCounts = new Dictionary<Guid, int>();

        foreach (var (msg, reminderIds, followerIds) in items)
        {
            if (msg.IsPrivate) totalPrivate++; else totalPublic++;
            if (msg.IsRemindAll) totalRemindAll++;

            var senderId = msg.SenderSessionUnitId;
            if (senderId.HasValue)
            {
                var sid = senderId.Value;
                if (msg.IsPrivate)
                    senderPrivateCounts[sid] = senderPrivateCounts.GetValueOrDefault(sid) + 1;
                else
                    senderPublicCounts[sid] = senderPublicCounts.GetValueOrDefault(sid) + 1;

                if (msg.IsRemindAll)
                    senderRemindAllCounts[sid] = senderRemindAllCounts.GetValueOrDefault(sid) + 1;

                if (!latestSentByUnit.TryGetValue(sid, out var prev) || msg.Id > prev.Id)
                    latestSentByUnit[sid] = msg;
            }

            if (reminderIds != null)
            {
                foreach (var uid in reminderIds.Distinct())
                {
                    if (!senderId.HasValue || uid != senderId.Value)
                        remindMeCounts[uid] = remindMeCounts.GetValueOrDefault(uid) + 1;
                }
            }

            if (followerIds != null)
            {
                foreach (var uid in followerIds.Distinct())
                {
                    if (!senderId.HasValue || uid != senderId.Value)
                        followerCounts[uid] = followerCounts.GetValueOrDefault(uid) + 1;
                }
            }
        }

        var memberMaps = await BatchGetMembersMapAsync(sessionId, MemberLoad.Immersed | MemberLoad.Creator | MemberLoad.Pinned | MemberLoad.Box);
        var immersedMap = memberMaps.Immersed;
        var creatorMap = memberMaps.Creator;
        var pinnedMap = memberMaps.Pinned;
        var boxMap = memberMaps.Box;

        Logger.LogInformation(
            "[{method}], sessionId:{sessionId}, lastMessageId:{lastMessageId}, coalesced:{coalesced}, count:{count},Elapsed:{ms}ms",
            nameof(GetMembersAsync),
            sessionId,
            lastMessageId,
            items.Count,
            members.Count,
            stopwatch.ElapsedMilliseconds);

        stopwatch.Restart();

        var batch = Database.CreateTransaction();
        var queued = 0;
        var chunkIndex = 0;
        var skippingChunk = completedChunks != null && completedChunks.Contains(0);
        var ticks = new DateTimeOffset(latestMessage.CreationTime).ToUnixTimeMilliseconds();
        foreach (var item in members)
        {
            if (queued == IncrementBatchSize)
            {
                if (!skippingChunk)
                {
                    await CommitChunkTransactionAsync(batch, sessionId, items, chunkIndex);
                }
                batch = Database.CreateTransaction();
                queued = 0;
                chunkIndex++;
                skippingChunk = completedChunks != null && completedChunks.Contains(chunkIndex);
            }
            queued++;
            if (skippingChunk)
            {
                continue;
            }
            var element = item.Key;
            var unitId = element.SessionUnitId;
            var ownerId = element.OwnerId;
            var unitKey = UnitHashKey(unitId);

            var ownerStatisticSetKey = OwnerStatisticHashKey(ownerId);
            var isImmersed = immersedMap.TryGetValue(element, out bool immersed) && immersed;
            var isCreator = creatorMap.TryGetValue(element, out bool creator) && creator;
            var sorting = pinnedMap.TryGetValue(element, out var _sorting) ? _sorting : 0;

            var hasBox = boxMap.TryGetValue(element, out var boxId);
            RedisKey? ownerBoxFriendsSetKey = hasBox
                ? OwnerBoxFriendsSetKey(ownerId, boxId)
                : (RedisKey?)null;

            SetLastMessageState(
                batch,
                unitKey,
                OwnerFriendsSetKey(ownerId),
                DirtySetKey(),
                ownerBoxFriendsSetKey,
                element,
                lastMessageId,
                latestMessage.SessionSeq,
                ticks,
                sorting);

            Expire(batch, OwnerFriendsSetKey(ownerId), CacheExpire);
            if (ownerBoxFriendsSetKey.HasValue)
            {
                Expire(batch, ownerBoxFriendsSetKey.Value, CacheExpire);
            }

            if (latestSentByUnit.TryGetValue(unitId, out var lastSent))
            {
                _ = batch.ScriptEvaluateAsync(SetLastSendScript, [unitKey],
                    [lastSent.SessionSeq, F_LastSendMessageId, lastSent.Id, F_LastSendTime, lastSent.CreationTime.ToRedisValue()]);
            }

            var publicDelta = totalPublic - senderPublicCounts.GetValueOrDefault(unitId);
            var privateDelta = totalPrivate - senderPrivateCounts.GetValueOrDefault(unitId);
            var totalDelta = publicDelta + privateDelta;
            if (totalDelta <= 0)
            {
                continue;
            }

            // 消息盒子 boxId 角标累加用途：
            // 仅对非免打扰会话累加盒子角标，保证未读数与已读扣减时的逻辑对称，避免免打扰消息污染盒子红点总数
            if (hasBox && !isImmersed)
            {
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerBoxBadgeZsetKey(ownerId), boxId.ToString(), totalDelta);
            }

            // 分类角标 (StatisticMap: 单聊/群聊/服务号/机器人等 Tab 对应的未读数) 累加用途：
            // 1. 严格限制仅在非免打扰 (!isImmersed) 时累加，确保分类未读与全局未读总数一致，杜绝免打扰群产生无法扣减的残留角标；
            // 2. Field 统一使用 element.DestinationObjectType 与已读扣减严格对齐，避免因枚举映射差异导致增减错位。
            if (!isImmersed && element.DestinationObjectType.HasValue)
            {
                HashIncrementIfExist(batch, StatisticMapHashKey(ownerId), element.DestinationObjectType.Value.ToString(), totalDelta);
            }

            // badge
            if (publicDelta > 0)
                _ = batch.HashIncrementAsync(unitKey, F_PublicBadge, publicDelta);
            if (privateDelta > 0)
                _ = batch.HashIncrementAsync(unitKey, F_PrivateBadge, privateDelta);

            // setTopping/pinned
            if (sorting > 0)
            {
                HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_Pinned, totalDelta);
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerPinnedBadgeSetKey(ownerId), element, totalDelta);
            }

            //创建人
            if (isCreator)
            {
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerCreatorSetKey(ownerId), element, totalDelta);
            }

            // 静默方式 IsImmersed
            if (isImmersed)
            {
                HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_Immersed, totalDelta);
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerImmersedSetKey(ownerId), element, totalDelta);
            }
            else
            {
                if (publicDelta > 0)
                    HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_Public, publicDelta);
                if (privateDelta > 0)
                    HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_Private, privateDelta);
                //HasBadge
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerHasBadgeSetKey(ownerId), element, totalDelta);
            }

            //remindAllCount
            var remindAllDelta = totalRemindAll - senderRemindAllCounts.GetValueOrDefault(unitId);
            if (remindAllDelta > 0)
            {
                _ = batch.HashIncrementAsync(unitKey, F_RemindAllCount, remindAllDelta);
                HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_RemindAll, remindAllDelta);
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerRemindAllSetKey(ownerId), element, remindAllDelta);
            }
            //remindMeCount
            if (remindMeCounts.TryGetValue(unitId, out var remindMeDelta) && remindMeDelta > 0)
            {
                _ = batch.HashIncrementAsync(unitKey, F_RemindMeCount, remindMeDelta);
                HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_RemindMe, remindMeDelta);
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerRemindMeSetKey(ownerId), element, remindMeDelta);
            }
            // followingCount
            if (followerCounts.TryGetValue(unitId, out var followerDelta) && followerDelta > 0)
            {
                _ = batch.HashIncrementAsync(unitKey, F_FollowingCount, followerDelta);
                HashIncrementIfExist(batch, ownerStatisticSetKey, F_Total_Following, followerDelta);
                ZsetIncrementIfGuardKeyExist(batch, ownerStatisticSetKey, OwnerFollowingSetKey(ownerId), element, followerDelta);
            }


        }
        // SessionMembers
        if (!skippingChunk)
        {
            Expire(batch, SessionMembersSetKey(sessionId), CacheExpire);
            await CommitChunkTransactionAsync(batch, sessionId, items, chunkIndex);
        }

        async Task CommitChunkTransactionAsync(
            ITransaction tran,
            Guid targetSessionId,
            List<(MessageCacheItem Message, List<Guid> ReminderIds, List<Guid> FollowerIds)> chunkItems,
            int idx)
        {
            // Bind chunk precondition + checkpoint into the same Redis MULTI/EXEC transaction
            // so increments and chunk progress commit atomically per chunk.
            tran.AddCondition(Condition.HashNotExists(BadgeChunkKey(targetSessionId, chunkItems[0].Message.Id), idx));
            foreach (var ci in chunkItems)
            {
                var ck = BadgeChunkKey(targetSessionId, ci.Message.Id);
                _ = tran.HashSetAsync(ck, idx, 1);
                if (idx == 0)
                {
                    _ = tran.KeyExpireAsync(ck, BadgeIdempotencyTtl);
                }
            }
            var committed = await tran.ExecuteAsync();
            if (!committed)
            {
                Logger.LogDebug("[BatchIncrementAsync] Chunk {ChunkIndex} skipped atomically (already committed) for SessionId={SessionId}.",
                    idx, targetSessionId);
            }
        }

        Logger.LogInformation("[{method}] executed, lastMessageId:{lastMessageId}, coalesced:{coalesced}, Elapsed:{Elapsed}ms",
            nameof(BatchIncrementAsync),
            lastMessageId,
            items.Count,
            stopwatch.ElapsedMilliseconds);
    }

    private static SessionUnitStatistic MapToStatistic(HashEntry[] entries)
    {
        return RedisMapper.ToObject<SessionUnitStatistic>(entries);

    }

    public virtual async Task<SessionUnitStatistic> GetStatisticAsync(long ownerId)
    {
        var entries = await Database.HashGetAllAsync(OwnerStatisticHashKey(ownerId));
        return MapToStatistic(entries);
    }

    public virtual async Task<bool> RemoveStatisticAsync(long ownerId)
    {
        return await Database.KeyDeleteAsync(OwnerStatisticHashKey(ownerId));
    }

    public virtual async Task<Dictionary<ChatObjectTypeEnums, long>> GetRawBadgeMapAsync(long ownerId)
    {
        var entries = await Database.HashGetAllAsync(StatisticMapHashKey(ownerId));
        var result = entries.ToDictionary(
            x => x.Name.ToEnum<ChatObjectTypeEnums>(),
            x => x.Value.ToLong());

        return result;
    }

    public async Task<Dictionary<ChatObjectTypeEnums, long>> GetBadgeMapAsync(long ownerId)
    {
        var raw = await GetRawBadgeMapAsync(ownerId);
        // 补齐所有枚举
        foreach (var type in Enum.GetValues<ChatObjectTypeEnums>())
        {
            raw.TryAdd(type, 0);
        }
        return raw;
    }

    public async Task<List<SessionUnitOwnerOverviewInfo>> GetOwnerBadgeAsync(List<long> ownerIds)
    {
        if (ownerIds == null || ownerIds.Count == 0)
            return [];

        var batch = Database.CreateBatch();

        // ownerId -> 好友数量 (type -> count)
        var countTaskMap =
            new Dictionary<long, Dictionary<ChatObjectTypeEnums, Task<long>>>();

        // ownerId -> 角标 Hash
        var badgeHashTaskMap =
            new Dictionary<long, Task<HashEntry[]>>();

        // ownerId -> 统计 Hash（如果你还有别的统计）
        var statisticTaskMap =
            new Dictionary<long, Task<HashEntry[]>>();

        foreach (var ownerId in ownerIds)
        {
            // 角标统计（Hash：ChatObjectTypeEnums -> badgeCount）
            badgeHashTaskMap[ownerId] =
                batch.HashGetAllAsync(StatisticMapHashKey(ownerId));

            // 其他统计（如果和角标是同一个 Hash，可删掉这一份）
            statisticTaskMap[ownerId] =
                batch.HashGetAllAsync(OwnerStatisticHashKey(ownerId));

            var typeCountMap =
                new Dictionary<ChatObjectTypeEnums, Task<long>>();

            foreach (var type in Enum.GetValues<ChatObjectTypeEnums>())
            {
                // 好友 / 会话数量（ZSET）
                typeCountMap[type] =
                    batch.SortedSetLengthAsync(
                        OwnerFriendsMapZsetKey(ownerId, type));
            }

            countTaskMap[ownerId] = typeCountMap;
        }
        // 一次性执行 Redis Batch
        batch.Execute();

        await Task.WhenAll(
            badgeHashTaskMap.Values.Cast<Task>()
                .Concat(statisticTaskMap.Values.Cast<Task>())
                .Concat(countTaskMap.Values.SelectMany(x => x.Values).Cast<Task>())
        );
        // 组装结果
        var result = new List<SessionUnitOwnerOverviewInfo>(ownerIds.Count);

        foreach (var ownerId in ownerIds)
        {
            // ---- 角标 ----
            var badgeEntries = await badgeHashTaskMap[ownerId];

            var badgeDict = badgeEntries.ToDictionary(
                x => x.Name.ToEnum<ChatObjectTypeEnums>(),
                x => x.Value.ToLong()
            );

            // ---- 统计 ----
            var statisticEntries = await statisticTaskMap[ownerId];
            var statistic = statisticEntries.Length == 0
                ? null
                : MapToStatistic(statisticEntries); // 你现有的映射方式

            // ---- Types ----
            var types = new List<SessionUnitStatInfo>();

            long totalFriendsCount = 0;

            foreach (var type in Enum.GetValues<ChatObjectTypeEnums>())
            {
                badgeDict.TryGetValue(type, out var badge);
                var typedCount = await countTaskMap[ownerId][type];
                totalFriendsCount += typedCount;
                types.Add(new SessionUnitStatInfo
                {
                    Id = type.ToString(),
                    Name = type.GetDescription(),
                    Count = typedCount,
                    Badge = badge
                });
            }

            result.Add(new SessionUnitOwnerOverviewInfo
            {
                OwnerId = ownerId,
                TotalUnreadCount = statistic?.PublicBadge ?? 0,
                TotalFriendsCount = totalFriendsCount,
                Stat = statistic,
                Types = types,
                Boxes = [] // 你如果后面有 Box 逻辑，从这里补
            });
        }

        return result;
    }

    #endregion

    #region Remove / Set / Misc

    private void UpdateUnit(IBatch batch, SessionUnitCacheItem unit, SessionUnitCounterInfo counter)
    {
        unit.PublicBadge = counter.PublicBadge;
        unit.PrivateBadge = counter.PrivateBadge;
        unit.RemindAllCount = counter.RemindAllCount;
        unit.RemindMeCount = counter.RemindMeCount;
        unit.FollowingCount = counter.FollowingCount;
        unit.CounterVersion = counter.CounterVersion ?? unit.CounterVersion;
        unit.ReadMessageId = counter.ReadMessageId ?? unit.ReadMessageId;

        SetUnit(batch, unit, refreshExpire: true);

        var element = GetElement(unit);

        ZsetUpdateIfExistsAsync(batch, OwnerFollowingSetKey(unit.OwnerId), element, counter.FollowingCount);
        ZsetUpdateIfExistsAsync(batch, OwnerRemindAllSetKey(unit.OwnerId), element, counter.RemindAllCount, removeWhenZero: true);
        ZsetUpdateIfExistsAsync(batch, OwnerRemindMeSetKey(unit.OwnerId), element, counter.RemindMeCount, removeWhenZero: true);
        ZsetUpdateIfExistsAsync(batch, OwnerImmersedSetKey(unit.OwnerId), element, counter.PublicBadge);
        ZsetUpdateIfExistsAsync(batch, OwnerPinnedBadgeSetKey(unit.OwnerId), element, counter.PublicBadge);
        ZsetUpdateIfExistsAsync(batch, OwnerCreatorSetKey(unit.OwnerId), element, counter.PublicBadge);
        ZsetUpdateIfExistsAsync(batch, OwnerHasBadgeSetKey(unit.OwnerId), element, counter.PublicBadge, removeWhenZero: true);
    }

    public async Task<SessionUnitCacheItem> UpdateCounterAsync(SessionUnitCounterInfo counter, Func<Guid, Task<SessionUnitCacheItem>> fetchTask)
    {
        var unit = await GetAsync(counter.Id);
        if (unit?.CounterVersion > counter.CounterVersion) return unit;

        var batch = Database.CreateBatch();

        if (unit == null)
        {
            unit = await fetchTask(counter.Id);
            // 加载缓存项
            UpdateUnit(batch, unit, counter);
            Logger.LogInformation("[{method}] 还未缓存，直接写入缓存:{counter}", nameof(UpdateCounterAsync), counter);
            batch.Execute();
            return unit;
        }

        // -----------------------------
        // 2. 先读旧值（只读）
        // -----------------------------

        var publicBadge = unit.PublicBadge;
        var privateBadge = unit.PrivateBadge;
        var remindMeCount = unit.RemindMeCount;
        var remindAllCount = unit.RemindAllCount;
        var followingCount = unit.FollowingCount;

        //静默方式
        var immersed = unit.IsImmersed;

        // 3. 写入新值（只写）
        // -----------------------------

        UpdateUnit(batch, unit, counter);
        Logger.LogInformation("[{method}] 已缓存，直接更新缓存:{counter}", nameof(UpdateCounterAsync), counter);

        if (!immersed)
        {
            // 分类角标扣减用途：
            // 当会话已读时，扣减该聊天对象分类（如群聊、单聊）名下的未读计数（仅对非免打扰会话扣减，保证与新消息累加对称闭环）
            HashIncrementIfExist(batch, StatisticMapHashKey(unit.OwnerId), unit.DestinationObjectType.ToString(), -publicBadge);
        }

        // 减量更新 Owner 总角标（key 必须已存在才更新）
        var ownerStatisticSetKey = OwnerStatisticHashKey(counter.OwnerId);

        void DecrementStatisticAsync(string field, int val)
        {
            if (val > 0)
            {
                Logger.LogInformation($"ownerId:{counter.OwnerId},需要减量 [{field}]:{val}");
                HashIncrementIfExist(batch, ownerStatisticSetKey, field, -val);
            }
        }

        DecrementStatisticAsync(immersed ? F_Total_Immersed : F_Total_Public, publicBadge);

        DecrementStatisticAsync(F_Total_Pinned, publicBadge);
        // 私聊消息未读数扣减用途：修复笔误，正确传入 privateBadge 而非 publicBadge
        DecrementStatisticAsync(F_Total_Private, privateBadge);
        DecrementStatisticAsync(F_Total_RemindMe, remindMeCount);
        DecrementStatisticAsync(F_Total_RemindAll, remindAllCount);
        DecrementStatisticAsync(F_Total_Following, followingCount);

        // 会话盒子角标扣减用途：
        // 仅对非免打扰会话扣减所属盒子未读数，避免免打扰会话已读时错误扣减其他正常会话贡献的红点
        if (unit.BoxId.HasValue && !immersed)
        {
            _ = ZsetDecrementIfExistsAndClampZeroAsync(batch, OwnerBoxBadgeZsetKey(unit.OwnerId), unit.BoxId.ToString(), publicBadge, removeWhenZero: false);
        }

        batch.Execute();

        return unit;
    }

    public async Task SetPinningAsync(Guid sessionId, Guid unitId, long ownerId, long sorting, double? ticks = null)
    {
        var unit = await GetAsync(unitId);
        if (unit == null)
        {
            Logger.LogWarning("Skip pinning cache update because unit {UnitId} is not cached", unitId);
            return;
        }

        var ownerFriendsSetKey = OwnerFriendsSetKey(ownerId);
        var ownerPinnedBadgeSetKey = OwnerPinnedBadgeSetKey(ownerId);
        var sessionPinnedSortingHashKey = SessionPinnedSortingHashKey(sessionId);
        var element = GetElement(unit);
        var keys = unit.BoxId.HasValue
            ? new RedisKey[]
            {
                UnitHashKey(unitId), ownerFriendsSetKey, ownerPinnedBadgeSetKey,
                sessionPinnedSortingHashKey, OwnerBoxFriendsSetKey(ownerId, unit.BoxId.Value)
            }
            : new RedisKey[]
            {
                UnitHashKey(unitId), ownerFriendsSetKey, ownerPinnedBadgeSetKey,
                sessionPinnedSortingHashKey
            };

        // Read the current owner score and rewrite all affected indexes in one
        // Redis operation. This prevents a concurrent message update from
        // restoring a stale tick while pinning or unpinning the session.
        var ticksValue = ticks.GetValueOrDefault(0);
        var updated = await Database.ScriptEvaluateAsync(
            SetPinningScript,
            keys,
            [element, F_Sorting, sorting, FriendScore.Multiplier, unit.PublicBadge, ticksValue, F_Ticks]);

        if ((int)updated == 0)
        {
            return;
        }

        var batch = Database.CreateBatch();
        Expire(batch, ownerFriendsSetKey, CacheExpire);
        if (unit.BoxId.HasValue)
        {
            Expire(batch, OwnerBoxFriendsSetKey(ownerId, unit.BoxId.Value), CacheExpire);
        }
        if (sorting > 0)
        {
            Expire(batch, ownerPinnedBadgeSetKey, CacheExpire);
            Expire(batch, sessionPinnedSortingHashKey, CacheExpire);
        }
        batch.Execute();
    }

    public async Task SetPinningManyAsync(IEnumerable<(Guid SessionId, Guid UnitId, long OwnerId, long Sorting, double Ticks)> items)
    {
        var list = items.ToList();
        if (list.Count == 0) return;

        var units = await GetManyAsync(list.Select(x => x.UnitId).ToList());
        var unitMap = units.Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value);

        var batch = Database.CreateBatch();
        var tasks = new List<Task>();

        foreach (var item in list)
        {
            if (!unitMap.TryGetValue(item.UnitId, out var unit) || unit == null) continue;

            var ownerFriendsSetKey = OwnerFriendsSetKey(item.OwnerId);
            var ownerPinnedBadgeSetKey = OwnerPinnedBadgeSetKey(item.OwnerId);
            var sessionPinnedSortingHashKey = SessionPinnedSortingHashKey(item.SessionId);
            var element = GetElement(unit);
            var keys = unit.BoxId.HasValue
                ? new RedisKey[]
                {
                    UnitHashKey(item.UnitId), ownerFriendsSetKey, ownerPinnedBadgeSetKey,
                    sessionPinnedSortingHashKey, OwnerBoxFriendsSetKey(item.OwnerId, unit.BoxId.Value)
                }
                : new RedisKey[]
                {
                    UnitHashKey(item.UnitId), ownerFriendsSetKey, ownerPinnedBadgeSetKey,
                    sessionPinnedSortingHashKey
                };

            tasks.Add(batch.ScriptEvaluateAsync(
                SetPinningScript,
                keys,
                [element, F_Sorting, item.Sorting, FriendScore.Multiplier, unit.PublicBadge, item.Ticks, F_Ticks]));

            Expire(batch, ownerFriendsSetKey, CacheExpire);
            if (unit.BoxId.HasValue)
            {
                Expire(batch, OwnerBoxFriendsSetKey(item.OwnerId, unit.BoxId.Value), CacheExpire);
            }
            if (item.Sorting > 0)
            {
                Expire(batch, ownerPinnedBadgeSetKey, CacheExpire);
                Expire(batch, sessionPinnedSortingHashKey, CacheExpire);
            }
        }

        batch.Execute();
        await Task.WhenAll(tasks);
    }

    public async Task<List<FriendModel>> GetChangedFriendsAsync(
        long ownerId,
        double? minTicks,
        double? maxTicks,
        Guid? cursorId,
        int take,
        int skip = 0,
        Func<FriendModel, bool> filter = null,
        CancellationToken cancellationToken = default)
    {
        var key = OwnerFriendsSetKey(ownerId);
        var multiplier = FriendScore.Multiplier;
        var baseMinTicks = minTicks.GetValueOrDefault(0);

        var candidates = new List<FriendModel>();

        // 1. 段 1：非置顶 (Score 等于 Ticks，Score 区间落在 [baseMinTicks, multiplier))
        var unpinnedTake = filter == null ? skip + take + 100 : 500;
        var unpinnedOffset = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var unpinnedEntries = await Database.SortedSetRangeByScoreWithScoresAsync(
                key,
                start: baseMinTicks,
                stop: multiplier,
                exclude: Exclude.Stop,
                skip: unpinnedOffset,
                take: unpinnedTake
            );

            foreach (var entry in unpinnedEntries)
            {
                var element = SessionUnitElement.Parse(entry.Element);
                var friend = new FriendModel
                {
                    Id = element.SessionUnitId,
                    OwnerId = element.OwnerId,
                    OwnerObjectType = element.OwnerObjectType,
                    DestinationId = element.DestinationId,
                    DestinationObjectType = element.DestinationObjectType,
                    SessionId = element.SessionId,
                    Sorting = 0,
                    Ticks = entry.Score,
                    Score = entry.Score
                };

                if (IsFriendMatch(friend, minTicks, maxTicks, cursorId, filter))
                {
                    candidates.Add(friend);
                }
            }

            if (unpinnedEntries.Length < unpinnedTake || (filter == null && candidates.Count >= skip + take + 1))
            {
                break;
            }

            unpinnedOffset += unpinnedTake;
        }

        // 2. 段 2：置顶会话 (Score >= multiplier，置顶总数受限，通常 <= 30 条)
        cancellationToken.ThrowIfCancellationRequested();
        var pinnedEntries = await Database.SortedSetRangeByScoreWithScoresAsync(
            key,
            start: multiplier,
            stop: double.PositiveInfinity,
            exclude: Exclude.None
        );

        foreach (var entry in pinnedEntries)
        {
            var element = SessionUnitElement.Parse(entry.Element);
            var score = new FriendScore(entry.Score);
            var friend = new FriendModel
            {
                Id = element.SessionUnitId,
                OwnerId = element.OwnerId,
                OwnerObjectType = element.OwnerObjectType,
                DestinationId = element.DestinationId,
                DestinationObjectType = element.DestinationObjectType,
                SessionId = element.SessionId,
                Sorting = score.Sorting,
                Ticks = score.Ticks,
                Score = entry.Score
            };

            if (IsFriendMatch(friend, minTicks, maxTicks, cursorId, filter))
            {
                candidates.Add(friend);
            }
        }

        // 3. 将两段过滤出的增量变更项归并排序，完成分页返回
        return candidates
            .OrderBy(x => x.Ticks)
            .ThenBy(x => x.Id.ToString(), StringComparer.Ordinal)
            .Skip(skip)
            .Take(take)
            .ToList();
    }

    private static bool IsFriendMatch(
        FriendModel friend,
        double? minTicks,
        double? maxTicks,
        Guid? cursorId,
        Func<FriendModel, bool> filter)
    {
        if (minTicks.HasValue)
        {
            if (friend.Ticks < minTicks.Value) return false;
            if (friend.Ticks == minTicks.Value)
            {
                if (!cursorId.HasValue || StringComparer.Ordinal.Compare(friend.Id.ToString(), cursorId.Value.ToString()) <= 0)
                {
                    return false;
                }
            }
        }

        if (maxTicks.HasValue && friend.Ticks >= maxTicks.Value) return false;
        return filter == null || filter(friend);
    }

    public async Task ChangeImmersedAsync(Guid unitId, bool isImmersed)
    {

        var unit = await GetAsync(unitId);

        if (unit == null)
        {
            Logger.LogWarning("unit is null,unitId:{unitId}", unitId);
            return;
        }

        if (unit.IsImmersed == isImmersed)
        {
            Logger.LogWarning("Unchanged unitId:{unitId},isImmersed={isImmersed}", unitId, isImmersed);
            return;
        }

        var tran = Database.CreateTransaction();

        if (unit.PublicBadge > 0)
        {
            var ownerStatisticSetKey = OwnerStatisticHashKey(unit.OwnerId);
            var publicDelta = isImmersed ? -unit.PublicBadge : unit.PublicBadge;
            var immersedDelta = -publicDelta;

            //_ = tran.HashIncrementAsync(ownerStatisticSetKey, F_Total_Public, publicDelta);
            //_ = tran.HashIncrementAsync(ownerStatisticSetKey, F_Total_Immersed, immersedDelta);
            //_ = tran.ScriptEvaluateAsync(IncrementIfExistsScript, [ownerStatisticSetKey], [F_Total_Public, publicDelta]);
            //_ = tran.ScriptEvaluateAsync(IncrementIfExistsScript, [ownerStatisticSetKey], [F_Total_Immersed, immersedDelta]);

            HashIncrementIfExist(tran, ownerStatisticSetKey, F_Total_Public, publicDelta);
            HashIncrementIfExist(tran, ownerStatisticSetKey, F_Total_Immersed, immersedDelta);

            // box
            if (unit.BoxId.HasValue)
            {
                _ = ZsetIncrementIfExistsAndClampZeroAsync(tran, OwnerBoxBadgeZsetKey(unit.OwnerId), unit.BoxId.ToString(), publicDelta);
            }

            //destinations
            //_ = tran.ScriptEvaluateAsync(IncrementIfExistsScript, [StatisticTypedSetKey(unit.OwnerId)], [unit.DestinationObjectType.ToString(), publicDelta]);
            HashIncrementIfExist(tran, StatisticMapHashKey(unit.OwnerId), unit.DestinationObjectType.ToString(), publicDelta);
        }
        else
        {
            Logger.LogWarning("PublicBadge: 0 ,unitId:{unitId}", unitId);
        }

        _ = tran.HashSetAsync(UnitHashKey(unitId), F_Immersed, isImmersed);

        var element = GetElement(unit);

        //HasBadge
        _ = ZsetUpdateIfExistsAsync(tran, OwnerHasBadgeSetKey(unit.OwnerId), element, isImmersed ? 0 : unit.PublicBadge, removeWhenZero: true);

        var ownerImmersedSetKey = OwnerImmersedSetKey(unit.OwnerId);
        var sessionImmersedHashKey = SessionImmersedHashKey(unit.SessionId!.Value);
        if (isImmersed)
        {
            _ = tran.SortedSetAddAsync(ownerImmersedSetKey, element, unit.PublicBadge);
            _ = tran.KeyExpireAsync(ownerImmersedSetKey, CacheExpire);

            _ = tran.HashSetAsync(sessionImmersedHashKey, element, unit.PublicBadge);
            _ = tran.KeyExpireAsync(sessionImmersedHashKey, CacheExpire);
        }
        else
        {
            _ = tran.SortedSetRemoveAsync(ownerImmersedSetKey, element);
            _ = tran.HashDeleteAsync(sessionImmersedHashKey, element);
        }

        var committed = await tran.ExecuteAsync();

        if (!committed)
        {
            Logger.LogWarning("Redis transaction failed, unitId:{unitId}", unitId);
            return;
        }

        unit.IsImmersed = isImmersed;
    }

    public async Task ChangeBoxAsync(Guid unitId, Guid? boxId)
    {
        var unit = await GetAsync(unitId);

        if (unit == null)
        {
            Logger.LogWarning("unit is null,unitId:{unitId}", unitId);
            return;
        }

        if (unit.BoxId == boxId)
        {
            Logger.LogWarning("Unchanged boxId:{boxId}", boxId);
            return;
        }
        var ownerId = unit.OwnerId;

        var ownerBoxBadgeKey = OwnerBoxBadgeZsetKey(ownerId);
        var element = GetElement(unit);
        var score = GetFriendScore(unit.Sorting, unit.Ticks);
        var isImmersed = unit.IsImmersed;

        var tran = Database.CreateTransaction(ownerId);

        // old boxId
        if (unit.BoxId.HasValue)
        {
            var oldOwnerBoxFriendsSetKey = OwnerBoxFriendsSetKey(ownerId, unit.BoxId.Value);
            _ = tran.SortedSetRemoveAsync(oldOwnerBoxFriendsSetKey, element);
            if (!isImmersed && unit.PublicBadge > 0)
            {
                _ = ZsetIncrementIfExistsAndClampZeroAsync(tran, ownerBoxBadgeKey, unit.BoxId.ToString(), -unit.PublicBadge);
            }
        }

        // new boxId
        if (boxId.HasValue)
        {
            var newOwnerBoxFriendsSetKey = OwnerBoxFriendsSetKey(ownerId, boxId.Value);
            _ = tran.SortedSetAddAsync(newOwnerBoxFriendsSetKey, element, score);
            if (!isImmersed && unit.PublicBadge > 0)
            {
                _ = tran.SortedSetIncrementAsync(ownerBoxBadgeKey, boxId.ToString(), unit.PublicBadge);
            }
        }

        // session box
        if (unit.SessionId.HasValue)
        {
            if (boxId.HasValue)
            {
                _ = tran.HashSetAsync(SessionBoxHashKey(unit.SessionId.Value), element, boxId.ToString());
            }
            else
            {
                _ = tran.HashDeleteAsync(SessionBoxHashKey(unit.SessionId.Value), element);
            }
        }

        // unit
        _ = tran.HashSetAsync(UnitHashKey(unitId), F_BoxId, boxId.ToString());

        var committed = await tran.ExecuteAsync();

        if (!committed)
        {
            Logger.LogWarning("Redis transaction failed, unitId:{unitId}", unitId);
            return;
        }

        unit.BoxId = boxId;
    }

    public async Task UnfollowAsync(long ownerId, List<Guid> unitIdList)
    {
        var tran = Database.CreateTransaction();

        foreach (var unitId in unitIdList)
        {
            _ = tran.SortedSetRemoveAsync(OwnerFollowingSetKey(ownerId), unitId.ToString());
        }
        var committed = await tran.ExecuteAsync();

        if (!committed)
        {
            Logger.LogWarning("Redis transaction failed, ownerId:{ownerId}, unitIdList:{unitIdList}",
                ownerId,
                unitIdList.JoinAsString(","));
            return;
        }
    }

    public async Task FollowAsync(long ownerId, List<Guid> unitIdList)
    {
        var tran = Database.CreateTransaction();

        //foreach (var unitId in unitIdList)
        //{
        //    _ = tran.SortedSetRemoveAsync(OwnerFollowingSetKey(ownerId), unitId.ToString());
        //}
        var committed = await tran.ExecuteAsync();
    }

    public async Task<bool> ClearBadgeAsync(long ownerId)
    {
        var stopwatch = Stopwatch.StartNew();

        var friends = (await GetRawFriendsAsync(ownerId)).ToList();

        Logger.LogInformation("{method}, ownerId={ownerId}, friends count={count},[START] Elapsed: {Elapsed}ms",
            nameof(ClearBadgeAsync),
            ownerId,
            friends.Count,
            stopwatch.ElapsedMilliseconds);

        var batch = Database.CreateBatch();

        // Statistic
        var ownerStatisticHashKey = OwnerStatisticHashKey(ownerId);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_Public, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_Private, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_RemindMe, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_RemindAll, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_Following, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_Immersed, 0);
        _ = HashSetIfFieldExistsAsync(batch, ownerStatisticHashKey, F_Total_Pinned, 0);
        Expire(batch, ownerStatisticHashKey, CacheExpire, when: ExpireWhen.Always);

        // StatisticMap
        var statisticMapHashKey = StatisticMapHashKey(ownerId);
        foreach (var item in Enum.GetValues<ChatObjectTypeEnums>())
        {
            _ = HashSetIfFieldExistsAsync(batch, statisticMapHashKey, item.ToString(), 0);
        }

        // friends
        foreach (var item in friends)
        {
            var element = item.Key;
            var unitKey = UnitHashKey(element.SessionUnitId);
            _ = HashSetIfFieldExistsAsync(batch, unitKey, F_PublicBadge, 0);
            _ = HashSetIfFieldExistsAsync(batch, unitKey, F_PrivateBadge, 0);
            _ = HashSetIfFieldExistsAsync(batch, unitKey, F_RemindMeCount, 0);
            _ = HashSetIfFieldExistsAsync(batch, unitKey, F_RemindAllCount, 0);
            _ = HashSetIfFieldExistsAsync(batch, unitKey, F_FollowingCount, 0);

            // Immersed
            _ = batch.SortedSetAddAsync(OwnerImmersedSetKey(ownerId), element, 0, SortedSetWhen.Exists);
            // PinnedBadge
            _ = batch.SortedSetAddAsync(OwnerPinnedBadgeSetKey(ownerId), element, 0, SortedSetWhen.Exists);
            //// RemindAll
            //_ = batch.SortedSetAddAsync(OwnerRemindAllSetKey(ownerId), element, 0, SortedSetWhen.Exists);
            //// RemindMe
            //_ = batch.SortedSetAddAsync(OwnerRemindMeSetKey(ownerId), element, 0, SortedSetWhen.Exists);
            // Following
            _ = batch.SortedSetAddAsync(OwnerFollowingSetKey(ownerId), element, 0, SortedSetWhen.Exists);
            // Creator
            _ = batch.SortedSetAddAsync(OwnerCreatorSetKey(ownerId), element, 0, SortedSetWhen.Exists);
        }
        // RemindAll
        _ = batch.KeyDeleteAsync(OwnerRemindAllSetKey(ownerId));
        // RemindMe
        _ = batch.KeyDeleteAsync(OwnerRemindMeSetKey(ownerId));
        // HasBadge
        _ = batch.KeyDeleteAsync(OwnerHasBadgeSetKey(ownerId));

        // session
        foreach (var item in friends)
        {
            _ = HashSetIfFieldExistsAsync(batch, SessionImmersedHashKey(item.Key.SessionId), item.Key, 0);
        }


        // 更新会话盒子
        var ownerBoxBadgeZsetKey = OwnerBoxBadgeZsetKey(ownerId);
        var entries = await Database.SortedSetRangeByRankWithScoresAsync(ownerBoxBadgeZsetKey);

        foreach (var entry in entries)
        {
            var boxId = entry.Element.ToGuid();
            _ = batch.SortedSetAddAsync(ownerBoxBadgeZsetKey, boxId.ToString(), 0, SortedSetWhen.Exists);
        }

        batch.Execute();

        Logger.LogInformation("{method} ownerId:{ownerId}, [END] Elapsed:{elapsed}ms",
            nameof(ClearBadgeAsync),
            ownerId,
            stopwatch.ElapsedMilliseconds);

        return true;
    }

    #endregion

    /// <summary>
    /// 获取盒子角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    public async Task<IEnumerable<KeyValuePair<Guid, double>>> GetBoxFriendsBadgeMapAsync(long ownerId)
    {
        return (await GetBoxFriendsBadgeAsync([ownerId])).GetValueOrDefault(ownerId);
    }
    /// <summary>
    /// 获取盒子角标
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    public async Task<Dictionary<long, IEnumerable<KeyValuePair<Guid, double>>>> GetBoxFriendsBadgeAsync(List<long> ownerIds)
    {
        var batch = Database.CreateBatch();

        var badgeTaskMap = ownerIds
            .Distinct()
            .ToDictionary(
                x => x,
                x => batch.SortedSetRangeByRankWithScoresAsync(OwnerBoxBadgeZsetKey(x))
            );

        batch.Execute();

        await Task.WhenAll(badgeTaskMap.Values);

        return badgeTaskMap.ToDictionary(
            x => x.Key,
            x => x.Value.Result.Select(x => new KeyValuePair<Guid, double>(x.Element.ToGuid(), x.Score))
         );
    }

    /// <summary>
    /// 获取盒子角标与好友数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    public async Task<IEnumerable<SessionUnitStatInfo>> GetBoxBadgeInfoAsync(long ownerId)
    {
        return (await GetBoxBadgeInfoMapAsync([ownerId])).GetValueOrDefault(ownerId) ?? [];
    }
    /// <summary>
    /// 获取盒子角标与好友数量
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>

    public async Task<Dictionary<long, IEnumerable<SessionUnitStatInfo>>> GetBoxBadgeInfoMapAsync(List<long> ownerIds)
    {
        var boxFriendsBadgeMap = await GetBoxFriendsBadgeAsync(ownerIds);

        if (boxFriendsBadgeMap.Count == 0)
        {
            return [];
        }

        var batch = Database.CreateBatch();

        var countTaskMap = boxFriendsBadgeMap.ToDictionary(
            x => x.Key,
            x => x.Value.ToDictionary(v => v.Key, v => batch.SortedSetLengthAsync(OwnerBoxFriendsSetKey(x.Key, v.Key)))
        );

        batch.Execute();

        await Task.WhenAll(countTaskMap.SelectMany(x => x.Value.Values));

        return boxFriendsBadgeMap.ToDictionary(
              x => x.Key,
              x => x.Value.Select(v =>
              {
                  var count =
                      countTaskMap
                          .GetValueOrDefault(x.Key)?
                          .GetValueOrDefault(v.Key)?
                          .Result ?? 0;

                  return new SessionUnitStatInfo
                  {
                      Id = v.Key.ToString(),
                      Name = null, // 可以根据 boxId 去加载名称
                      Badge = (long)v.Value,
                      Count = count
                  };
              })
         );
    }

    /// <summary>
    /// 添加会话单元缓存
    /// </summary>
    /// <param name="units"></param>
    /// <returns></returns>
    public async Task AddUnitsAsync(IEnumerable<SessionUnitCacheItem> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var batch = Database.CreateBatch();
        var writes = new List<Task>();
        var expiry = CacheExpire;
        var expiryKeys = new HashSet<RedisKey>();
        void ExpireKey(RedisKey key)
        {
            if (expiry.HasValue) expiryKeys.Add(key);
        }
        void AddSorted(bool condition, RedisKey key, RedisValue member, double score)
        {
            if (!condition) return;
            writes.Add(batch.SortedSetAddAsync(key, member, score));
            ExpireKey(key);
        }
        void AddHash(bool condition, RedisKey key, RedisValue field, RedisValue value, bool expire = true)
        {
            if (!condition) return;
            writes.Add(batch.HashSetAsync(key, field, value));
            if (expire) ExpireKey(key);
        }

        foreach (var unit in units)
        {
            writes.Add(batch.HashSetAsync(UnitHashKey(unit.Id), MapToHashEntries(unit)));
            var element = GetElement(unit);
            var score = GetFriendScore(unit.Sorting, unit.Ticks);
            var ownerId = unit.OwnerId;
            AddSorted(true, OwnerFriendsSetKey(ownerId), element, score);
            AddSorted(unit.Sorting > 0, OwnerPinnedBadgeSetKey(ownerId), element, unit.PublicBadge);
            AddSorted(unit.PublicBadge > 0, OwnerHasBadgeSetKey(ownerId), element, unit.PublicBadge);
            AddSorted(unit.IsImmersed, OwnerImmersedSetKey(ownerId), element, unit.PublicBadge);
            AddSorted(unit.FollowingCount > 0, OwnerFollowingSetKey(ownerId), element, unit.FollowingCount);
            AddSorted(unit.RemindAllCount > 0, OwnerRemindAllSetKey(ownerId), element, unit.RemindAllCount);
            AddSorted(unit.RemindMeCount > 0, OwnerRemindMeSetKey(ownerId), element, unit.RemindMeCount);
            AddSorted(unit.IsCreator, OwnerCreatorSetKey(ownerId), element, unit.PublicBadge);
            if (unit.BoxId.HasValue) AddSorted(true, OwnerBoxFriendsSetKey(ownerId, unit.BoxId.Value), element, score);
            AddSorted(true, OwnerFriendsMapZsetKey(ownerId, unit.DestinationObjectType), element, score);
            var abbr = unit.RenameSpellingAbbreviation ?? unit.DestinationNameSpellingAbbreviation ?? string.Empty;
            var contact = new ContactValue
            {
                Index = GetIndexKey(abbr), Abbr = abbr, Rename = unit.Rename,
                Name = unit.DestinationName,
                NameSpelling = unit.RenameSpellingAbbreviation ?? unit.DestinationNameSpelling ?? string.Empty,
                Portrait = unit.DestinationPortrait, Thumbnail = unit.DestinationThumbnail, Mobile = null
            };
            AddHash(true, OwnersIndexedHashKey(ownerId), element, JsonSerializer.Serialize(contact), expire: false);
            if (!unit.SessionId.HasValue) continue;
            var sessionId = unit.SessionId.Value;
            AddSorted(true, SessionMembersSetKey(sessionId), element, MemberScore.Create(unit.IsCreator, unit.IsAdmin, unit.CreationTime));
            AddHash(unit.Sorting > 0, SessionPinnedSortingHashKey(sessionId), element, unit.Sorting);
            AddHash(unit.IsImmersed, SessionImmersedHashKey(sessionId), element, unit.IsImmersed);
            AddHash(unit.IsCreator, SessionImmersedHashKey(sessionId), element, unit.IsCreator);
            AddHash(!unit.IsPublic, SessionPrivateHashKey(sessionId), element, !unit.IsPublic);
            AddHash(unit.IsStatic, SessionStaticHashKey(sessionId), element, unit.IsStatic);
            AddHash(unit.BoxId.HasValue, SessionBoxHashKey(sessionId), element, unit.BoxId.ToString());
        }
        foreach (var key in expiryKeys) writes.Add(batch.KeyExpireAsync(key, expiry));
        batch.Execute();
        await Task.WhenAll(writes);
    }

    /// <summary>Remove only the supplied new units from shared session and owner indexes.</summary>
    public async Task RemoveNewUnitsAsync(IEnumerable<SessionUnitCacheItem> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var batch = Database.CreateBatch();
        var writes = new List<Task>();
        foreach (var unit in units)
        {
            var element = GetElement(unit);
            var owner = unit.OwnerId;
            writes.Add(batch.KeyDeleteAsync(UnitHashKey(unit.Id)));
            writes.Add(batch.SortedSetRemoveAsync(OwnerFriendsSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerPinnedBadgeSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerHasBadgeSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerImmersedSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerFollowingSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerRemindAllSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerRemindMeSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerCreatorSetKey(owner), element));
            writes.Add(batch.SortedSetRemoveAsync(OwnerFriendsMapZsetKey(owner, unit.DestinationObjectType), element));
            if (unit.BoxId.HasValue)
                writes.Add(batch.SortedSetRemoveAsync(OwnerBoxFriendsSetKey(owner, unit.BoxId.Value), element));
            writes.Add(batch.HashDeleteAsync(OwnersIndexedHashKey(owner), element));
            if (!unit.SessionId.HasValue) continue;
            var sessionId = unit.SessionId.Value;
            writes.Add(batch.SortedSetRemoveAsync(SessionMembersSetKey(sessionId), element));
            writes.Add(batch.HashDeleteAsync(SessionPinnedSortingHashKey(sessionId), element));
            writes.Add(batch.HashDeleteAsync(SessionImmersedHashKey(sessionId), element));
            writes.Add(batch.HashDeleteAsync(SessionPrivateHashKey(sessionId), element));
            writes.Add(batch.HashDeleteAsync(SessionStaticHashKey(sessionId), element));
            writes.Add(batch.HashDeleteAsync(SessionBoxHashKey(sessionId), element));
        }
        batch.Execute();
        await Task.WhenAll(writes);
    }

    public async Task RemoveSessionMessageAsync(Guid sessionId, long messageId)
    {
        await Database.SortedSetRemoveAsync(SessionMessageSetKey(sessionId), messageId);
    }

    // A sender can receive an older send callback after a newer one. The sender
    // watermark is independent of messages received from other members.
    private const string SetLastSendScript = @"
if redis.call('EXISTS', KEYS[1]) == 0 then return 0 end
local seq = tonumber(ARGV[1])
local current = tonumber(redis.call('HGET', KEYS[1], 'LastSendSessionSeq')) or 0
if seq < current then return 0 end
if seq == 0 then
    local previous = redis.call('HGET', KEYS[1], ARGV[2])
    if previous and (#previous > #ARGV[3] or (#previous == #ARGV[3] and previous > ARGV[3])) then
        return 0
    end
end
redis.call('HSET', KEYS[1], 'LastSendSessionSeq', ARGV[1], ARGV[2], ARGV[3], ARGV[4], ARGV[5])
return 1";

    public async Task UpdateLastMessageAsync(SessionUnitCacheItem sender, Message message)
    {
        ArgumentNullException.ThrowIfNull(sender);
        var batch = Database.CreateBatch();
        var writes = new List<Task>();
        writes.Add(batch.ScriptEvaluateAsync(SetLastSendScript, [UnitHashKey(sender.Id)],
            [message.SessionSeq, F_LastSendMessageId, message.Id, F_LastSendTime, message.CreationTime.ToRedisValue()]));
        // session last message id
        if (sender.SessionId.HasValue)
        {
            var sessionId = sender.SessionId.Value;
            // message list
            var sessionMessageListKey = SessionMessageSetKey(sessionId);
            writes.Add(batch.SortedSetAddAsync(sessionMessageListKey, message.Id, message.Id));
            // 注意：不要每条消息都做 Trim， (目前是每次都删除，后期改为定时删除)。
            //_ = batch.SortedSetRemoveRangeByRankAsync(sessionMessageListKey, 0, -1001, CommandFlags.None);
        }
        batch.Execute();
        await Task.WhenAll(writes);
    }

    public async Task AppendSessionMessagesAsync(Guid sessionId, List<long> messageIdList)
    {
        await Task.Yield();
        var batch = Database.CreateBatch();
        var sessionMessageListKey = SessionMessageSetKey(sessionId);
        foreach (var messageId in messageIdList)
        {
            _ = batch.SortedSetAddAsync(sessionMessageListKey, messageId, messageId);
        }
        batch.Execute();
    }

    public async Task<IEnumerable<long>> GetSessionMessagesAsync(
        Guid sessionId,
        long minMessageId = 0,
        long maxMessageId = long.MaxValue,
        long skip = 0,
        long take = -1,
        bool isDescending = true)
    {
        var sessionMessageListKey = SessionMessageSetKey(sessionId);
        var redisZset = await Database.SortedSetRangeByScoreWithScoresAsync(
            key: sessionMessageListKey,
            start: minMessageId,
            stop: maxMessageId,
            // 排除首尾
            exclude: Exclude.Both,
            skip: skip,
            take: take,
            order: isDescending ? Order.Descending : Order.Ascending);

        //await Database.SortedSetLengthAsync(sessionMessageListKey, minMessageId, maxMessageId, Exclude.Both);

        return redisZset.Select(x => (long)x.Score);
    }


    public async Task<long> GetSessionMessageTotalCountAsync(Guid sessionId, long minMessageId = 0, long maxMessageId = long.MaxValue)
    {
        return await Database.SortedSetLengthAsync(SessionMessageSetKey(sessionId), minMessageId, maxMessageId, Exclude.Both);
    }

    public async Task<long?> GetMinMessageIdAsync(Guid sessionId)
    {
        var sessionMessageListKey = SessionMessageSetKey(sessionId);

        var min = await Database.SortedSetRangeByRankAsync(sessionMessageListKey, 0, 0);

        if (min.Length == 0)
        {
            return null;
        }
        return long.Parse(min[0]);
    }

    public async Task<long?> GetMaxMessageIdAsync(Guid sessionId)
    {
        var sessionMessageListKey = SessionMessageSetKey(sessionId);

        var max = await Database.SortedSetRangeByRankAsync(sessionMessageListKey, -1, -1);

        if (max.Length == 0)
        {
            return null;
        }
        return long.Parse(max[0]);
    }

    public async Task<(long Min, long Max)?> GetMessagesRangeAsync(Guid sessionId)
    {
        var sessionMessageListKey = SessionMessageSetKey(sessionId);

        var min = await Database.SortedSetRangeByRankAsync(sessionMessageListKey, 0, 0);

        if (min.Length == 0)
        {
            return null;
        }

        var max = await Database.SortedSetRangeByRankAsync(sessionMessageListKey, -1, -1);

        return (long.Parse(min[0]), long.Parse(max[0]));
    }

    /// <summary>
    /// 移除消息缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public async Task<bool> RemoveSessionMessagesAsync(Guid sessionId)
    {
        return await Database.KeyDeleteAsync(SessionMessageSetKey(sessionId));
    }

    protected virtual async Task<SortedSetEntry[]> GetDirtyByKeyAsync(string dirtyKey, int batchSize, bool isAscending = true)
    {
        var redisZset = await Database.SortedSetRangeByScoreWithScoresAsync(
            key: dirtyKey,
            start: 0,
            stop: long.MaxValue,
            exclude: Exclude.None,
            skip: 0,
            take: batchSize,
            order: isAscending ? Order.Ascending : Order.Descending);
        return redisZset;
    }

    public async Task<List<KeyValuePair<SessionUnitElement, long>>> GetDirtyAsync(int batchSize, bool isAscending = true, bool isDelete = true)
    {
        var redisZset = await GetDirtyByKeyAsync(DirtySetKey(), batchSize, isAscending);

        return redisZset.Select(x => new KeyValuePair<SessionUnitElement, long>(SessionUnitElement.Parse(x.Element), (long)x.Score)).ToList();
    }

    // Compatibility entry point: taking a snapshot must not acknowledge persistence.
    public async Task<List<KeyValuePair<SessionUnitElement, long>>> GetAndRemoveProcessingDirtyAsync(string processingKey, int batchSize, bool isAscending = true)
    {
        var entries = await GetDirtyByKeyAsync(processingKey, batchSize, isAscending);
        return entries.Select(x => new KeyValuePair<SessionUnitElement, long>(
            SessionUnitElement.Parse(x.Element), (long)x.Score)).ToList();
    }

    public async Task<long> GetProcessingDirtyCountAsync(string processingKey)
    {
        return await Database.SortedSetLengthAsync(processingKey, 0, long.MaxValue, Exclude.None);
    }

    public async Task<long> GetDirtyCountAsync()
    {
        return await Database.SortedSetLengthAsync(DirtySetKey(), 0, long.MaxValue, Exclude.None);
    }

    private const string RenameDirtyScript = @"
if redis.call('EXISTS', KEYS[1]) == 0 then return 0 end
if redis.call('EXISTS', KEYS[2]) == 1 then return 0 end
redis.call('RENAME', KEYS[1], KEYS[2])
redis.call('PERSIST', KEYS[2])
redis.call('ZADD', KEYS[3], 0, KEYS[2])
return 1";

    public async Task<string> RenameDirtyAsync()
    {
        var processingKey = $"{DirtySetKey()}:Processing:{Guid.NewGuid():N}";
        var renamed = (long)await Database.ScriptEvaluateAsync(RenameDirtyScript,
            [DirtySetKey(), processingKey, DirtyProcessingRegistryKey()]);
        return renamed == 1 ? processingKey : null;
    }

    public async Task DeleteDirtyAsync(string processingKey)
    {
        await Database.KeyDeleteAsync(processingKey);
    }

    private static string ToProgressKey(string processingKey)
    {
        return processingKey.Replace("Processing", "Progress");
    }

    public async Task<List<FlushDirtyProcessingJobArgs>> FlushDirtyToJobsAsync(int scanSize = 5000, int jobSize = 1000)
    {
        if (scanSize <= 0 || scanSize > 5000 || jobSize <= 0 || jobSize > scanSize)
            throw new ArgumentOutOfRangeException(nameof(scanSize));
        var distributedLock = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.DistributedLocking.IAbpDistributedLock>();
        if (distributedLock is Volo.Abp.DistributedLocking.NullAbpDistributedLock)
            throw new InvalidOperationException("Dirty dispatch requires a distributed lock provider.");
        await using var handle = await distributedLock.TryAcquireAsync($"Chat:DirtyDispatch:{DirtySetKey()}");
        if (handle == null) return [];

        // Resume durable processing records before detaching another Dirty generation.
        var registered = await Database.SortedSetRangeByRankWithScoresAsync(DirtyProcessingRegistryKey(), 0, 0);
        var now = new DateTimeOffset(Clock.Now).ToUnixTimeMilliseconds();
        string processingKey;
        if (registered.Length > 0)
        {
            if (registered[0].Score > now) return [];
            processingKey = registered[0].Element.ToString();
        }
        else
        {
            processingKey = await RenameDirtyAsync();
            if (processingKey == null) return [];
        }

        var entries = await Database.SortedSetRangeByRankWithScoresAsync(processingKey, 0, scanSize - 1);
        if (entries.Length == 0)
        {
            await Database.SortedSetRemoveAsync(DirtyProcessingRegistryKey(), processingKey);
            return [];
        }
        // A crash or enqueue failure can retry this retained snapshot after one minute.
        await Database.SortedSetAddAsync(DirtyProcessingRegistryKey(), processingKey, now + 60000);
        var totalCount = await GetProcessingDirtyCountAsync(processingKey);
        var result = new List<FlushDirtyProcessingJobArgs>();
        foreach (var chunk in entries.Chunk(jobSize))
        {
            var versions = chunk.ToDictionary(x => x.Element.ToString(), x => (long)x.Score);
            result.Add(new FlushDirtyProcessingJobArgs
            {
                ProcessingKey = processingKey,
                Count = chunk.Length,
                ScanSize = scanSize,
                JobSize = jobSize,
                JobIndex = result.Count,
                JobTotalCunt = (int)Math.Ceiling(totalCount / (double)jobSize),
                SessionUnitIds = chunk.Select(x => SessionUnitElement.Parse(x.Element).SessionUnitId).Distinct().ToList(),
                DirtyVersions = versions
            });
        }
        if (!await Database.KeyExistsAsync(ToProgressKey(processingKey)))
        {
            await CreateFlushDirtyProgressAsync(processingKey, new FlushDirtyProgress
            {
                TotalCount = totalCount,
                JobCount = (int)Math.Ceiling(totalCount / (double)jobSize),
                CreationTime = now
            });
        }
        return result;
    }

    private const string AcknowledgeDirtyScript = @"
local removed = 0
for i = 1, #ARGV, 2 do
    local score = redis.call('ZSCORE', KEYS[1], ARGV[i])
    if score and tonumber(score) == tonumber(ARGV[i + 1]) then
        removed = removed + redis.call('ZREM', KEYS[1], ARGV[i])
    end
end
if redis.call('ZCARD', KEYS[1]) == 0 then
    redis.call('DEL', KEYS[1])
    redis.call('ZREM', KEYS[2], KEYS[1])
elseif removed > 0 then
    redis.call('ZADD', KEYS[2], 0, KEYS[1])
end
return removed";

    private const string HasPendingDirtyScript = @"
for i = 1, #ARGV, 2 do
    local score = redis.call('ZSCORE', KEYS[1], ARGV[i])
    if score and tonumber(score) == tonumber(ARGV[i + 1]) then return 1 end
end
return 0";

    public async Task<bool> HasPendingDirtyAsync(FlushDirtyProcessingJobArgs args)
    {
        if (args.DirtyVersions == null || args.DirtyVersions.Count == 0) return false;
        var values = args.DirtyVersions.SelectMany(x => new RedisValue[] { x.Key, x.Value }).ToArray();
        return (int)await Database.ScriptEvaluateAsync(HasPendingDirtyScript, [args.ProcessingKey], values) == 1;
    }

    public async Task<int> AcknowledgeDirtyAsync(FlushDirtyProcessingJobArgs args)
    {
        if (args.DirtyVersions == null || args.DirtyVersions.Count == 0) return 0;
        var values = args.DirtyVersions.SelectMany(x => new RedisValue[] { x.Key, x.Value }).ToArray();
        return (int)await Database.ScriptEvaluateAsync(AcknowledgeDirtyScript,
            [args.ProcessingKey, DirtyProcessingRegistryKey()], values);
    }

    public async Task CreateFlushDirtyProgressAsync(string processingKey, FlushDirtyProgress flushDirtyProgress)
    {
        //创建进度条
        var progressKey = ToProgressKey(processingKey);

        var batch = Database.CreateBatch();

        var entries = RedisMapper.ToHashEntries(flushDirtyProgress);

        var save = batch.HashSetAsync(progressKey, entries);
        var expire = batch.KeyExpireAsync(progressKey, TimeSpan.FromHours(24));
        batch.Execute();
        await Task.WhenAll(save, expire);
    }

    public async Task UpdateFlushDirtyProgressAsync(string processingKey, int affect, long elapsedMilliseconds)
    {
        //创建进度条
        var progressKey = ToProgressKey(processingKey);

        var batch = Database.CreateBatch();
        var completed = batch.HashIncrementAsync(progressKey, nameof(FlushDirtyProgress.JobCompleted), 1);
        var affected = batch.HashIncrementAsync(progressKey, nameof(FlushDirtyProgress.Completed), affect);
        var elapsed = batch.HashIncrementAsync(progressKey, nameof(FlushDirtyProgress.Elapsed), elapsedMilliseconds);
        var modified = batch.HashSetAsync(progressKey, nameof(FlushDirtyProgress.LastModificationTime), new DateTimeOffset(Clock.Now).ToUnixTimeMilliseconds());
        batch.Execute();
        await Task.WhenAll(completed, affected, elapsed, modified);
    }

    public async Task<FlushDirtyProgress> GetFlushDirtyProgressAsync(string processingKey)
    {
        //创建进度条
        var progressKey = ToProgressKey(processingKey);

        var kvs = await GetManyHashSetAsync<string, FlushDirtyProgress>([processingKey], (key) => ToProgressKey(key));

        var progress = kvs.Select(x => x.Value).FirstOrDefault();

        return progress;
    }
    public async Task UpdateUnitAdminAsync(Guid sessionUnitId, bool isAdmin)
    {
        var unit = await GetAsync(sessionUnitId);
        if (unit != null)
        {
            unit.IsAdmin = isAdmin;
            var batch = Database.CreateBatch();
            SetUnit(batch, unit, refreshExpire: true);
            if (unit.SessionId.HasValue)
            {
                var score = MemberScore.Create(unit.IsCreator, isAdmin, unit.CreationTime);
                _ = batch.SortedSetAddAsync(SessionMembersSetKey(unit.SessionId.Value), GetElement(unit), score);
            }
            batch.Execute();
        }
    }

    public async Task UpdateUnitCreatorAsync(Guid sessionUnitId, bool isCreator)
    {
        var unit = await GetAsync(sessionUnitId);
        if (unit != null)
        {
            unit.IsCreator = isCreator;
            var batch = Database.CreateBatch();
            SetUnit(batch, unit, refreshExpire: true);
            if (unit.SessionId.HasValue)
            {
                var score = MemberScore.Create(isCreator, unit.IsAdmin, unit.CreationTime);
                _ = batch.SortedSetAddAsync(SessionMembersSetKey(unit.SessionId.Value), GetElement(unit), score);
            }
            batch.Execute();
        }
    }

    private RedisKey DirtyRecoverySentinelKey() => $"{SessionUnitsPrefix}DirtyRecoverySentinel";

    public async Task<bool> HasDirtyRecoverySentinelAsync()
    {
        return await Database.KeyExistsAsync(DirtyRecoverySentinelKey());
    }

    public async Task SetDirtyRecoverySentinelAsync()
    {
        await Database.StringSetAsync(DirtyRecoverySentinelKey(), "1");
    }
}
