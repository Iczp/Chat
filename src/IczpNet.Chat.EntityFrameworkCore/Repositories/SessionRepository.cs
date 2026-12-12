using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Volo.Abp.Data;
using Volo.Abp;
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
            .Where(x => x.LastMessageId == null || x.LastMessageId.Value < lastMessageId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                .SetProperty(b => b.LastMessageId, b => lastMessageId)
            );
    }

    public Task<long> UpdateLastMessageSeqAsync(Guid sessionId, CancellationToken cancellationToken = default)
        => AllocateMessageRangeAsync(sessionId, 1, cancellationToken);

    public async Task<long> AllocateMessageRangeAsync(Guid sessionId, int count, CancellationToken cancellationToken = default)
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

        long sessionSeq;
        if (_dbContext.Database.IsSqlServer())
        {
            var entity = _dbContext.Model.FindEntityType(typeof(Session))!;
            var sql = _dbContext.GetService<ISqlGenerationHelper>();
            var table = sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
            await using var command = _dbContext.Database.GetDbConnection().CreateCommand();
            command.Transaction = _dbContext.Database.CurrentTransaction.GetDbTransaction();
            command.CommandTimeout = _dbContext.Database.GetCommandTimeout() ?? command.CommandTimeout;
            command.CommandText = $"""
                UPDATE {table}
                SET [LastMessageSeq] = [LastMessageSeq] + @count
                OUTPUT INSERTED.[LastMessageSeq]
                WHERE [Id] = @id AND (@includeDeleted = 1 OR [IsDeleted] = 0)
                """;
            var size = command.CreateParameter();
            size.ParameterName = "@count";
            size.Value = count;
            command.Parameters.Add(size);
            var id = command.CreateParameter();
            id.ParameterName = "@id";
            id.Value = sessionId;
            command.Parameters.Add(id);
            var includeDeleted = command.CreateParameter();
            includeDeleted.ParameterName = "@includeDeleted";
            includeDeleted.Value = !DataFilter.IsEnabled<ISoftDelete>();
            command.Parameters.Add(includeDeleted);
            sessionSeq = await command.ExecuteScalarAsync(cancellationToken) is long next
                ? next
                : throw new InvalidOperationException($"Session {sessionId} was not found.");
        }
        else
        {
            // 1. 原子递增当前 Session 的消息序号
            var affected = await _dbContext.Session
                .Where(x => x.Id == sessionId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.LastMessageSeq,
                        x => x.LastMessageSeq + count),
                    cancellationToken);

            if (affected != 1)
            {
                throw new Exception($"不存在Session Id:{sessionId}");
            }

            // 2. 读取刚才分配到的序号
            sessionSeq = await _dbContext.Session
                .AsNoTracking()
                .Where(x => x.Id == sessionId)
                .Select(x => x.LastMessageSeq)
                .SingleAsync(cancellationToken);
        }

        // The SQL update bypasses the tracker. Keep a tracked Session from writing an old value later.
        foreach (var entry in trackedSessions)
        {
            var property = entry.Property(x => x.LastMessageSeq);
            property.CurrentValue = sessionSeq;
            property.OriginalValue = sessionSeq;
            property.IsModified = false;
        }

        return sessionSeq;
    }
}
