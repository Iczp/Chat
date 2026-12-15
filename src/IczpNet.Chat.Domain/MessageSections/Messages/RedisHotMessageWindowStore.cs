using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.RedisServices;
using StackExchange.Redis;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.MessageSections.Messages;

public readonly record struct SessionSeqWatermark(
    bool Exists,
    long FlushedSeq,
    long MaxSeq,
    long LastMessageId);

public interface IHotMessageWindowStore
{
    Task<(long Id, long SessionSeq)?> TryGetByClientMessageIdAsync(
        Guid sessionId,
        Guid? senderSessionUnitId,
        string clientMessageId,
        CancellationToken cancellationToken = default);

    Task ProjectAsync(Guid sessionId, IReadOnlyList<MessageCacheItem> items, long flushed, CancellationToken token);

    Task<SessionSeqWatermark> GetWatermarkAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MessageCacheItem>> CommitHotBatchAsync(
        Guid sessionId,
        IReadOnlyList<MessageCacheItem> items,
        Func<CancellationToken, Task<SessionSeqBaseline>> loadSessionBaselineAsync,
        CancellationToken cancellationToken = default);

    Task<Dictionary<long, MessageCacheItem>> GetHotRangeAsync(
        Guid sessionId,
        long fromSeq,
        long toSeq,
        CancellationToken cancellationToken = default);

    Task<Dictionary<long, MessageCacheItem>> GetHotByIdsAsync(
        IReadOnlyList<long> messageIds,
        CancellationToken cancellationToken = default);

    Task MarkHotRollbackedAsync(
        Guid sessionId,
        long messageId,
        long sessionSeq,
        DateTime rollbackTime,
        CancellationToken cancellationToken = default);

    Task AdvanceFlushedSeqAsync(
        Guid sessionId,
        long flushedSeq,
        long lastMessageId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 基于 Redis 8（HSET 多字段 + HPEXPIRE 字段级 TTL + UNLINK）的热消息窗口存储
/// 未落 SQL Server 前的条目绝不设置 TTL 或淘汰，落库后对已落库条目设置 24h 字段级过期
/// </summary>
public class RedisHotMessageWindowStore(
    IMessageNumberAllocator numberAllocator)
    : RedisService, IHotMessageWindowStore, ISingletonDependency
{
    private const long FlushedFieldTtlMs = 24L * 60 * 60 * 1000;
    private const int HotIdTtlSeconds = 24 * 60 * 60;

    private string MessagesPrefix => $"{Options.Value.KeyPrefix}Messages:";
    public RedisKey SeqMetaKey(Guid sessionId) => $"{MessagesPrefix}SeqMeta:{sessionId}";
    public RedisKey SeqWindowKey(Guid sessionId) => $"{MessagesPrefix}SeqWindow:{sessionId}";
    public RedisKey ClientDedupKey(Guid sessionId) => $"{MessagesPrefix}ClientDedup:{sessionId}";
    public RedisKey HotByIdKey(long messageId) => $"{MessagesPrefix}HotById:{messageId}";

    // Projection only. Never allocate a second ID or rely on cache presence for idempotency.
    private const string ProjectLua = @"
local flushed = math.max(tonumber(redis.call('HGET',KEYS[1],'FlushedSeq')) or 0, tonumber(ARGV[1]))
local head = tonumber(redis.call('HGET',KEYS[1],'MaxSeq')) or 0
redis.call('HSET',KEYS[1],'FlushedSeq',flushed)
redis.call('HSET',KEYS[1],'Journaled',1)
for i=2,#ARGV,3 do
    local seq = tonumber(ARGV[i])
    if seq > flushed then
        redis.call('HSETNX',KEYS[2],ARGV[i],ARGV[i+2])
        redis.call('SET',KEYS[2+(i+1)/3],ARGV[i+2],'EX',86400,'NX')
    end
    if seq > head then
        head = seq
        redis.call('HSET',KEYS[1],'MaxSeq',ARGV[i])
        redis.call('HSET',KEYS[1],'LastMessageId',ARGV[i+1])
    end
end
return 1";

    public async Task ProjectAsync(Guid sessionId, IReadOnlyList<MessageCacheItem> items, long flushed, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var args = new List<RedisValue> { flushed };
        var keys = new List<RedisKey> { SeqMetaKey(sessionId), SeqWindowKey(sessionId) };
        foreach (var item in items)
        {
            keys.Add(HotByIdKey(item.Id));
            args.Add(item.SessionSeq);
            args.Add(item.Id);
            args.Add(JsonSerializer.Serialize(item));
        }
        await Database.ScriptEvaluateAsync(ProjectLua, keys.ToArray(), args.ToArray());
    }

    private const string CommitSeqWindowLua = @"
-- KEYS[1] = SeqMeta:{sessionId}
-- KEYS[2] = SeqWindow:{sessionId}
-- KEYS[3] = ClientDedup:{sessionId}
-- ARGV[1] = dedupTtlMs
-- ARGV[2] = lastMessageId
-- ARGV[3..] = triplets (seq, json, dedupField, dedupValue)
local pairsWindow = {}
local pairsDedup = {}
local dedupFields = {}
for i = 3, #ARGV, 4 do
    local seq = ARGV[i]
    local json = ARGV[i + 1]
    local dedupField = ARGV[i + 2]
    local dedupVal = ARGV[i + 3]
    pairsWindow[#pairsWindow + 1] = seq
    pairsWindow[#pairsWindow + 1] = json
    if dedupField ~= '' then
        pairsDedup[#pairsDedup + 1] = dedupField
        pairsDedup[#pairsDedup + 1] = dedupVal
        dedupFields[#dedupFields + 1] = dedupField
    end
end
if #pairsWindow > 0 then
    redis.call('HSET', KEYS[2], unpack(pairsWindow))
end
if #pairsDedup > 0 then
    redis.call('HSET', KEYS[3], unpack(pairsDedup))
    redis.call('HPEXPIRE', KEYS[3], ARGV[1], 'FIELDS', #dedupFields, unpack(dedupFields))
end
if tonumber(ARGV[2]) > 0 then
    local lastSeq = tonumber(ARGV[#ARGV-3])
    if lastSeq >= (tonumber(redis.call('HGET', KEYS[1], 'MaxSeq')) or 0) then
        redis.call('HSET', KEYS[1], 'LastMessageId', ARGV[2])
    end
end
return 1";

    private const string AdvanceFlushedLua = @"
-- KEYS[1] = SeqMeta:{sessionId}
-- KEYS[2] = SeqWindow:{sessionId}
-- ARGV[1] = flushedSeq
-- ARGV[2] = lastMessageId
-- ARGV[3] = ttlMs
-- ARGV[4..] = flushed seq fields to expire
local cur = tonumber(redis.call('HGET', KEYS[1], 'FlushedSeq')) or 0
local nextFlushed = tonumber(ARGV[1])
if nextFlushed > cur then
    redis.call('HSET', KEYS[1], 'FlushedSeq', tostring(nextFlushed))
end
if tonumber(ARGV[2]) > 0 then
    local curMax = tonumber(redis.call('HGET', KEYS[1], 'MaxSeq')) or 0
    if nextFlushed >= curMax and nextFlushed >= cur then
        redis.call('HSET', KEYS[1], 'MaxSeq', ARGV[1])
        redis.call('HSET', KEYS[1], 'LastMessageId', ARGV[2])
    end
end
if #ARGV >= 4 then
    if redis.call('HEXISTS',KEYS[1],'Journaled') == 1 then
        redis.call('HDEL', KEYS[2], unpack(ARGV, 4))
    else
        redis.call('HPEXPIRE', KEYS[2], ARGV[3], 'FIELDS', #ARGV - 3, unpack(ARGV, 4))
    end
end
return 1";

    public async Task<(long Id, long SessionSeq)?> TryGetByClientMessageIdAsync(
        Guid sessionId,
        Guid? senderSessionUnitId,
        string clientMessageId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(clientMessageId)) return null;
        var val = await Database.HashGetAsync(ClientDedupKey(sessionId), $"{senderSessionUnitId}:{clientMessageId}");
        if (val.IsNull) return null;
        var parts = val.ToString().Split(':');
        if (parts.Length == 2 && long.TryParse(parts[0], out var id) && long.TryParse(parts[1], out var seq))
        {
            return (id, seq);
        }
        return null;
    }

    public async Task<SessionSeqWatermark> GetWatermarkAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var values = await Database.HashGetAsync(SeqMetaKey(sessionId), ["FlushedSeq", "MaxSeq", "LastMessageId"]);
        if (values[1].IsNull)
        {
            return new SessionSeqWatermark(false, 0, 0, 0);
        }

        var flushed = values[0].IsNull ? 0L : (long)values[0];
        var maxSeq = (long)values[1];
        var lastId = values[2].IsNull ? 0L : (long)values[2];
        return new SessionSeqWatermark(true, flushed, maxSeq, lastId);
    }

    public async Task<IReadOnlyList<MessageCacheItem>> CommitHotBatchAsync(
        Guid sessionId,
        IReadOnlyList<MessageCacheItem> items,
        Func<CancellationToken, Task<SessionSeqBaseline>> loadSessionBaselineAsync,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0) return [];

        // Check per-sender clientMessageId dedup first.
        var dedupKey = ClientDedupKey(sessionId);
        var dedupFields = items
            .Select(x => string.IsNullOrWhiteSpace(x.ClientMessageId)
                ? RedisValue.Null
                : (RedisValue)$"{x.SenderSessionUnitId}:{x.ClientMessageId}")
            .ToArray();

        var existingMap = new Dictionary<int, (long Id, long Seq)>();
        var nonEmptyIndices = dedupFields
            .Select((f, idx) => (f, idx))
            .Where(t => !t.f.IsNull)
            .ToArray();
        if (nonEmptyIndices.Length > 0)
        {
            var hits = await Database.HashGetAsync(dedupKey, nonEmptyIndices.Select(t => t.f).ToArray());
            for (var i = 0; i < nonEmptyIndices.Length; i++)
            {
                if (!hits[i].IsNull)
                {
                    var parts = hits[i].ToString().Split(':');
                    if (parts.Length == 2 && long.TryParse(parts[0], out var id) && long.TryParse(parts[1], out var seq))
                    {
                        existingMap[nonEmptyIndices[i].idx] = (id, seq);
                    }
                }
            }
        }

        var newIndices = Enumerable.Range(0, items.Count).Where(i => !existingMap.ContainsKey(i)).ToList();
        var alloc = newIndices.Count > 0
            ? await numberAllocator.AllocateBatchAsync(sessionId, newIndices.Count, loadSessionBaselineAsync, cancellationToken)
            : default;

        var scriptArgs = new List<RedisValue> { FlushedFieldTtlMs };
        var lastId = 0L;
        var batch = Database.CreateBatch();
        var hotIdTasks = new List<Task>();

        var nextId = alloc.StartMessageId;
        var nextSeq = alloc.StartSessionSeq;
        var result = new List<MessageCacheItem>(items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (existingMap.TryGetValue(i, out var dup))
            {
                item.Id = dup.Id;
                item.SessionSeq = dup.Seq;
                result.Add(item);
                continue;
            }

            item.Id = nextId++;
            item.SessionSeq = nextSeq++;
            lastId = item.Id;

            var json = JsonSerializer.Serialize(item);
            var df = dedupFields[i].IsNull ? "" : dedupFields[i].ToString();
            var dv = $"{item.Id}:{item.SessionSeq}";

            scriptArgs.Add(item.SessionSeq);
            scriptArgs.Add(json);
            scriptArgs.Add(df);
            scriptArgs.Add(dv);

            hotIdTasks.Add(batch.StringSetAsync(HotByIdKey(item.Id), json, TimeSpan.FromSeconds(HotIdTtlSeconds)));
            result.Add(item);
        }

        scriptArgs.Insert(1, lastId);
        if (newIndices.Count > 0)
        {
            await Database.ScriptEvaluateAsync(
                CommitSeqWindowLua,
                [SeqMetaKey(sessionId), SeqWindowKey(sessionId), dedupKey],
                scriptArgs.ToArray());
            batch.Execute();
            await Task.WhenAll(hotIdTasks);
        }

        return result;
    }

    public async Task<Dictionary<long, MessageCacheItem>> GetHotRangeAsync(
        Guid sessionId,
        long fromSeq,
        long toSeq,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new Dictionary<long, MessageCacheItem>();
        if (toSeq < fromSeq) return result;

        var fields = new List<RedisValue>((int)Math.Min(500, toSeq - fromSeq + 1));
        for (var s = fromSeq; s <= toSeq && fields.Count < 500; s++)
        {
            fields.Add(s);
        }

        var values = await Database.HashGetAsync(SeqWindowKey(sessionId), fields.ToArray());
        for (var i = 0; i < fields.Count; i++)
        {
            if (values[i].IsNull) continue;
            var item = JsonSerializer.Deserialize<MessageCacheItem>(values[i].ToString());
            if (item != null)
            {
                result[(long)fields[i]] = item;
            }
        }
        return result;
    }

    public async Task<Dictionary<long, MessageCacheItem>> GetHotByIdsAsync(
        IReadOnlyList<long> messageIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new Dictionary<long, MessageCacheItem>();
        if (messageIds.Count == 0) return result;

        var keys = messageIds.Select(HotByIdKey).ToArray();
        var values = await Database.StringGetAsync(keys);
        for (var i = 0; i < messageIds.Count; i++)
        {
            if (values[i].IsNull) continue;
            var item = JsonSerializer.Deserialize<MessageCacheItem>(values[i].ToString());
            if (item != null)
            {
                result[messageIds[i]] = item;
            }
        }
        return result;
    }

    public async Task MarkHotRollbackedAsync(
        Guid sessionId,
        long messageId,
        long sessionSeq,
        DateTime rollbackTime,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var raw = await Database.HashGetAsync(SeqWindowKey(sessionId), sessionSeq);
        if (raw.IsNull) return;
        var item = JsonSerializer.Deserialize<MessageCacheItem>(raw.ToString());
        if (item == null) return;

        item.IsRollbacked = true;
        item.RollbackTime = rollbackTime;
        item.Content = null;
        item.QuoteMessage = null;
        var updatedJson = JsonSerializer.Serialize(item);

        await Database.HashSetAsync(SeqWindowKey(sessionId), [new HashEntry(sessionSeq, updatedJson)]);
        await Database.StringSetAsync(HotByIdKey(messageId), updatedJson, TimeSpan.FromSeconds(HotIdTtlSeconds));
    }

    public async Task AdvanceFlushedSeqAsync(
        Guid sessionId,
        long flushedSeq,
        long lastMessageId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var args = new List<RedisValue> { flushedSeq, lastMessageId, FlushedFieldTtlMs };
        // Mark the flushed range for 24h field-level TTL expiration.
        var startExpire = Math.Max(1, flushedSeq - 499);
        for (var s = startExpire; s <= flushedSeq; s++)
        {
            args.Add(s);
        }

        await Database.ScriptEvaluateAsync(
            AdvanceFlushedLua,
            [SeqMetaKey(sessionId), SeqWindowKey(sessionId)],
            args.ToArray());
    }
}
