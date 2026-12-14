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
/// 基于 EF Core 事务与原子更新的 Snowflake 节点租约存储（S32）
/// </summary>
public class EfCoreSnowflakeNodeLeaseStore(
    IDbContextProvider<ChatDbContext> dbContextProvider,
    IUnitOfWorkManager unitOfWorkManager)
    : ISnowflakeNodeLeaseStore, ITransientDependency
{
    private const int MaxWorkers = 1024;
    private const int MaxAcquireAttempts = 8;

    public virtual async Task<SnowflakeLeaseGrant> AcquireAsync(
        string ownerInstance,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerInstance))
            throw new ArgumentException("Owner instance is required.", nameof(ownerInstance));
        if (leaseDuration < TimeSpan.FromMilliseconds(1))
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), "Lease duration must be positive.");

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable);
                var db = await dbContextProvider.GetDbContextAsync();
                var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var leaseMs = (long)leaseDuration.TotalMilliseconds;

                var reusable = await db.SnowflakeNodeLease
                    .AsNoTracking()
                    .Where(x => x.ReservedUntilUtcMs < nowMs)
                    .OrderBy(x => x.ReservedUntilUtcMs)
                    .ThenBy(x => x.WorkerId)
                    .Select(x => new { x.WorkerId, x.LeaseEpoch, x.ReservedUntilUtcMs })
                    .FirstOrDefaultAsync(cancellationToken);

                if (reusable != null)
                {
                    var newEpoch = reusable.LeaseEpoch + 1;
                    var reservedFrom = Math.Max(nowMs, reusable.ReservedUntilUtcMs + 1);
                    var reservedUntil = reservedFrom + leaseMs;

                    var rows = await db.SnowflakeNodeLease
                        .Where(x => x.WorkerId == reusable.WorkerId && x.LeaseEpoch == reusable.LeaseEpoch)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(x => x.OwnerInstance, ownerInstance)
                            .SetProperty(x => x.LeaseEpoch, newEpoch)
                            .SetProperty(x => x.ReservedUntilUtcMs, reservedUntil)
                            .SetProperty(x => x.LastHeartbeatUtcMs, nowMs)
                            .SetProperty(x => x.IsReleased, false),
                            cancellationToken);

                    if (rows != 1)
                    {
                        throw new LeaseConcurrencyException("Failed to acquire Snowflake node lease due to concurrent modification.");
                    }

                    await uow.CompleteAsync(cancellationToken);
                    return new SnowflakeLeaseGrant(reusable.WorkerId, newEpoch, reservedFrom, reservedUntil);
                }

                var maxWorkerId = await db.SnowflakeNodeLease
                    .AsNoTracking()
                    .MaxAsync(x => (int?)x.WorkerId, cancellationToken);
                var nextWorkerId = (maxWorkerId ?? -1) + 1;

                if (nextWorkerId >= MaxWorkers)
                {
                    throw new InvalidOperationException("All 1024 Snowflake WorkerId slots are currently leased.");
                }

                var firstReservedUntil = nowMs + leaseMs;
                await db.SnowflakeNodeLease.AddAsync(new SnowflakeNodeLease
                {
                    WorkerId = nextWorkerId,
                    OwnerInstance = ownerInstance,
                    LeaseEpoch = 1L,
                    ReservedUntilUtcMs = firstReservedUntil,
                    LastHeartbeatUtcMs = nowMs,
                    IsReleased = false,
                }, cancellationToken);

                await db.SaveChangesAsync(cancellationToken);
                await uow.CompleteAsync(cancellationToken);
                return new SnowflakeLeaseGrant(nextWorkerId, 1L, nowMs, firstReservedUntil);
            }
            catch (Exception ex) when (attempt < MaxAcquireAttempts && (ex is LeaseConcurrencyException || ex is DbUpdateException || ex is DbException))
            {
                await Task.Delay(15 + Random.Shared.Next(35), cancellationToken);
            }
        }
    }

    public virtual async Task<SnowflakeLeaseGrant> RenewAsync(
        int workerId,
        long leaseEpoch,
        string ownerInstance,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var db = await dbContextProvider.GetDbContextAsync();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (leaseDuration < TimeSpan.FromMilliseconds(1))
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));
        var newUntil = nowMs + (long)leaseDuration.TotalMilliseconds;

        var rows = await db.SnowflakeNodeLease
            .Where(x => x.WorkerId == workerId && x.LeaseEpoch == leaseEpoch && x.OwnerInstance == ownerInstance && !x.IsReleased)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => x.ReservedUntilUtcMs,
                    x => x.ReservedUntilUtcMs > newUntil ? x.ReservedUntilUtcMs : newUntil)
                .SetProperty(x => x.LastHeartbeatUtcMs, nowMs),
                cancellationToken);

        if (rows != 1)
        {
            throw new InvalidOperationException($"Snowflake node lease renewal failed for WorkerId={workerId}, Epoch={leaseEpoch}.");
        }

        var reservedUntil = await db.SnowflakeNodeLease.AsNoTracking()
            .Where(x => x.WorkerId == workerId)
            .Select(x => x.ReservedUntilUtcMs)
            .SingleAsync(cancellationToken);
        await uow.CompleteAsync(cancellationToken);
        return new SnowflakeLeaseGrant(workerId, leaseEpoch, nowMs, reservedUntil);
    }

    public virtual async Task ReleaseAsync(
        int workerId,
        long leaseEpoch,
        string ownerInstance,
        CancellationToken cancellationToken = default)
    {
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var db = await dbContextProvider.GetDbContextAsync();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        await db.SnowflakeNodeLease
            .Where(x => x.WorkerId == workerId && x.LeaseEpoch == leaseEpoch && x.OwnerInstance == ownerInstance)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.IsReleased, true)
                // Keep the full reserved range fenced even after graceful shutdown.
                .SetProperty(x => x.LastHeartbeatUtcMs, nowMs),
                cancellationToken);

        await uow.CompleteAsync(cancellationToken);
    }

    private sealed class LeaseConcurrencyException(string message) : InvalidOperationException(message);
}
