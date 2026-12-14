using System;
using System.Threading;
using IczpNet.Chat.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// 基于 Snowflake（41 位 UTC 相对毫秒 + 10 位节点 + 12 位毫秒内序列）的消息 ID 生成器
/// </summary>
public class SnowflakeMessageIdGenerator : IMessageIdGenerator, ISingletonDependency
{
    private const int WorkerBits = 10;
    private const int SequenceBits = 12;
    private const int MaxWorkerId = (1 << WorkerBits) - 1;
    private const long MaxSequence = (1L << SequenceBits) - 1;
    private const int WorkerShift = SequenceBits;
    private const int TimestampShift = WorkerBits + SequenceBits;

    private readonly object _gate = new();
    private readonly long _epochMs;
    private readonly long _maxBackwardDriftMs;
    private readonly Func<long> _utcNowMsProvider;

    private int _workerId;
    private long _leaseEpoch;
    private long? _leaseUpperBoundUtcMs;
    private bool _leaseRevoked;
    private long _lastTimestamp = -1L;
    private long _sequence;

    [ActivatorUtilitiesConstructor]
    public SnowflakeMessageIdGenerator(IOptions<MessageSnowflakeOptions> options)
        : this(options.Value, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
    {
    }

    public SnowflakeMessageIdGenerator(MessageSnowflakeOptions options, Func<long> utcNowMsProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(utcNowMsProvider);

        ValidateWorkerId(options.WorkerId);

        if (options.MaxBackwardDriftMs < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options.MaxBackwardDriftMs),
                "MaxBackwardDriftMs must be non-negative.");
        }

        _epochMs = new DateTimeOffset(DateTime.SpecifyKind(options.EpochUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
        _workerId = options.WorkerId;
        _maxBackwardDriftMs = options.MaxBackwardDriftMs;
        _leaseUpperBoundUtcMs = options.LeaseUpperBoundUtcMs;
        _utcNowMsProvider = utcNowMsProvider;
    }

    public void ApplyLease(int workerId, long leaseEpoch, long reservedFromUtcMs, long reservedUntilUtcMs)
    {
        ValidateWorkerId(workerId);
        lock (_gate)
        {
            if (reservedFromUtcMs > reservedUntilUtcMs)
                throw new ArgumentOutOfRangeException(nameof(reservedUntilUtcMs));
            if (leaseEpoch < _leaseEpoch)
            {
                throw new InvalidOperationException(
                    $"Cannot apply stale lease epoch {leaseEpoch} (current {_leaseEpoch}).");
            }

            _workerId = workerId;
            _leaseEpoch = leaseEpoch;
            _leaseUpperBoundUtcMs = reservedUntilUtcMs;
            _leaseRevoked = false;

            var minRelative = reservedFromUtcMs - _epochMs;
            if (minRelative > _lastTimestamp)
            {
                _lastTimestamp = minRelative;
                _sequence = 0L;
            }
        }
    }

    public void RevokeLease()
    {
        lock (_gate)
        {
            _leaseRevoked = true;
        }
    }

    private static void ValidateWorkerId(int workerId)
    {
        if (workerId is < 0 or > MaxWorkerId)
        {
            throw new ArgumentOutOfRangeException(nameof(workerId),
                $"Snowflake WorkerId must be between 0 and {MaxWorkerId}.");
        }
    }

    public long NextId()
    {
        lock (_gate)
        {
            var nowMs = _utcNowMsProvider();
            ValidateLeaseUpperBound(nowMs);

            var currentRelative = nowMs - _epochMs;
            if (currentRelative < 0)
            {
                throw new InvalidOperationException("Current UTC time is earlier than configured Snowflake epoch.");
            }

            if (currentRelative < _lastTimestamp)
            {
                var drift = _lastTimestamp - currentRelative;
                if (drift > _maxBackwardDriftMs)
                {
                    throw new InvalidOperationException(
                        $"Clock moved backwards by {drift} ms, exceeding tolerance {_maxBackwardDriftMs} ms.");
                }

                // Small NTP drift within tolerance: advance logically using _lastTimestamp.
                currentRelative = _lastTimestamp;
            }

            // Publish state only after validation. A failed wait must not wrap the
            // sequence back to zero in a millisecond that is already exhausted.
            var sequence = currentRelative == _lastTimestamp ? _sequence + 1 : 0L;
            if (sequence > MaxSequence)
            {
                currentRelative = WaitNextMillisecond(_lastTimestamp);
                sequence = 0;
            }

            ValidateLeaseUpperBound(_epochMs + currentRelative);
            if (currentRelative >= (1L << 41))
                throw new InvalidOperationException("Snowflake timestamp exhausted.");
            if (currentRelative == 0 && _workerId == 0 && sequence == 0)
                sequence = 1;
            _sequence = sequence;
            _lastTimestamp = currentRelative;
            return (currentRelative << TimestampShift)
                   | ((long)_workerId << WorkerShift)
                   | _sequence;
        }
    }

    private long WaitNextMillisecond(long lastTimestamp)
    {
        var started = Environment.TickCount64;
        var relative = _utcNowMsProvider() - _epochMs;
        while (relative <= lastTimestamp)
        {
            var drift = lastTimestamp - relative;
            if (drift > _maxBackwardDriftMs)
            {
                throw new InvalidOperationException(
                    $"Clock moved backwards by {drift} ms while waiting next millisecond.");
            }

            if (Environment.TickCount64 - started >= 1000)
                throw new InvalidOperationException("Snowflake clock did not advance.");
            Thread.Yield();
            var nowMs = _utcNowMsProvider();
            ValidateLeaseUpperBound(nowMs);
            relative = nowMs - _epochMs;
        }

        return relative;
    }

    private void ValidateLeaseUpperBound(long utcNowMs)
    {
        if (_leaseRevoked)
        {
            throw new InvalidOperationException("Snowflake generator lease has been revoked.");
        }

        if (_leaseUpperBoundUtcMs.HasValue && utcNowMs > _leaseUpperBoundUtcMs.Value)
        {
            throw new InvalidOperationException(
                $"Snowflake generator lease expired at {_leaseUpperBoundUtcMs.Value} (current {utcNowMs}).");
        }
    }
}
