using System;
using System.Globalization;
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
local remStr = redis.call('HGET', KEYS[1], 'Remaining')
if not currentStr or not remStr or string.find(currentStr, '[^0-9]') then
    return {'ERR', 'NEED_INIT_GLOBAL'}
end
local rem = tonumber(remStr)
if not rem or rem < count then
    return {'ERR', 'NEED_RESERVE'}
end
local newRem = redis.call('HINCRBY', KEYS[1], 'Remaining', -count)
redis.call('HINCRBY', KEYS[1], 'CurrentId', count)
local endIdStr = redis.call('HGET', KEYS[1], 'CurrentId')
return {'OK', endIdStr, tostring(newRem)}";

    private const string AllocateBothLua = @"
local count = tonumber(ARGV[1])
if not count or count <= 0 then return {'ERR', 'INVALID_COUNT'} end
local currentStr = redis.call('HGET', KEYS[1], 'CurrentId')
local remStr = redis.call('HGET', KEYS[1], 'Remaining')
if not currentStr or not remStr or string.find(currentStr, '[^0-9]') then
    return {'ERR', 'NEED_INIT_GLOBAL'}
end
local maxSeqStr = redis.call('HGET', KEYS[2], 'MaxSeq')
if not maxSeqStr then
    return {'ERR', 'NEED_INIT_SESSION'}
end
local rem = tonumber(remStr)
if not rem or rem < count then
    return {'ERR', 'NEED_RESERVE'}
end
local newRem = redis.call('HINCRBY', KEYS[1], 'Remaining', -count)
redis.call('HINCRBY', KEYS[1], 'CurrentId', count)
local endIdStr = redis.call('HGET', KEYS[1], 'CurrentId')
local endSeq = redis.call('HINCRBY', KEYS[2], 'MaxSeq', count)
return {'OK', endIdStr, tostring(endSeq), tostring(newRem)}";

    private const string ExtendGlobalWatermarkLua = @"
local function u64_gte(a, b)
    if string.len(a) ~= string.len(b) then
        return string.len(a) > string.len(b)
    end
    return a >= b
end
local current = redis.call('HGET', KEYS[1], 'CurrentId')
local reserved = redis.call('HGET', KEYS[1], 'ReservedMaxId')
local remStr = redis.call('HGET', KEYS[1], 'Remaining')
local prevEnd = ARGV[1]
local endId = ARGV[2]
local stepStr = ARGV[3]
if reserved and remStr and not string.find(reserved, '[^0-9]') and u64_gte(reserved, endId) then
    return 0
end
local nextCurrent = prevEnd
if current and not string.find(current, '[^0-9]') and u64_gte(current, prevEnd) then
    nextCurrent = current
end
redis.call('HSET', KEYS[1], 'CurrentId', nextCurrent, 'ReservedMaxId', endId, 'Remaining', stepStr)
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
            var evalResult = Database == null
                ? null
                : await Database.ScriptEvaluateAsync(
                    AllocateIdsOnlyLua,
                    [GlobalIdStateKey],
                    [count]);
            var raw = evalResult == null ? null : (RedisResult[])evalResult;
            if (raw == null)
            {
                var directRange = await watermarkRepository.ReserveRangeAsync(IdWatermark.MessageIdKey, count, cancellationToken);
                return (directRange.StartId, directRange.EndId);
            }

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
            var actualStep = range.EndId - range.StartId + 1;
            await Database.ScriptEvaluateAsync(
                ExtendGlobalWatermarkLua,
                [GlobalIdStateKey],
                [
                    (range.StartId - 1).ToString(CultureInfo.InvariantCulture),
                    range.EndId.ToString(CultureInfo.InvariantCulture),
                    actualStep.ToString(CultureInfo.InvariantCulture)
                ]);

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
