using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.Extensions.Caching.Distributed;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.SessionUnits;

public interface ISessionUnitManager
{
    /// <summary>
    /// 获取会话单元
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="isReadOnly"></param>
    /// <returns></returns>
    Task<SessionUnit> GetAsync(Guid sessionUnitId, bool isReadOnly = true);

    /// <summary>
    /// 获取会话单元
    /// </summary>
    /// <param name="unitIds"></param>
    /// <returns></returns>
    Task<KeyValuePair<Guid, SessionUnit>[]> GetManyAsync(IEnumerable<Guid> unitIds);

    /// <summary>
    /// 获取会话单元缓存
    /// </summary>
    /// <param name="unitId"></param>
    /// <returns></returns>
    Task<SessionUnitCacheItem> GetCacheAsync(Guid unitId);

    /// <summary>
    /// 获取会话单元缓存(多个)
    /// </summary>
    /// <param name="unitIds"></param>
    /// <returns></returns>
    Task<KeyValuePair<Guid, SessionUnitCacheItem>[]> GetCacheManyAsync(List<Guid> unitIds);

    /// <summary>
    /// 查找会话单元
    /// </summary>
    /// <param name="predicate"></param>
    /// <returns></returns>
    Task<SessionUnit> FindAsync(Expression<Func<SessionUnit, bool>> predicate);

    /// <summary>
    /// 查找会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="destinactionId"></param>
    /// <returns></returns>
    Task<SessionUnit> FindAsync(long ownerId, long destinactionId);
    /// <summary>
    /// 查找会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="destinactionId"></param>
    /// <returns></returns>
    Task<SessionUnitCacheItem> FindCacheAsync(long ownerId, long destinactionId);

    /// <summary>
    /// 转为CacheItem
    /// </summary>
    /// <param name="sessionUnit"></param>
    /// <returns></returns>
    Task<SessionUnitCacheItem> MapToCacheAsync(SessionUnit sessionUnit);

    /// <summary>
    /// 转发发送人
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <returns></returns>
    Task<SessionUnitSenderInfo> MapToSenderAsync(SessionUnitCacheItem senderSessionUnit);
    Task<List<SessionUnitSenderInfo>> MapToSenderAsync(List<SessionUnitCacheItem> unitList);

    /// <summary>
    /// 查找会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="destinactionIdList"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<SessionUnit>> FindManyAsync(long ownerId, IReadOnlyList<long> destinactionIdList, CancellationToken cancellationToken = default);

    /// <summary>
    /// 创建会话单元
    /// </summary>
    /// <param name="session"></param>
    /// <param name="owner"></param>
    /// <param name="destination"></param>
    /// <param name="action"></param>
    /// <returns></returns>
    SessionUnit Create(Session session, ChatObject owner, ChatObject destination, Action<SessionUnitSetting> action);

    /// <summary>
    /// 创建会话单元
    /// </summary>
    /// <param name="session"></param>
    /// <param name="owner"></param>
    /// <param name="destination"></param>
    /// <param name="action"></param>
    /// <returns></returns>
    SessionUnit Generate(Session session, ChatObject owner, ChatObject destination, Action<SessionUnitSetting> action);

    /// <summary>
    /// 创建会话单元
    /// </summary>
    /// <param name="sessionUnit"></param>
    /// <returns></returns>
    Task<SessionUnit> CreateIfNotContainsAsync(SessionUnit sessionUnit);

    /// <summary>
    /// 创建会话单元
    /// </summary>
    /// <param name="session"></param>
    /// <param name="owner"></param>
    /// <param name="destination"></param>
    /// <param name="setting"></param>
    /// <returns></returns>
    Task<SessionUnit> CreateIfNotContainsAsync(Session session, ChatObject owner, ChatObject destination, Action<SessionUnitSetting> setting);

    /// <summary>
    /// 查找会话单元Id
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<SessionUnit> FindBySessionIdAsync(Guid sessionId, long ownerId);

    /// <summary>
    /// 查找会话单元Id
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="destinactionId"></param>
    /// <returns></returns>
    Task<Guid?> FindIdAsync(long ownerId, long destinactionId);

    /// <summary>
    /// 是否存在
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="destinactionId"></param>
    /// <returns></returns>
    Task<bool> IsAnyAsync(long ownerId, long destinactionId);

    /// <summary>
    /// 查找
    /// </summary>
    /// <param name="predicate"></param>
    /// <returns></returns>
    Task<Guid?> FindIdAsync(Expression<Func<SessionUnit, bool>> predicate);

    /// <summary>
    /// 设置置顶
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="isPinned"></param>
    /// <returns></returns>
    Task<SessionUnit> SetPinningAsync(SessionUnit entity, bool isPinned);

    /// <summary>
    /// 设置已读的消息Id
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="isForce"></param>
    /// <param name="messageId"></param>
    /// <returns></returns>
    Task<SessionUnit> SetReadMessageIdAsync(SessionUnit entity, bool isForce = false, long? messageId = null);

    /// <summary>
    /// 设置已读的消息Id
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="isForce"></param>
    /// <param name="messageId"></param>
    /// <returns></returns>
    Task<SessionUnit> SetReadMessageIdAsync(Guid sessionUnitId, bool isForce = false, long? messageId = null);

    /// <summary>
    /// 获取聊天对象角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<ChatObjectTypeEnums, int>> GetTypeBadgeByOwnerIdAsync(long ownerId, bool? isImmersed = null);

    /// <summary>
    /// 获取聊天对象角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<int> GetBadgeByOwnerIdAsync(long ownerId, bool? isImmersed = null);

    /// <summary>
    /// 获取聊天对象角标
    /// </summary>
    /// <param name="ownerIdList"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<long, int>> GetBadgeByOwnerIdListAsync(List<long> ownerIdList, bool? isImmersed = null);

    /// <summary>
    /// 获取聊天对象角标
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<int> GetBadgeByIdAsync(Guid sessionUnitId, bool? isImmersed = null);

    /// <summary>
    /// 获取聊天对象角标  
    /// </summary>
    /// <param name="sessionUnitIdList"></param>
    /// <param name="minMessageId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<Guid, int>> GetBadgeByIdAsync(List<Guid> sessionUnitIdList, long minMessageId = 0, bool? isImmersed = null);

    /// <summary>
    /// 获取计数器信息
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="minMessageId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<SessionUnitCounterInfo> GetCounterAsync(Guid sessionUnitId, long minMessageId = 0, bool? isImmersed = null);

    /// <summary>
    /// 获取统计信息
    /// </summary>
    /// <param name="sessionUnitIdList"></param>
    /// <param name="minMessageId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<Guid, SessionUnitStatModel>> GetStatsAsync(List<Guid> sessionUnitIdList, long minMessageId = 0, bool? isImmersed = null);

    /// <summary>
    /// 获取提醒器数量
    /// </summary>
    /// <param name="sessionUnitIdList"></param>
    /// <param name="minMessageId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<Guid, int>> GetReminderCountByIdAsync(List<Guid> sessionUnitIdList, long minMessageId = 0, bool? isImmersed = null);

    /// <summary>
    /// 获取关注数量
    /// </summary>
    /// <param name="sessionUnitIdList"></param>
    /// <param name="minMessageId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task<Dictionary<Guid, int>> GetFollowingCountByIdAsync(List<Guid> sessionUnitIdList, long minMessageId = 0, bool? isImmersed = null);

    /// <summary>
    /// 获取聊天对象的会话数量
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<int> GetCountBySessionIdAsync(Guid sessionId);

    /// <summary>
    /// 获取聊天对象的会话数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<int> GetCountByOwnerIdAsync(long ownerId);

    /// <summary>
    /// 获取缓存
    /// </summary>
    /// <param name="cacheKey"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetCacheListAsync(string cacheKey);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetCacheListAsync(Message message);

    /// <summary>
    /// 获取缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetOrAddCacheListAsync(Guid sessionId);

    /// <summary>
    /// 获取缓存
    /// </summary>
    /// <param name="sessionUnitList"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetOrAddCacheListAsync(List<SessionUnit> sessionUnitList);

    /// <summary>
    /// 获取缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetCacheListBySessionIdAsync(Guid sessionId);

    /// <summary>
    /// 设置缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="sessionUnitList"></param>
    /// <returns></returns>
    Task SetCacheListBySessionIdAsync(Guid sessionId, List<SessionUnitCacheItem> sessionUnitList);

    /// <summary>
    /// 获取缓存Key(消息)
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    Task<string> GetCacheKeyByMessageAsync(Message message);

    /// <summary>
    /// 设置缓存
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetOrAddByMessageAsync(Message message);

    /// <summary>
    /// 设置缓存
    /// </summary>
    /// <param name="cacheKey"></param>
    /// <param name="sessionUnitList"></param>
    /// <param name="options"></param>
    /// <param name="hideErrors"></param>
    /// <param name="considerUow"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task SetCacheListAsync(string cacheKey, List<SessionUnitCacheItem> sessionUnitList, DistributedCacheEntryOptions options = null, bool? hideErrors = null, bool considerUow = false, CancellationToken token = default);

    /// <summary>
    /// 获取缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="batchSize"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetMembersAsync(Guid sessionId, int? batchSize = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取好友列表
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="batchSize"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Dictionary<long, List<SessionUnitCacheItem>>> GetListByUserAsync(Guid userId, int? batchSize = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取好友列表(我的好友)
    /// </summary>
    /// <param name="ownerId">chatObjectId</param>
    /// <param name="batchSize"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetFriendsAsync(long ownerId, int? batchSize = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取反向好友列表（我是别人的好友）
    /// </summary>
    /// <param name="destinationId"></param>
    /// <param name="batchSize"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> GetReverseFriendsAsync(long destinationId, int? batchSize = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 移除缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task RemoveCacheListBySessionIdAsync(Guid sessionId);

    /// <summary>
    /// 查询相同会话
    /// </summary>
    /// <param name="sourceChatObjectId"></param>
    /// <param name="targetChatObjectId"></param>
    /// <param name="chatObjectTypeList"></param>
    /// <returns></returns>
    Task<IQueryable<SessionUnit>> GetSameSessionQeuryableAsync(long sourceChatObjectId, long targetChatObjectId, List<ChatObjectTypeEnums> chatObjectTypeList = null);

    /// <summary>
    /// 获取相同会话
    /// </summary>
    /// <param name="sourceChatObjectId"></param>
    /// <param name="targetChatObjectId"></param>
    /// <param name="chatObjectTypeList"></param>
    /// <returns></returns>
    Task<int> GetSameSessionCountAsync(long sourceChatObjectId, long targetChatObjectId, List<ChatObjectTypeEnums> chatObjectTypeList = null);

    /// <summary>
    /// 查询相同目标（好友、群）
    /// </summary>
    /// <param name="sourceChatObjectId"></param>
    /// <param name="targetChatObjectId"></param>
    /// <param name="chatObjectTypeList"></param>
    /// <returns></returns>
    Task<IQueryable<SessionUnit>> GetSameDestinationQeuryableAsync(long sourceChatObjectId, long targetChatObjectId, List<ChatObjectTypeEnums> chatObjectTypeList = null);

    /// <summary>
    /// 获取相同目标（好友、群）数量
    /// </summary>
    /// <param name="sourceChatObjectId"></param>
    /// <param name="targetChatObjectId"></param>
    /// <param name="chatObjectTypeList"></param>
    /// <returns></returns>
    Task<int> GetSameDestinationCountAsync(long sourceChatObjectId, long targetChatObjectId, List<ChatObjectTypeEnums> chatObjectTypeList = null);

    /// <summary>
    /// 自增关注数量 +1
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    Task<int> IncrementFollowingCountAsync(SessionUnit senderSessionUnit, Message message);

    ///// <summary>
    ///// 更新缓存
    ///// </summary>
    ///// <param name="senderSessionUnit"></param>
    ///// <param name="message"></param>
    ///// <returns></returns>
    //Task<int> UpdateCachesAsync(SessionUnit senderSessionUnit, Message message);

    /// <summary>
    /// 批量更新
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    Task<int> BatchUpdateAsync(SessionUnit senderSessionUnit, Message message);

    /// <summary>
    /// 获取SessionUnitId
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="nameList"></param>
    /// <returns></returns>
    Task<List<Guid>> GetIdListByNameAsync(Guid sessionId, List<string> nameList);

    /// <summary>
    /// 角标自增 +1
    /// </summary>
    /// <param name="args"></param>
    /// <returns>受影响的行数</returns>
    Task<int> IncremenetAsync(SessionUnitIncrementJobArgs args);

    /// <summary>
    /// 设置禁言过期时间
    /// </summary>
    /// <param name="muterSessionUnit"></param>
    /// <param name="muteExpireTime"></param>
    /// <param name="setterSessionUnit"></param>
    /// <param name="isSendMessage"></param>
    /// <returns></returns>
    [Obsolete($"Move to {nameof(ISessionUnitSettingManager.SetMuteExpireTimeAsync)}")]
    Task<DateTime?> SetMuteExpireTimeAsync(SessionUnit muterSessionUnit, DateTime? muteExpireTime, SessionUnit setterSessionUnit, bool isSendMessage);

    /// <summary>
    /// 设置禁言过期时间
    /// </summary>
    /// <param name="muterSessionUnit"></param>
    /// <param name="muteExpireTime"></param>
    /// <returns></returns>
    [Obsolete($"Move to {nameof(ISessionUnitSettingManager.SetMuteExpireTimeAsync)}")]
    Task<DateTime?> SetMuteExpireTimeAsync(SessionUnit muterSessionUnit, DateTime? muteExpireTime);

    /// <summary>
    /// 根据创建用户创建相应的会话(通知\新闻\机器人等)
    /// </summary>
    /// <param name="chatObject"></param>
    /// <returns></returns>
    Task<List<SessionUnit>> GenerateDefaultSessionByChatObjectAsync(ChatObject chatObject);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="chatObjectIdList"></param>
    /// <returns></returns>
    Task<Dictionary<long, List<Guid>>> GetSessionsByChatObjectAsync(List<long> chatObjectIdList);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="userId"></param>
    /// <returns></returns>
    Task<Dictionary<long, List<Guid>>> GetSessionsByUserAsync(Guid userId);

    /// <summary>
    /// 分片批量获取
    /// </summary>
    /// <param name="queryableAction"></param>
    /// <param name="batchSize"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<SessionUnitCacheItem>> BatchGetListAsync(
        Func<IQueryable<SessionUnit>, IQueryable<SessionUnit>> queryableAction,
        int? batchSize = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 加载好友会话，如果不存在则创建
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> LoadFriendsIfNotExistsAsync(long ownerId);

    /// <summary>
    /// 获取好友会话(自动加载)
    /// key: ownerId
    /// value: SessionUnitElement[]
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<SessionUnitElement>>> LoadFriendsMapAsync(List<long> ownerIds);

    /// <summary>
    /// 加载成员，如果不存在则创建
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> LoadMembersIfNotExistsAsync(Guid sessionUnitId);

    /// <summary>
    /// 设置会话单元盒子Id
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="boxId"></param>
    /// <returns></returns>
    Task<bool> SetBoxAsync(SessionUnitCacheItem entity, Guid? boxId);

    /// <summary>
    /// 设置会话单元盒子
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="boxId"></param>
    /// <returns></returns>
    Task<bool> SetBoxAsync(Guid sessionUnitId, Guid? boxId);

    /// <summary>
    /// 添加会话单元到缓存
    /// </summary>
    /// <param name="entities"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> AddUnitsToCacheAsync(IEnumerable<SessionUnit> entities);

    /// <summary>
    /// 处理脏数据，批量刷新到数据库
    /// </summary>
    /// <param name="scanSize"></param>
    /// <param name="jobSize"></param>
    /// <returns></returns>
    Task<FlushDirtyResult> FlushDirtyAsync(int scanSize = 5000, int jobSize = 1000);

    Task<int> RecoverStaleBadgesIfRedisResetAsync(int batchSize = 500);

}
