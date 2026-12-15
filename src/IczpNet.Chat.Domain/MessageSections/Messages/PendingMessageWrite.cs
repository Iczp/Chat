using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.MessageSections.Messages;

// Durable until the Message, content and sender state have committed in one transaction.
public class PendingMessageWrite
{
    public long Id { get; set; }
    public Guid SessionId { get; set; }
    public long SessionSeq { get; set; }
    public Guid SenderSessionUnitId { get; set; }
    public string ClientMessageId { get; set; }
    public string Payload { get; set; }
}

public interface IPendingMessageRepository
{
    Task<(long Flushed, long Max, long LastId)> LockAsync(Guid sessionId, CancellationToken token);
    Task<List<PendingMessageWrite>> FindBatchAsync(Guid sessionId, string[] clients, CancellationToken token);
    Task AppendAsync(List<PendingMessageWrite> rows, CancellationToken token);
    Task<PendingMessageWrite> FindAsync(Guid sender, string clientId, CancellationToken token);
    Task<List<(long Id, Guid SessionId)>> ListSessionsAsync(long afterId, CancellationToken token);
    Task<List<PendingMessageWrite>> ReadAsync(Guid sessionId, CancellationToken token);
    Task RemoveAsync(Guid sessionId, long through, CancellationToken token);
    Task<long?> ReadOffsetAsync(string stream, CancellationToken token);
    Task SaveOffsetAsync(string stream, long offset, CancellationToken token);
}
