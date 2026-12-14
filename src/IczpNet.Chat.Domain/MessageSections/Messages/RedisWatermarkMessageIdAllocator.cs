using System;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.RedisServices;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// 基于 Redis 8 Lua + SQL 水位表（Chat_IdWatermark）的联合原子发号器
/// 支持全局严格递增 Message.Id、同会话严格连续 SessionSeq 以及 Redis 清空/重启自动无损恢复
/// </summary>
[ExposeServices(typeof(IMessageNumberAllocator), typeof(RedisWatermarkMessageIdAllocator))]
public class RedisWatermarkMessageIdAllocator(
    IIdWatermarkRepository watermarkRepository)
    : RedisService, IMessageNumberAllocator, ISingletonDependency
{
    private const int ReserveThreshold = 10_000;
    private const int MaxAttempts = 8;

    private readonly SemaphoreSlim _globalGate = new(1, 1);
    private readonly SemaphoreSlim _sessionGate = new(1, 1);
    private int _backgroundExtendRunning;

    private string MessagesPrefix => $"{Options.Value.KeyPrefix}Messages:";
    public RedisKey GlobalIdStateKey => $"{MessagesPrefix}GlobalId:State";
    public RedisKey SessionSeqMetaKey(Guid sessionId) => $"{MessagesPrefix}SeqMeta:{sessionId}";

    private const string AllocateIdsOnlyLua = @"
local count = tonumber(ARGV[1])
if not count or count <= 0 then return {'ERR', 'INVALID_COUNT'} end
local currentStr = redis.call('HGET', KEYS[1], 'CurrentId')
local reservedStr = redis.call('HGET', KEYS[1], 'ReservedMaxId')
if not currentStr or not reservedStr then
    return {'ERR', 'NEED_INIT_GLOBAL'}
end
local currentId = tonumber(currentStr)
local reservedMaxId = tonumber(reservedStr)
if currentId + count > reservedMaxId then
    return {'ERR', 'NEED_RESERVE'}
end
local endId = redis.call('HINCRBY', KEYS[1], 'CurrentId', count)
local remaining = reservedMaxId - endId
return {'OK', tostring(endId), tostring(remaining)}";

    private const string AllocateBothLua = @"
local count = tonumber(ARGV[1])
if not count or count <= 0 then return {'ERR', 'INVALID_COUNT'} end
local currentStr = redis.call('HGET', KEYS[1], 'CurrentId')
local reservedStr = redis.call('HGET', KEYS[1], 'ReservedMaxId')
if not currentStr or not reservedStr then
    return {'ERR', 'NEED_INIT_GLOBAL'}
end
local maxSeqStr = redis.call('HGET', KEYS[2], 'MaxSeq')
if not maxSeqStr then
    return {'ERR', 'NEED_INIT_SESSION'}
end
local currentId = tonumber(currentStr)
local reservedMaxId = tonumber(reservedStr)
if currentId + count > reservedMaxId then
    return {'ERR', 'NEED_RESERVE'}
end
local endId = redis.call('HINCRBY', KEYS[1], 'CurrentId', count)
local endSeq = redis.call('HINCRBY', KEYS[2], 'MaxSeq', count)
local remaining = reservedMaxId - endId
return {'OK', tostring(endId), tostring(endSeq), tostring(remaining)}";

    private const string ExtendGlobalWatermarkLua = @"
local current = tonumber(redis.call('HGET', KEYS[1], 'CurrentId')) or 0
local reserved = tonumber(redis.call('HGET', KEYS[1], 'ReservedMaxId')) or 0
local startId = tonumber(ARGV[1])
local endId = tonumber(ARGV[2])
if reserved >= endId then
    return 0
end
local nextCurrent = (current > (startId - 1)) and current or (startId - 1)
redis.call('HSET', KEYS[1], 'CurrentId', tostring(nextCurrent), 'ReservedMaxId', tostring(endId))
redis.call('HINCRBY', KEYS[1], 'Epoch', 1)
return 1";

    private const string InitSessionMetaLua = @"
if redis.call('HEXISTS', KEYS[1], 'MaxSeq') == 1 then
    return 0
end
redis.call('HSET', KEYS[1], 'MaxSeq', ARGV[1], 'FlushedSeq', ARGV[2], 'LastMessageId', ARGV[3])
return 1";

    public async Task<(long StartMessageId, long EndMessageId)> AllocateMessageIdsAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var raw = (RedisResult[])await Database.ScriptEvaluateAsync(
                AllocateIdsOnlyLua,
                [GlobalIdStateKey],
                [count]);

            var status = raw[0].ToString();
            if (status == "OK")
            {
                var endId = long.Parse(raw[1].ToString());
                var remaining = long.Parse(raw[2].ToString());
                if (remaining < ReserveThreshold)
                {
                    TriggerBackgroundExtend();
                }
                return (endId - count + 1, endId);
            }

            var code = raw.Length > 1 ? raw[1].ToString() : "UNKNOWN";
            if (code is "NEED_INIT_GLOBAL" or "NEED_RESERVE")
            {
                await EnsureGlobalWatermarkAsync(count, cancellationToken);
                continue;
            }

            throw new InvalidOperationException($"Redis global message ID allocation failed: {code}");
        }

        throw new InvalidOperationException($"Exceeded {MaxAttempts} attempts allocating Redis global message IDs.");
    }

    public async Task<MessageNumberAllocation> AllocateBatchAsync(
        Guid sessionId,
        int count,
        Func<CancellationToken, Task<SessionSeqBaseline>> loadSessionBaselineAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentNullException.ThrowIfNull(loadSessionBaselineAsync);

        var seqKey = SessionSeqMetaKey(sessionId);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var raw = (RedisResult[])await Database.ScriptEvaluateAsync(
                AllocateBothLua,
                [GlobalIdStateKey, seqKey],
                [count]);

            var status = raw[0].ToString();
            if (status == "OK")
            {
                var endId = long.Parse(raw[1].ToString());
                var endSeq = long.Parse(raw[2].ToString());
                var remaining = long.Parse(raw[3].ToString());
                if (remaining < ReserveThreshold)
                {
                    TriggerBackgroundExtend();
                }
                return new MessageNumberAllocation(
                    endId - count + 1,
                    endId,
                    endSeq - count + 1,
                    endSeq);
            }

            var code = raw.Length > 1 ? raw[1].ToString() : "UNKNOWN";
            if (code is "NEED_INIT_GLOBAL" or "NEED_RESERVE")
            {
                await EnsureGlobalWatermarkAsync(count, cancellationToken);
                continue;
            }

            if (code == "NEED_INIT_SESSION")
            {
                await EnsureSessionMetaAsync(seqKey, loadSessionBaselineAsync, cancellationToken);
                continue;
            }

            throw new InvalidOperationException($"Redis batch number allocation failed: {code}");
        }

        throw new InvalidOperationException($"Exceeded {MaxAttempts} attempts allocating Redis message numbers for session {sessionId}.");
    }

    private async Task EnsureGlobalWatermarkAsync(int minNeeded, CancellationToken cancellationToken)
    {
        await _globalGate.WaitAsync(cancellationToken);
        try
        {
            var step = Math.Max(IdWatermark.DefaultStepSize, minNeeded);
            var range = await watermarkRepository.ReserveRangeAsync(IdWatermark.MessageIdKey, step, cancellationToken);
            await Database.ScriptEvaluateAsync(
                ExtendGlobalWatermarkLua,
                [GlobalIdStateKey],
                [range.StartId, range.EndId]);

            Logger.LogInformation(
                "Reserved Redis global message ID watermark range [{StartId}..{EndId}]",
                range.StartId,
                range.EndId);
        }
        finally
        {
            _globalGate.Release();
        }
    }

    private async Task EnsureSessionMetaAsync(
        RedisKey seqKey,
        Func<CancellationToken, Task<SessionSeqBaseline>> loadSessionBaselineAsync,
        CancellationToken cancellationToken)
    {
        await _sessionGate.WaitAsync(cancellationToken);
        try
        {
            if (await Database.HashExistsAsync(seqKey, "MaxSeq"))
            {
                return;
            }

            var baseline = await loadSessionBaselineAsync(cancellationToken);
            await Database.ScriptEvaluateAsync(
                InitSessionMetaLua,
                [seqKey],
                [baseline.MaxSeq, baseline.FlushedSeq, baseline.LastMessageId]);
        }
        finally
        {
            _sessionGate.Release();
        }
    }

    private void TriggerBackgroundExtend()
    {
        if (Interlocked.CompareExchange(ref _backgroundExtendRunning, 1, 0) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await EnsureGlobalWatermarkAsync(IdWatermark.DefaultStepSize, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Proactive background global ID watermark extension failed.");
            }
            finally
            {
                Interlocked.Exchange(ref _backgroundExtendRunning, 0);
            }
        });
    }
}
