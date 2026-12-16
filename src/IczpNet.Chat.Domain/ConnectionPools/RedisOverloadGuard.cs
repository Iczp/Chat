using IczpNet.Chat.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Threading;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.ConnectionPools;

public interface IRedisOverloadGuard
{
    bool IsSheddingActive { get; }

    void RecordSuccess();

    bool TryRecordFailure(Exception exception);
}

/// <summary>
/// 无锁 Redis 过载熔断守卫：连续超时达到阈值后开启短时降级窗口，
/// 自动跳过非核心旁路（上下线好友广播、峰值统计等），保住核心消息收发。
/// </summary>
public class RedisOverloadGuard(
    IOptions<ChatOverloadOptions> options,
    ILogger<RedisOverloadGuard> logger) : IRedisOverloadGuard, ISingletonDependency
{
    private int _consecutiveFailures;
    private long _shedUntilUtcTicks;

    public bool IsSheddingActive
    {
        get
        {
            if (!options.Value.EnableLoadShedding)
            {
                return false;
            }

            var until = Interlocked.Read(ref _shedUntilUtcTicks);
            return until > DateTime.UtcNow.Ticks;
        }
    }

    public void RecordSuccess()
    {
        if (Volatile.Read(ref _consecutiveFailures) != 0)
        {
            Interlocked.Exchange(ref _consecutiveFailures, 0);
        }
    }

    public bool TryRecordFailure(Exception exception)
    {
        if (!IsRedisTransientOverload(exception))
        {
            return false;
        }

        if (!options.Value.EnableLoadShedding)
        {
            return true;
        }

        var failures = Interlocked.Increment(ref _consecutiveFailures);
        var threshold = Math.Max(1, options.Value.RedisCircuitBreakThreshold);
        if (failures >= threshold)
        {
            var durationSeconds = Math.Max(3, options.Value.RedisCircuitBreakSeconds);
            var newUntil = DateTime.UtcNow.AddSeconds(durationSeconds).Ticks;
            var prevUntil = Interlocked.Exchange(ref _shedUntilUtcTicks, newUntil);
            if (prevUntil < DateTime.UtcNow.Ticks)
            {
                logger.LogWarning(
                    exception,
                    "[RedisOverloadGuard] Shedding activated for {Seconds}s after {Failures} consecutive Redis failures.",
                    durationSeconds,
                    failures);
            }
        }

        return true;
    }

    private static bool IsRedisTransientOverload(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is RedisTimeoutException or RedisConnectionException or TimeoutException)
            {
                return true;
            }
        }
        return false;
    }
}
