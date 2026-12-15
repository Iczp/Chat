using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Repositories;

/// <summary>
/// 基于 EF Core 事务与原子更新的轻量 ID 水位仓储（Hi/Lo 预留安全号段，零原生 SQL）
/// </summary>
public class EfCoreIdWatermarkRepository(
    IDbContextProvider<ChatDbContext> dbContextProvider,
    IUnitOfWorkManager unitOfWorkManager)
    : IIdWatermarkRepository, ITransientDependency
{
    private const long InitialSafetyMargin = 1_000_000L;
    private const int MaxAttempts = 8;

    public virtual async Task<IdWatermarkRange> ReserveRangeAsync(
        string key = IdWatermark.MessageIdKey,
        int? stepSize = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Watermark key is required.", nameof(key));
        if (stepSize.HasValue && stepSize.Value <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepSize), "Step size must be positive.");

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable);
                var db = await dbContextProvider.GetDbContextAsync();
                var now = DateTime.UtcNow;

                var existing = await db.IdWatermark
                    .AsNoTracking()
                    .Where(x => x.Key == key)
                    .Select(x => new { x.NextAvailableId, x.StepSize })
                    .FirstOrDefaultAsync(cancellationToken);

                if (existing == null)
                {
                    var maxMessageId = key == IdWatermark.MessageIdKey
                        ? (await db.Message.AsNoTracking().Select(x => (long?)x.Id).MaxAsync(cancellationToken) ?? 0L)
                        : 0L;
                    var startId = maxMessageId + InitialSafetyMargin;
                    var step = stepSize ?? IdWatermark.DefaultStepSize;

                    db.IdWatermark.Add(new IdWatermark
                    {
                        Key = key,
                        NextAvailableId = startId + step,
                        StepSize = step,
                        LastModificationTime = now
                    });
                    await db.SaveChangesAsync(cancellationToken);
                    await uow.CompleteAsync(cancellationToken);
                    return new IdWatermarkRange(startId, startId + step - 1);
                }

                var reserveStep = stepSize ?? Math.Max(1, existing.StepSize);
                var affected = await db.IdWatermark
                    .Where(x => x.Key == key && x.NextAvailableId == existing.NextAvailableId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.NextAvailableId, existing.NextAvailableId + reserveStep)
                        .SetProperty(x => x.LastModificationTime, now),
                        cancellationToken);

                if (affected == 1)
                {
                    await uow.CompleteAsync(cancellationToken);
                    return new IdWatermarkRange(existing.NextAvailableId, existing.NextAvailableId + reserveStep - 1);
                }

                if (attempt >= MaxAttempts)
                {
                    throw new InvalidOperationException($"Failed to reserve ID watermark range for key '{key}' after {MaxAttempts} attempts.");
                }
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // Concurrent initialization or serialization conflict; retry cleanly.
            }
            catch (DbException) when (attempt < MaxAttempts)
            {
                // Transient concurrency/deadlock conflict; retry cleanly.
            }
        }
    }

    public virtual async Task<long?> ReadOffsetAsync(string streamKey, CancellationToken cancellationToken = default)
    {
        var db = await dbContextProvider.GetDbContextAsync();
        return await db.IdWatermark.AsNoTracking()
            .Where(x => x.Key == streamKey)
            .Select(x => (long?)x.NextAvailableId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public virtual async Task SaveOffsetAsync(string streamKey, long offset, CancellationToken cancellationToken = default)
    {
        var db = await dbContextProvider.GetDbContextAsync();
        var nextOffset = checked(offset + 1);
        var now = DateTime.UtcNow;
        var affected = await db.IdWatermark
            .Where(x => x.Key == streamKey)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.NextAvailableId, x => x.NextAvailableId < nextOffset ? nextOffset : x.NextAvailableId)
                .SetProperty(x => x.LastModificationTime, now),
                cancellationToken);

        if (affected == 0)
        {
            await db.IdWatermark.AddAsync(new IdWatermark
            {
                Key = streamKey,
                NextAvailableId = nextOffset,
                StepSize = 1,
                LastModificationTime = now
            }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
