using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;

namespace IczpNet.Chat.Repositories;

public class EfCorePendingMessageRepository(IDbContextProvider<ChatDbContext> provider)
    : IPendingMessageRepository, ITransientDependency
{
    public async Task<(long Flushed, long Max, long LastId)> LockAsync(Guid sessionId, CancellationToken token)
    {
        var db = await provider.GetDbContextAsync();
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Session ordering requires a transaction.");
        // Acquire the same write lock as synchronous allocation, even on an empty journal.
        var session = db.Session.Where(x => x.Id == sessionId);
        if (await session.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastMessageSeq, x => x.LastMessageSeq), token) != 1)
            throw new InvalidOperationException("Session not found.");
        var head = await session.Select(x => new { x.LastMessageSeq, x.LastMessageId }).SingleAsync(token);
        var tail = await db.Set<PendingMessageWrite>().Where(x => x.SessionId == sessionId)
            .OrderByDescending(x => x.SessionSeq).Select(x => new { x.SessionSeq, x.Id }).FirstOrDefaultAsync(token);
        return (head.LastMessageSeq, tail?.SessionSeq ?? head.LastMessageSeq, tail?.Id ?? head.LastMessageId ?? 0);
    }

    public async Task<List<PendingMessageWrite>> FindBatchAsync(Guid sessionId, string[] clients, CancellationToken token)
    {
        var db = await provider.GetDbContextAsync();
        var queued = await db.Set<PendingMessageWrite>().AsNoTracking()
            .Where(x => x.SessionId == sessionId && clients.Contains(x.ClientMessageId)).ToListAsync(token);
        var committed = await db.Message.AsNoTracking().Where(x => x.SessionId == sessionId &&
            x.SenderSessionUnitId.HasValue && clients.Contains(x.ClientMessageId))
            .Select(x => new { x.Id, x.SessionSeq, x.SenderSessionUnitId, x.ClientMessageId }).ToListAsync(token);
        queued.AddRange(committed.Select(x => new PendingMessageWrite
        {
            Id = x.Id, SessionSeq = x.SessionSeq, ClientMessageId = x.ClientMessageId,
            SenderSessionUnitId = x.SenderSessionUnitId.Value
        }));
        return queued;
    }

    public async Task AppendAsync(List<PendingMessageWrite> rows, CancellationToken token)
    {
        var db = await provider.GetDbContextAsync();
        db.Set<PendingMessageWrite>().AddRange(rows);
        await db.SaveChangesAsync(token);
    }

    public async Task<PendingMessageWrite> FindAsync(Guid sender, string clientId, CancellationToken token)
        => await (await provider.GetDbContextAsync()).Set<PendingMessageWrite>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.SenderSessionUnitId == sender && x.ClientMessageId == clientId, token);

    public async Task<List<(long Id, Guid SessionId)>> ListSessionsAsync(long afterId, CancellationToken token)
        => (await (await provider.GetDbContextAsync()).Set<PendingMessageWrite>().Where(x => x.Id > afterId)
            .OrderBy(x => x.Id).Take(256).Select(x => new { x.Id, x.SessionId }).ToListAsync(token))
            .Select(x => (x.Id, x.SessionId)).ToList();

    public async Task<List<PendingMessageWrite>> ReadAsync(Guid sessionId, CancellationToken token)
        => await (await provider.GetDbContextAsync()).Set<PendingMessageWrite>().AsNoTracking()
            .Where(x => x.SessionId == sessionId).OrderBy(x => x.SessionSeq).Take(128).ToListAsync(token);

    public async Task RemoveAsync(Guid sessionId, long through, CancellationToken token)
        => await (await provider.GetDbContextAsync()).Set<PendingMessageWrite>()
            .Where(x => x.SessionId == sessionId && x.SessionSeq <= through).ExecuteDeleteAsync(token);

    public async Task<long?> ReadOffsetAsync(string stream, CancellationToken token)
        => await (await provider.GetDbContextAsync()).IdWatermark.Where(x => x.Key == stream)
            .Select(x => (long?)x.NextAvailableId).SingleOrDefaultAsync(token);

    public async Task SaveOffsetAsync(string stream, long offset, CancellationToken token)
    {
        var db = await provider.GetDbContextAsync();
        var row = await db.IdWatermark.SingleOrDefaultAsync(x => x.Key == stream, token);
        if (row == null) db.IdWatermark.Add(row = new IdWatermark { Key = stream });
        row.NextAvailableId = Math.Max(row.NextAvailableId, checked(offset + 1));
        row.LastModificationTime = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
    }
}
