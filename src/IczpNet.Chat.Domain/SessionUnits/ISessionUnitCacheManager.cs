using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.SessionUnits;

public interface ISessionUnitCacheManager
{
    Task<List<FriendModel>> GetChangedFriendsAsync(long ownerId, double? minTicks, double? maxTicks,
        Guid? cursorId, int take, int skip = 0, Func<FriendModel, bool> filter = null, CancellationToken cancellationToken = default);

    Task<int> AcknowledgeDirtyAsync(FlushDirtyProcessingJobArgs args);
    Task<bool> HasPendingDirtyAsync(FlushDirtyProcessingJobArgs args);
    /// <summary>
    /// 设置会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="units"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetMembersAsync(Guid sessionId, IEnumerable<SessionUnitCacheItem> units);

    /// <summary>
    /// 设置会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetMembersAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 设置会话成员（仅当不存在时）
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetMembersIfNotExistsAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 获取或设置会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> GetOrSetMembersAsync(Guid sessionId, Func<Guid, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 批量加载成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="load"></param>
    /// <returns></returns>
    Task<MemberMaps> BatchGetMembersMapAsync(Guid sessionId, MemberLoad load);

    /// <summary>
    /// 获取会话成员映射
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns>{Key:SessionUnitId, Value:OwnerId}</returns>
    Task<IDictionary<Guid, SessionUnitElement>> GetMembersMapAsync(Guid sessionId);

    /// <summary>
    /// 获取会话成员数量
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<long> GetMembersCountAsync(Guid sessionId);

    /// <summary>
    /// 更新成员管理员状态及排序分值
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="isAdmin"></param>
    /// <returns></returns>
    Task UpdateUnitAdminAsync(Guid sessionUnitId, bool isAdmin);

    /// <summary>
    /// 更新成员群主状态及排序分值
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="isCreator"></param>
    /// <returns></returns>
    Task UpdateUnitCreatorAsync(Guid sessionUnitId, bool isCreator);

    /// <summary>
    /// 获取会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, MemberScore>>> GetRawMembersAsync(
        Guid sessionId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);
    /// <summary>
    /// 获取会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="isCreator"></param>
    /// <param name="isPrivate"></param>
    /// <param name="isStatic"></param>
    /// <param name="isImmersed"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>

    Task<IEnumerable<MemberModel>> GetMembersAsync(
        Guid sessionId,
        bool? isCreator = null,
        bool? isPrivate = null,
        bool? isStatic = null,
        bool? isImmersed = null,

        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    /// <summary>
    /// 获取会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    Task<IEnumerable<SessionUnitCacheItem>> GetMemberUnitsAsync(
        Guid sessionId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    /// <summary>
    /// 获取会话置顶映射
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, long>>> GetPinnedMembersAsync(Guid sessionId);

    /// <summary>
    /// 获取会话免打扰映射
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetImmersedMembersAsync(Guid sessionId);

    /// <summary>
    /// 获取会话创建人映射
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetCreatorMembersAsync(Guid sessionId);

    /// <summary>
    /// 获取非公开会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetPrivateMembersAsync(Guid sessionId);

    /// <summary>
    /// 获取固定会话成员
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, bool>>> GetStaticMembersAsync(Guid sessionId);

    /// <summary>
    /// 获取消息盒子会话单元
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, Guid>>> GetBoxMembersAsync(Guid sessionId);

    /// <summary>
    /// 设置好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="units"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetFriendsAsync(long ownerId, IEnumerable<SessionUnitCacheItem> units);

    /// <summary>
    /// 设置好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetFriendsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 设置好友会话单元（仅当不存在时）
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> SetFriendsIfNotExistsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 获取或设置好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> GetOrSetFriendsAsync(long ownerId, Func<long, Task<IEnumerable<SessionUnitCacheItem>>> fetchTask);

    /// <summary>
    /// 获取好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitCacheItem>> GetFriendUnitsAsync(
        long ownerId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    /// <summary>
    /// 获取好友会话单元
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<SessionUnitElement>>> GetFriendsElementAsync(List<long> ownerIds);

    /// <summary>
    /// 获取好友Score(可用于判断好友是否存在)
    /// </summary>
    /// <param name="elements"></param>
    /// <returns></returns>
    Task<Dictionary<long, Dictionary<long, double?>>> FindFriendsAsync(List<SessionUnitElement> elements);

    /// <summary>
    /// 获取一个好友会话单元在 OwnerFriends ZSET 中的实际排序分值。
    /// </summary>
    /// <param name="unit">好友会话单元</param>
    /// <returns>不存在于好友索引时返回 null</returns>
    Task<double?> GetFriendScoreAsync(SessionUnitCacheItem unit);

    /// <summary>
    /// 获取好友会话单元(原始信息)
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, FriendScore>>> GetRawFriendsAsync(
        long ownerId,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);
    /// <summary>
    /// 获取好友会话单元
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="boxId"></param>
    /// <param name="minScore"></param>
    /// <param name="maxScore"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    /// <returns></returns>
    Task<IEnumerable<FriendModel>> GetFriendsAsync(
        long ownerId,
        Guid? boxId = null,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    Task<IEnumerable<FriendModel>> GetTypedFriendsAsync(
        FriendViews friendView,
        long ownerId,
        Guid? boxId = null,
        double minScore = double.NegativeInfinity,
        double maxScore = double.PositiveInfinity,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    Task<long> GetTypedFriendsCountAsync(FriendViews friendView, long ownerId);

    /// <summary>
    /// 获取好友会话单元数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<long> GetFriendsCountAsync(long ownerId);

    /// <summary>
    /// 获取指定类型的好友列表
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="friendType"></param>
    /// <returns>Key:UnitId,Value:OwnerId</returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, double>>> GetFriendsMapAsync(long ownerId, ChatObjectTypeEnums friendType);

    /// <summary>
    /// 获取指定类型的好友数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="types">为null时，获取全部</param>
    /// <returns></returns>
    Task<Dictionary<ChatObjectTypeEnums, long>> GetFriendsCountMapAsync(long ownerId, IEnumerable<ChatObjectTypeEnums> types = null);

    /// <summary>
    /// 获取好友索引
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<SessionUnitElement, ContactValue>>> GetFriendsIndexedAsync(long ownerId);

    /// <summary>
    /// 获取会话单元(多个)
    /// </summary>
    /// <param name="unitIds"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<KeyValuePair<Guid, SessionUnitCacheItem>[]> GetManyAsync(IEnumerable<Guid> unitIds, CancellationToken token = default);

    /// <summary>
    /// 获取会话单元(单个)
    /// </summary>
    /// <param name="id"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    Task<SessionUnitCacheItem> GetAsync(Guid id, CancellationToken token = default);

    /// <summary>
    /// 获取或设置会话单元(多个)
    /// </summary>
    /// <param name="unitIds"></param>
    /// <param name="func"></param>
    /// <returns></returns>
    Task<KeyValuePair<Guid, SessionUnitCacheItem>[]> GetOrSetManyAsync(IEnumerable<Guid> unitIds, Func<List<Guid>, Task<KeyValuePair<Guid, SessionUnitCacheItem>[]>> func);

    /// <summary>
    /// 批量自增计数器(核心)
    /// </summary>
    /// <param name="message"></param>
    /// <param name="reminderIds"></param>
    /// <param name="followerIds"></param>
    /// <returns></returns>
    Task BatchIncrementAsync(MessageCacheItem message, List<Guid> reminderIds, List<Guid> followerIds);

    /// <summary>
    /// 更新会话单元计数器信息
    /// </summary>
    /// <param name="counter"></param>
    /// <param name="fetchTask"></param>
    /// <returns></returns>
    Task<SessionUnitCacheItem> UpdateCounterAsync(SessionUnitCounterInfo counter, Func<Guid, Task<SessionUnitCacheItem>> fetchTask);

    /// <summary>
    /// 获取统计信息
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<SessionUnitStatistic> GetStatisticAsync(long ownerId);

    /// <summary>
    /// 移除统计信息
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<bool> RemoveStatisticAsync(long ownerId);

    /// <summary>
    /// 获取原始角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<Dictionary<ChatObjectTypeEnums, long>> GetRawBadgeMapAsync(long ownerId);

    /// <summary>
    /// 获取角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<Dictionary<ChatObjectTypeEnums, long>> GetBadgeMapAsync(long ownerId);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<List<SessionUnitOwnerOverviewInfo>> GetOwnerBadgeAsync(List<long> ownerIds);

    /// <summary>
    /// 设置置顶
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="unitId"></param>
    /// <param name="ownerId"></param>
    /// <param name="sorting"></param>
    /// <param name="ticks"></param>
    /// <returns></returns>
    Task SetPinningAsync(Guid sessionId, Guid unitId, long ownerId, long sorting, double? ticks = null);

    /// <summary>
    /// 批量更新置顶
    /// </summary>
    /// <param name="items"></param>
    /// <returns></returns>
    Task SetPinningManyAsync(IEnumerable<(Guid SessionId, Guid UnitId, long OwnerId, long Sorting, double Ticks)> items);

    /// <summary>
    /// 变更免打扰状态
    /// </summary>
    /// <param name="unitId"></param>
    /// <param name="isImmersed"></param>
    /// <returns></returns>
    Task ChangeImmersedAsync(Guid unitId, bool isImmersed);

    /// <summary>
    /// 取消关注
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="unitIdList"></param>
    /// <returns></returns>
    Task UnfollowAsync(long ownerId, List<Guid> unitIdList);

    /// <summary>
    /// 添加关注
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="unitIdList"></param>
    /// <returns></returns>
    Task FollowAsync(long ownerId, List<Guid> unitIdList);

    /// <summary>
    /// 清除消息角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<bool> ClearBadgeAsync(long ownerId);

    /// <summary>
    /// 变更消息盒子
    /// </summary>
    /// <param name="unitId"></param>
    /// <param name="boxId"></param>
    /// <returns></returns>
    Task ChangeBoxAsync(Guid unitId, Guid? boxId);

    /// <summary>
    /// 获取盒子角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<IEnumerable<KeyValuePair<Guid, double>>> GetBoxFriendsBadgeMapAsync(long ownerId);

    /// <summary>
    /// 获取盒子角标
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<KeyValuePair<Guid, double>>>> GetBoxFriendsBadgeAsync(List<long> ownerIds);

    /// <summary>
    /// 获取盒子角标与好友数量
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<IEnumerable<SessionUnitStatInfo>> GetBoxBadgeInfoAsync(long ownerId);

    /// <summary>
    /// 获取盒子角标与好友数量
    /// </summary>
    /// <param name="ownerIds"></param>
    /// <returns></returns>
    Task<Dictionary<long, IEnumerable<SessionUnitStatInfo>>> GetBoxBadgeInfoMapAsync(List<long> ownerIds);

    /// <summary>
    /// 添加会话单元缓存
    /// </summary>
    /// <param name="units"></param>
    /// <returns></returns>
    Task AddUnitsAsync(IEnumerable<SessionUnitCacheItem> units);
    Task RemoveNewUnitsAsync(IEnumerable<SessionUnitCacheItem> units);
    Task RemoveSessionMessageAsync(Guid sessionId, long messageId);

    /// <summary>
    /// 更新最新消息ID
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    Task UpdateLastMessageAsync(SessionUnitCacheItem senderSessionUnit, Message message);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="messageIdList"></param>
    /// <returns></returns>
    Task AppendSessionMessagesAsync(Guid sessionId, List<long> messageIdList);

    /// <summary>
    /// 获取会话最新消息
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="minMessageId"></param>
    /// <param name="maxMessageId"></param>
    /// <param name="skip"></param>
    /// <param name="take"></param>
    /// <param name="isDescending"></param>
    /// <returns></returns>
    Task<IEnumerable<long>> GetSessionMessagesAsync(
        Guid sessionId,
        long minMessageId = 0,
        long maxMessageId = long.MaxValue,
        long skip = 0,
        long take = -1,
        bool isDescending = true);

    /// <summary>
    /// 获取会话最新消息数量
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="minMessageId"></param>
    /// <param name="maxMessageId"></param>
    /// <returns></returns>
    Task<long> GetSessionMessageTotalCountAsync(Guid sessionId, long minMessageId = 0, long maxMessageId = long.MaxValue);

    /// <summary>
    /// 
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<(long Min, long Max)?> GetMessagesRangeAsync(Guid sessionId);

    Task<long?> GetMinMessageIdAsync(Guid sessionId);

    Task<long?> GetMaxMessageIdAsync(Guid sessionId);

    /// <summary>
    /// 移除消息缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    Task<bool> RemoveSessionMessagesAsync(Guid sessionId);

    Task<List<KeyValuePair<SessionUnitElement, long>>> GetDirtyAsync(int batchSize, bool isAscending = true, bool isDelete = true);

    Task<List<KeyValuePair<SessionUnitElement, long>>> GetAndRemoveProcessingDirtyAsync(string processingKey, int batchSize, bool isAscending = true);

    Task<long> GetDirtyCountAsync();

    Task<long> GetProcessingDirtyCountAsync(string processingKey);

    //Task<string> RenameDirtyAsync();

    //Task DeleteDirtyAsync(string processingKey);

    Task<List<FlushDirtyProcessingJobArgs>> FlushDirtyToJobsAsync(int scanSize = 5000, int jobSize = 1000);

    Task UpdateFlushDirtyProgressAsync(string processingKey, int affect, long elapsedMilliseconds);

    Task<FlushDirtyProgress> GetFlushDirtyProgressAsync(string processingKey);

    Task<bool> HasDirtyRecoverySentinelAsync();

    Task SetDirtyRecoverySentinelAsync();
}
