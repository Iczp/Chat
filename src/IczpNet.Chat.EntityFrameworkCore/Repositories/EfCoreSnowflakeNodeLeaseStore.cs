using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Repositories;

/// <summary>
/// 基于数据库事务与原子 SQL 的 Snowflake 节点租约存储（S32）
/// </summary>
public class EfCoreSnowflakeNodeLeaseStore(
    IDbContextProvider<ChatDbContext> dbContextProvider,
    IUnitOfWorkManager unitOfWorkManager)
    : ISnowflakeNodeLeaseStore, ITransientDependency
{
    private const int MaxWorkers = 1024;

    public virtual async Task<SnowflakeLeaseGrant> AcquireAsync(
        string ownerInstance,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerInstance))
            throw new ArgumentException("Owner instance is required.", nameof(ownerInstance));
        if (leaseDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(leaseDuration), "Lease duration must be positive.");

        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable);
        var db = await dbContextProvider.GetDbContextAsync();
        var conn = db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
        {
            await conn.OpenAsync(cancellationToken);
        }

        var dbTx = db.Database.CurrentTransaction?.GetDbTransaction();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var leaseMs = (long)leaseDuration.TotalMilliseconds;
        var isSqlServer = db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true;
        var table = isSqlServer ? "[dbo].[Chat_SnowflakeNodeLease]" : "Chat_SnowflakeNodeLease";

        int? reusableId = null;
        long oldEpoch = 0;
        long oldReservedUntil = 0;

        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = dbTx;
            cmd.CommandText = isSqlServer
                ? $"SELECT TOP 1 WorkerId, LeaseEpoch, ReservedUntilUtcMs FROM {table} WITH (UPDLOCK, HOLDLOCK) WHERE IsReleased = 1 OR ReservedUntilUtcMs < @nowMs ORDER BY ReservedUntilUtcMs ASC, WorkerId ASC"
                : $"SELECT WorkerId, LeaseEpoch, ReservedUntilUtcMs FROM {table} WHERE IsReleased = 1 OR ReservedUntilUtcMs < @nowMs ORDER BY ReservedUntilUtcMs ASC, WorkerId ASC LIMIT 1";
            AddParam(cmd, "@nowMs", nowMs);

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                reusableId = reader.GetInt32(0);
                oldEpoch = reader.GetInt64(1);
                oldReservedUntil = reader.GetInt64(2);
            }
        }

        if (reusableId.HasValue)
        {
            var newEpoch = oldEpoch + 1;
            var reservedFrom = Math.Max(nowMs, oldReservedUntil + 1);
            var reservedUntil = reservedFrom + leaseMs;

            await using var updateCmd = conn.CreateCommand();
            updateCmd.Transaction = dbTx;
            updateCmd.CommandText =
                $"UPDATE {table} SET OwnerInstance = @owner, LeaseEpoch = @epoch, ReservedUntilUtcMs = @until, LastHeartbeatUtcMs = @nowMs, IsReleased = 0 WHERE WorkerId = @workerId AND LeaseEpoch = @oldEpoch";
            AddParam(updateCmd, "@owner", ownerInstance);
            AddParam(updateCmd, "@epoch", newEpoch);
            AddParam(updateCmd, "@until", reservedUntil);
            AddParam(updateCmd, "@nowMs", nowMs);
            AddParam(updateCmd, "@workerId", reusableId.Value);
            AddParam(updateCmd, "@oldEpoch", oldEpoch);

            var rows = await updateCmd.ExecuteNonQueryAsync(cancellationToken);
            if (rows != 1)
            {
                throw new InvalidOperationException("Failed to acquire Snowflake node lease due to concurrent modification.");
            }

            await uow.CompleteAsync(cancellationToken);
            return new SnowflakeLeaseGrant(reusableId.Value, newEpoch, reservedFrom, reservedUntil);
        }

        int nextWorkerId;
        await using (var maxCmd = conn.CreateCommand())
        {
            maxCmd.Transaction = dbTx;
            maxCmd.CommandText = $"SELECT COALESCE(MAX(WorkerId), -1) FROM {table}";
            var scalar = await maxCmd.ExecuteScalarAsync(cancellationToken);
            nextWorkerId = Convert.ToInt32(scalar) + 1;
        }

        if (nextWorkerId >= MaxWorkers)
        {
            throw new InvalidOperationException("All 1024 Snowflake WorkerId slots are currently leased.");
        }

        var firstReservedUntil = nowMs + leaseMs;
        await using (var insertCmd = conn.CreateCommand())
        {
            insertCmd.Transaction = dbTx;
            insertCmd.CommandText =
                $"INSERT INTO {table} (WorkerId, OwnerInstance, LeaseEpoch, ReservedUntilUtcMs, LastHeartbeatUtcMs, IsReleased) VALUES (@workerId, @owner, 1, @until, @nowMs, 0)";
            AddParam(insertCmd, "@workerId", nextWorkerId);
            AddParam(insertCmd, "@owner", ownerInstance);
            AddParam(insertCmd, "@until", firstReservedUntil);
            AddParam(insertCmd, "@nowMs", nowMs);
            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return new SnowflakeLeaseGrant(nextWorkerId, 1L, nowMs, firstReservedUntil);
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
        var conn = db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
        {
            await conn.OpenAsync(cancellationToken);
        }

        var dbTx = db.Database.CurrentTransaction?.GetDbTransaction();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var newUntil = nowMs + (long)leaseDuration.TotalMilliseconds;
        var isSqlServer = db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true;
        var table = isSqlServer ? "[dbo].[Chat_SnowflakeNodeLease]" : "Chat_SnowflakeNodeLease";

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = dbTx;
        cmd.CommandText =
            $"UPDATE {table} SET ReservedUntilUtcMs = CASE WHEN ReservedUntilUtcMs > @newUntil THEN ReservedUntilUtcMs ELSE @newUntil END, LastHeartbeatUtcMs = @nowMs WHERE WorkerId = @workerId AND LeaseEpoch = @epoch AND OwnerInstance = @owner AND IsReleased = 0";
        AddParam(cmd, "@newUntil", newUntil);
        AddParam(cmd, "@nowMs", nowMs);
        AddParam(cmd, "@workerId", workerId);
        AddParam(cmd, "@epoch", leaseEpoch);
        AddParam(cmd, "@owner", ownerInstance);

        var rows = await cmd.ExecuteNonQueryAsync(cancellationToken);
        if (rows != 1)
        {
            throw new InvalidOperationException($"Snowflake node lease renewal failed for WorkerId={workerId}, Epoch={leaseEpoch}.");
        }

        await uow.CompleteAsync(cancellationToken);
        return new SnowflakeLeaseGrant(workerId, leaseEpoch, nowMs, newUntil);
    }

    public virtual async Task ReleaseAsync(
        int workerId,
        long leaseEpoch,
        string ownerInstance,
        CancellationToken cancellationToken = default)
    {
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var db = await dbContextProvider.GetDbContextAsync();
        var conn = db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
        {
            await conn.OpenAsync(cancellationToken);
        }

        var dbTx = db.Database.CurrentTransaction?.GetDbTransaction();
        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var isSqlServer = db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true;
        var table = isSqlServer ? "[dbo].[Chat_SnowflakeNodeLease]" : "Chat_SnowflakeNodeLease";

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = dbTx;
        cmd.CommandText =
            $"UPDATE {table} SET IsReleased = 1, ReservedUntilUtcMs = CASE WHEN ReservedUntilUtcMs > @nowMs THEN ReservedUntilUtcMs ELSE @nowMs END, LastHeartbeatUtcMs = @nowMs WHERE WorkerId = @workerId AND LeaseEpoch = @epoch AND OwnerInstance = @owner";
        AddParam(cmd, "@nowMs", nowMs);
        AddParam(cmd, "@workerId", workerId);
        AddParam(cmd, "@epoch", leaseEpoch);
        AddParam(cmd, "@owner", ownerInstance);
        await cmd.ExecuteNonQueryAsync(cancellationToken);

        await uow.CompleteAsync(cancellationToken);
    }

    private static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }
}
