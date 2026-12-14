using System;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.Sessions;

public interface ISessionRepository : IRepository<Session, Guid>
{
    Task<int> UpdateLastMessageIdAsync(Guid sessionId, long lastMessageId);

    Task<int> UpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, long expectedLastMessageSeq, CancellationToken cancellationToken = default);

    /// <summary>
    /// 异步落库单调推进会话的 LastMessageSeq 与 LastMessageId
    /// </summary>
    Task<int> AdvanceLastMessageStateAsync(Guid sessionId, long lastMessageSeq, long lastMessageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新当前会话的消息序号(原子递增)
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<long> UpdateLastMessageSeqAsync(Guid sessionId,  CancellationToken cancellationToken = default);

    /// <summary>Reserve a contiguous range and return its inclusive upper bound.</summary>
    Task<long> AllocateMessageRangeAsync(Guid sessionId, int count, CancellationToken cancellationToken = default);

    /// <summary>Reserve a contiguous range and optionally update LastMessageId in the same SQL statement.</summary>
    Task<long> AllocateMessageRangeAsync(Guid sessionId, int count, long? lastMessageId, CancellationToken cancellationToken = default);
}
