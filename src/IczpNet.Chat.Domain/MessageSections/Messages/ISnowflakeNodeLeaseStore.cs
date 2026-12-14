using System;
using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// Snowflake 节点租约授予结果
/// </summary>
public sealed record SnowflakeLeaseGrant(
    int WorkerId,
    long LeaseEpoch,
    long ReservedFromUtcMs,
    long ReservedUntilUtcMs);

/// <summary>
/// Snowflake 节点原子租约存储契约（S32）
/// </summary>
public interface ISnowflakeNodeLeaseStore
{
    /// <summary>
    /// 原子授予一个可用节点及不重叠时间区间
    /// </summary>
    Task<SnowflakeLeaseGrant> AcquireAsync(
        string ownerInstance,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 核对代次并续租时间上界
    /// </summary>
    Task<SnowflakeLeaseGrant> RenewAsync(
        int workerId,
        long leaseEpoch,
        string ownerInstance,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 优雅停机归还节点租约（保留已使用时间上界，新实例只能从上界之后开始）
    /// </summary>
    Task ReleaseAsync(
        int workerId,
        long leaseEpoch,
        string ownerInstance,
        CancellationToken cancellationToken = default);
}
