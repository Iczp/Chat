using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Sessions;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;

namespace IczpNet.Chat.Repositories;

public class SessionRepository(IDbContextProvider<ChatDbContext> dbContextProvider) : ChatRepositoryBase<Session, Guid>(dbContextProvider), ISessionRepository
{
    public virtual async Task<int> UpdateLastMessageIdAsync(Guid sessionId, long lastMessageId)
    {
        var context = await GetDbContextAsync();

        return await context.Session
            .Where(x => x.Id == sessionId)
            // A different node can commit a smaller Snowflake ID after a larger one.
            .Where(x => context.Message.Any(message => message.Id == lastMessageId
                && message.SessionId == x.Id && message.SessionSeq == x.LastMessageSeq))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                .SetProperty(b => b.LastMessageId, b => lastMessageId)
            );
    }

    public virtual async Task<int> UpdateLastMessageIdAsync(
        Guid sessionId,
        long lastMessageId,
        long expectedLastMessageSeq,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        var now = Clock.Now;
        var affected = await context.Session
            .Where(x => x.Id == sessionId && x.LastMessageSeq == expectedLastMessageSeq)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, now)
                .SetProperty(b => b.LastMessageId, lastMessageId),
                cancellationToken);

        if (affected == 1)
        {
            foreach (var entry in context.ChangeTracker.Entries<Session>().Where(x => x.Entity.Id == sessionId).ToList())
            {
                var prop = entry.Property(x => x.LastMessageId);
                prop.CurrentValue = lastMessageId;
                prop.OriginalValue = lastMessageId;
                prop.IsModified = false;
            }
        }

        return affected;
    }

    public virtual async Task<int> AdvanceLastMessageStateAsync(
        Guid sessionId,
        long lastMessageSeq,
        long lastMessageId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        var now = Clock.Now;
        var affected = await context.Session
            .Where(x => x.Id == sessionId && x.LastMessageSeq < lastMessageSeq)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, now)
                .SetProperty(b => b.LastMessageSeq, lastMessageSeq)
                .SetProperty(b => b.LastMessageId, lastMessageId),
                cancellationToken);

        if (affected == 1)
        {
            foreach (var entry in context.ChangeTracker.Entries<Session>().Where(x => x.Entity.Id == sessionId).ToList())
            {
                entry.Property(x => x.LastMessageSeq).CurrentValue = lastMessageSeq;
                entry.Property(x => x.LastMessageSeq).OriginalValue = lastMessageSeq;
                entry.Property(x => x.LastMessageSeq).IsModified = false;
                entry.Property(x => x.LastMessageId).CurrentValue = lastMessageId;
                entry.Property(x => x.LastMessageId).OriginalValue = lastMessageId;
                entry.Property(x => x.LastMessageId).IsModified = false;
            }
        }

        return affected;
    }

    public Task<long> UpdateLastMessageSeqAsync(Guid sessionId, CancellationToken cancellationToken = default)
        => AllocateMessageRangeAsync(sessionId, 1, cancellationToken);

    public Task<long> AllocateMessageRangeAsync(Guid sessionId, int count, CancellationToken cancellationToken = default)
        => AllocateMessageRangeAsync(sessionId, count, lastMessageId: null, cancellationToken);

    public async Task<long> AllocateMessageRangeAsync(Guid sessionId, int count, long? lastMessageId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var _dbContext = await GetDbContextAsync();

        if (_dbContext.Database.CurrentTransaction == null)
        {
            throw new InvalidOperationException("Allocating a session message sequence requires a transactional unit of work.");
        }

        var trackedSessions = _dbContext.ChangeTracker.Entries<Session>()
            .Where(x => x.Entity.Id == sessionId)
            .ToArray();
        if (trackedSessions.Any(x => x.Property(s => s.LastMessageSeq).IsModified))
        {
            throw new InvalidOperationException("A tracked session has an uncommitted sequence change.");
        }

        // Keep the increment and read in the same transaction until the messages are saved.
        var session = _dbContext.Session.Where(x => x.Id == sessionId);
        var now = Clock.Now;
        var affected = lastMessageId.HasValue && lastMessageId.Value > 0
            ? await session.ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.LastMessageSeq, x => x.LastMessageSeq + count)
                    .SetProperty(x => x.LastMessageId, lastMessageId.Value)
                    .SetProperty(x => x.LastModificationTime, now),
                cancellationToken)
            : await session.ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.LastMessageSeq, x => x.LastMessageSeq + count),
                cancellationToken);
        if (affected != 1)
        {
            throw new InvalidOperationException($"Session {sessionId} was not found.");
        }

        var sessionSeq = await session.AsNoTracking()
            .Select(x => x.LastMessageSeq)
            .SingleAsync(cancellationToken);

        // The SQL update bypasses the tracker. Keep a tracked Session from writing an old value later.
        foreach (var entry in trackedSessions)
        {
            var property = entry.Property(x => x.LastMessageSeq);
            property.CurrentValue = sessionSeq;
            property.OriginalValue = sessionSeq;
            property.IsModified = false;

            if (lastMessageId.HasValue && lastMessageId.Value > 0)
            {
                var lastIdProp = entry.Property(x => x.LastMessageId);
                lastIdProp.CurrentValue = lastMessageId.Value;
                lastIdProp.OriginalValue = lastMessageId.Value;
                lastIdProp.IsModified = false;
            }
        }

        return sessionSeq;
    }
}
