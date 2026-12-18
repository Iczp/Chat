using System.Threading;
using System.Threading.Tasks;
using System;
using Volo.Abp.Domain.Repositories;
using System.Collections.Generic;

namespace IczpNet.Chat.SessionUnits;

public interface ISessionUnitRepository : IRepository<SessionUnit, Guid>
{

    Task LockForReadReceiptAsync(Guid id, CancellationToken cancellationToken = default);

    bool IsDeadlock(Exception exception);

    //Task<int> BatchUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, List<Guid> sessionUnitIdList = null);

    Task<int> UpdateLastMessageIdAsync(Guid senderSessionUnitId, long lastMessageId);

    Task<int> UpdateTicksAsync(Guid senderSessionUnitId, long? ticks);

    Task<int> IncrementPublicBadgeAndRemindAllCountAndUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, DateTime messageCreationTime, Guid senderSessionUnitId, bool isRemindAll);

    Task<int> IncrementPrivateBadgeAndUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, DateTime messageCreationTime, Guid senderSessionUnitId, List<Guid> destinationSessionUnitIdList);

    Task<int> IncrementRemindMeCountAsync(Guid sessionId, DateTime messageCreationTime, List<Guid> destinationSessionUnitIdList);

    Task<int> IncrementFollowingCountAsync(Guid sessionId, DateTime messageCreationTime, List<Guid> destinationSessionUnitIdList);

    //Task<int> BatchUpdateNameAsync(long chatObjectId, string name, string nameSpelling, string nameSpellingAbbreviation);

    Task<int> BatchUpdateAppUserIdAsync(long chatObjectId, Guid appUserId);

    Task<int> BatchUpdateAsync(List<SessionUnitCacheItem> items);

    Task<int> RestoreBadgeProjectionsAsync(List<Guid> unitIds);

    Task<List<Guid>> FindStaleBadgeUnitIdsAsync(int maxCount = 500, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新记数器
    /// </summary>
    /// <param name="info"></param>
    /// <returns></returns>
    Task<SessionUnit> UpdateCountersync(SessionUnitCounterInfo info);

    /// <summary>
    /// 清除角标
    /// </summary>
    /// <param name="ownerId"></param>
    /// <returns></returns>
    Task<long> ClearBadgeAsync(long ownerId);

    /// <summary>
    /// 更新会话盒子归属（boxId 为 null 时代表移出盒子）
    /// </summary>
    /// <param name="id"></param>
    /// <param name="boxId"></param>
    /// <returns></returns>
    Task<long> UpdateBoxAsync(Guid id, Guid? boxId);
}
