using System;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.MessageSections.Messages;

public readonly record struct MessageNumberAllocation(
    long StartMessageId,
    long EndMessageId,
    long StartSessionSeq,
    long EndSessionSeq);

public readonly record struct SessionSeqBaseline(
    long MaxSeq,
    long FlushedSeq,
    long LastMessageId);

public interface IMessageNumberAllocator
{
    /// <summary>
    /// 仅从 Redis 全局水位分配连续 Message.Id 号段（用于同步落库过渡期）
    /// </summary>
    Task<(long StartMessageId, long EndMessageId)> AllocateMessageIdsAsync(
        int count,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 单次 Redis Lua 原子联合分配 Message.Id 与 SessionSeq（用于 V6 异步热窗）
    /// </summary>
    Task<MessageNumberAllocation> AllocateBatchAsync(
        Guid sessionId,
        int count,
        Func<CancellationToken, Task<SessionSeqBaseline>> loadSessionBaselineAsync,
        CancellationToken cancellationToken = default);
}
