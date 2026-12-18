using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

public partial class MessageManager
{
    private sealed record PendingMessage(Message Message, IContentEntity Content, SessionUnitCacheItem Sender,
        SessionUnitSenderInfo Snapshot, CancellationToken Cancellation, long PreparationMs);

    private sealed class MessageBatch
    {
        public string BatchId { get; } = Guid.NewGuid().ToString("N")[..8];
        public long CreatedTimestamp { get; } = Stopwatch.GetTimestamp();
        public List<PendingMessage> Items { get; } = [];
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Sealed { get; set; }
    }

    // Coalesce locally only. The SQL session row and unique indexes serialize different hosts.
    private const int MaxBatchSize = 64;
    private static readonly object BatchGate = new();
    private static readonly Dictionary<(Guid? Tenant, Guid Session, bool Authenticated), MessageBatch> Tails = [];

    private async Task EnqueueMessageAsync(Guid sessionId, PendingMessage item, IUnitOfWork uow)
    {
        var key = (CurrentTenant.Id, sessionId, item.Message.CreatorId.HasValue);
        MessageBatch batch;
        Task predecessor = null;
        PendingMessage duplicateItem = null;
        lock (BatchGate)
        {
            if (!Tails.TryGetValue(key, out batch) || batch.Sealed)
            {
                predecessor = batch?.Released.Task ?? Task.Delay(12);
                Tails[key] = batch = new MessageBatch();
            }

            if (!string.IsNullOrEmpty(item.Message.ClientMessageId))
            {
                duplicateItem = batch.Items.FirstOrDefault(x =>
                    x.Sender.Id == item.Sender.Id &&
                    string.Equals(x.Message.ClientMessageId, item.Message.ClientMessageId, StringComparison.Ordinal));
            }

            if (duplicateItem == null)
            {
                batch.Items.Add(item);
                if (batch.Items.Count >= MaxBatchSize) batch.Sealed = true;
            }
        }

        if (duplicateItem != null)
        {
            await batch.Completion.Task;
            item.Message.SetId(duplicateItem.Message.Id);
            item.Message.SetSessionSeq(duplicateItem.Message.SessionSeq);
            return;
        }

        if (predecessor != null)
        {
            var releasedEarly = false;
            void ReleaseNextBatch()
            {
                if (releasedEarly) return;
                releasedEarly = true;
                lock (BatchGate)
                {
                    if (Tails[key] == batch) Tails.Remove(key);
                }
                batch.Released.TrySetResult();
            }

            // Keep accepting requests for the next transaction while this session's
            // previous writer is busy. A failed predecessor must not poison the queue.
            try
            {
                await predecessor;
                var waitPredecessorMs = (long)Stopwatch.GetElapsedTime(batch.CreatedTimestamp).TotalMilliseconds;
                lock (BatchGate) batch.Sealed = true;
                await PersistMessagesAsync(sessionId, batch.Items, uow, batchId: batch.BatchId,
                    waitPredecessorMs: waitPredecessorMs, releasePredecessor: ReleaseNextBatch);
                batch.Completion.SetResult();
            }
            catch (Exception ex)
            {
                batch.Completion.SetException(ex);
            }
            finally
            {
                ReleaseNextBatch();
            }
        }
        await batch.Completion.Task;
    }

    private async Task PersistMessagesAsync(Guid sessionId, List<PendingMessage> items,
        IUnitOfWork ownedUnit, bool cleanupOnRollback = false, string batchId = null, long waitPredecessorMs = 0,
        Action releasePredecessor = null)
    {
        batchId ??= Guid.NewGuid().ToString("N")[..8];
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(items.Select(x => x.Cancellation).ToArray());
        var token = cancellation.Token;
        var timer = Stopwatch.StartNew();
        var first = items[0];
        var last = items[^1].Message;
        long? committed = null;
        ownedUnit?.OnCompleted(() =>
        {
            committed = timer.ElapsedMilliseconds;
            return Task.CompletedTask;
        });
        token.ThrowIfCancellationRequested();
        if (ownedUnit != null)
        {
            ownedUnit.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
        }
        if (TryCanUseAsyncHotWindow(items, cleanupOnRollback))
        {
            var wm = await HotMessageWindowStore.GetWatermarkAsync(sessionId, token);
            if (!wm.Exists || (wm.MaxSeq - wm.FlushedSeq) <= 10_000)
            {
                await PersistMessagesHotWindowAsync(sessionId, items, ownedUnit, batchId, waitPredecessorMs, timer, token, releasePredecessor);
                return;
            }
            Logger.LogWarning("Hot window backpressure triggered for session {SessionId} (MaxSeq={MaxSeq}, FlushedSeq={FlushedSeq}); falling back to sync SQL.",
                sessionId, wm.MaxSeq, wm.FlushedSeq);
        }
        using var fallbackSqlUow = UnitOfWorkManager.Current?.Options.IsTransactional == true
            ? null
            : UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        if (fallbackSqlUow != null)
        {
            fallbackSqlUow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
        }
        var effectiveSqlUnit = fallbackSqlUow ?? ownedUnit;
        long upper;
        var usedRedisBatchSeq = false;
        if (Config?.EnableAsyncHotWindow == true && items.All(x => x.Message.Id <= 0))
        {
            // Keep sync fallback SessionSeq continuous with the Redis watermark when hot window is enabled.
            var alloc = await MessageNumberAllocator.AllocateBatchAsync(
                sessionId,
                items.Count,
                async ct =>
                {
                    var session = await SessionRepository.GetAsync(sessionId, includeDetails: false, cancellationToken: ct);
                    return new SessionSeqBaseline(session.LastMessageSeq, session.LastMessageSeq, session.LastMessageId ?? 0L);
                },
                token);
            for (var i = 0; i < items.Count; i++)
            {
                items[i].Message.SetId(alloc.StartMessageId + i);
                items[i].Message.SetSessionSeq(alloc.StartSessionSeq + i);
            }
            upper = alloc.EndSessionSeq;
            usedRedisBatchSeq = true;
        }
        else
        {
            if (items.Any(x => x.Message.Id <= 0))
            {
                var (startId, _) = await MessageNumberAllocator.AllocateMessageIdsAsync(items.Count, token);
                for (var i = 0; i < items.Count; i++)
                {
                    if (items[i].Message.Id <= 0)
                    {
                        items[i].Message.SetId(startId + i);
                    }
                }
            }
            var allPreassignedIds = items.All(x => x.Message.Id > 0);
            if (items.Count > 1 && allPreassignedIds)
            {
                items.Sort((a, b) => a.Message.Id.CompareTo(b.Message.Id));
                first = items[0];
                last = items[^1].Message;
            }
            // Note: Chat_Session.LastMessageId has an active FK to Chat_Message.Id, so LastMessageId
            // must be written after InsertAsync/InsertManyAsync using the already-known upper SessionSeq
            // (eliminating the Chat_Message subquery while respecting FK integrity).
            upper = items.Count == 1
                ? await SessionRepository.UpdateLastMessageSeqAsync(sessionId, token)
                : await SessionRepository.AllocateMessageRangeAsync(sessionId, items.Count, token);
            for (var i = 0; i < items.Count; i++)
                items[i].Message.SetSessionSeq(upper - items.Count + i + 1);
        }
        var allocated = timer.ElapsedMilliseconds;
        if (cleanupOnRollback)
            await MessageCacheManager.PrepareRoomMessageWriteAsync(sessionId);
        var beforeInsert = timer.ElapsedMilliseconds;

        if (first.Message.ForwardMessageId.HasValue)
            await Repository.InsertForwardedMessageAsync(first.Message, first.Content, token);
        else if (items.Count == 1)
            await Repository.InsertAsync(first.Message, autoSave: true, cancellationToken: token);
        else
            await Repository.InsertManyAsync(items.Select(x => x.Message), autoSave: true, cancellationToken: token);
        var inserted = timer.ElapsedMilliseconds;
        for (var i = 1; i < items.Count; i++)
            if (items[i].Message.Id <= items[i - 1].Message.Id)
                throw new InvalidOperationException("Generated message IDs are out of session order.");
        foreach (var item in items)
            await BindAttachmentsAfterInsertAsync(item.Message, item.Content);
        var bound = timer.ElapsedMilliseconds;

        if (usedRedisBatchSeq)
        {
            await SessionRepository.AdvanceLastMessageStateAsync(sessionId, upper, last.Id, token);
        }
        else if (await SessionRepository.UpdateLastMessageIdAsync(sessionId, last.Id, upper, token) != 1)
        {
            throw new InvalidOperationException("The latest message does not match the allocated session sequence.");
        }

        // Persist sender watermarks atomically with the message, including on process shutdown.
        await SessionUnitSettingRepository.UpdateLastSendsAsync(
            items.GroupBy(x => x.Sender.Id)
                .Select(group => group.MaxBy(x => x.Message.SessionSeq)!)
                .Select(x => (x.Sender.Id, sessionId, x.Message.Id, x.Message.SessionSeq, x.Message.CreationTime))
                .ToList(),
            token);
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Message.QuotePath))
                await UpdateQuoteCountAsync(item.Message.QuotePath);
            if (!string.IsNullOrWhiteSpace(item.Message.ForwardPath))
                await UpdateForwardCountAsync(item.Message.ForwardPath);
        }
        var updated = timer.ElapsedMilliseconds;
        token.ThrowIfCancellationRequested();
        foreach (var item in items) RegisterRollbackCleanup(item.Message, sessionId);
        var beforeComplete = timer.ElapsedMilliseconds;
        if (fallbackSqlUow != null)
            await fallbackSqlUow.CompleteAsync(token);
        if (ownedUnit != null)
            await ownedUnit.CompleteAsync(token);
        var completed = timer.ElapsedMilliseconds;
        if (usedRedisBatchSeq)
        {
            await HotMessageWindowStore.AdvanceFlushedSeqAsync(sessionId, upper, last.Id);
        }
        try
        {
            // Do not let work that uses scoped services escape the request.
            var cacheToken = ownedUnit == null ? token : CancellationToken.None;
            await Task.WhenAll(items.Select(x => SetCacheInternalAsync(x.Message, x.Sender, x.Snapshot, null,
                cleanupOnRollback ? false : null, false, cacheToken, ReferenceEquals(x.Message, last))));
            await Task.WhenAll(items.Select(x => SessionUnitCacheManager.UpdateLastMessageAsync(x.Sender, x.Message)));
        }
        catch (Exception ex) when (ownedUnit != null)
        {
            Logger.LogWarning(ex, "Post-commit cache update failed for session {SessionId} (LastMessageId={LastId}).",
                sessionId, last.Id);
        }
        var cached = timer.ElapsedMilliseconds;
        var lockWindowMs = (committed ?? completed) - allocated;
        var logLevel = (lockWindowMs >= 100 || timer.ElapsedMilliseconds >= 250) ? LogLevel.Warning : LogLevel.Information;

        if (items.Count == 1)
        {
            if (committed.HasValue)
                Logger.Log(logLevel,
                    "Send transaction MessageId={MessageId} SequenceToCompleteMs={SequenceToCompleteMs} CompleteToCommittedCallbackMs={CompleteToCommittedCallbackMs} SequenceToCommittedCallbackMs={SequenceToCommittedCallbackMs} AfterCommittedCallbackMs={AfterCommittedCallbackMs}",
                    last.Id, beforeComplete - allocated, committed.Value - beforeComplete, committed.Value - allocated, timer.ElapsedMilliseconds - committed.Value);
            Logger.Log(logLevel,
                "CreateMessageAsync MessageId={MessageId} TotalMs={TotalMs} PrepareMs={PrepareMs} SequenceMs={SequenceMs} CachePrepareMs={CachePrepareMs} InsertMs={InsertMs} AttachmentsMs={AttachmentsMs} FinalUpdatesMs={FinalUpdatesMs} OutboxAndCommitMs={OutboxAndCommitMs} CacheWriteMs={CacheWriteMs}",
                last.Id, first.PreparationMs + cached, first.PreparationMs, allocated, beforeInsert - allocated,
                inserted - beforeInsert, bound - inserted, updated - bound, completed - beforeComplete, cached - completed);
        }
        else
            Logger.Log(logLevel,
                "MessageBatch BatchId={BatchId} Host={Host} FirstId={First} LastId={Last} Count={Count} WaitPredecessorMs={WaitPredecessorMs} SequenceMs={Sequence} InsertMs={Insert} AttachmentsMs={Attachments} UpdatesMs={Updates} OutboxAndCommitMs={Complete} CacheMs={Cache} SequenceToCommittedCallbackMs={LockWindow} TotalMs={Total}",
                batchId, Environment.MachineName, first.Message.Id, last.Id, items.Count, waitPredecessorMs, allocated,
                inserted - beforeInsert, bound - inserted, updated - bound,
                completed - beforeComplete, cached - completed, lockWindowMs, timer.ElapsedMilliseconds);
    }

    private IHotMessageWindowStore HotMessageWindowStore => LazyServiceProvider.LazyGetRequiredService<IHotMessageWindowStore>();
    private IMessageStreamIngestor MessageStreamIngestor => LazyServiceProvider.LazyGetRequiredService<IMessageStreamIngestor>();

    private bool TryCanUseAsyncHotWindow(List<PendingMessage> items, bool cleanupOnRollback) =>
        Config?.EnableAsyncHotWindow == true &&
        string.Equals(Config.MessageIdMode, "RedisWatermark", StringComparison.OrdinalIgnoreCase) &&
        !cleanupOnRollback &&
        !items.Any(x => x.Message.ForwardMessageId.HasValue || x.Content is HistoryContent || CollectAttachmentBlobIds(x.Content).Count > 0);

    private async Task PersistMessagesHotWindowAsync(
        Guid sessionId,
        List<PendingMessage> items,
        IUnitOfWork ownedUnit,
        string batchId,
        long waitPredecessorMs,
        Stopwatch timer,
        CancellationToken token,
        Action releasePredecessor = null)
    {
        var cacheInputs = items.Select(x =>
        {
            var dto = ObjectMapper.Map<Message, MessageCacheItem>(x.Message);
            if (x.Snapshot != null && dto.SenderSessionUnit == null)
            {
                dto.SenderSessionUnit = x.Snapshot;
            }
            return dto;
        }).ToList();

        var committedItems = await HotMessageWindowStore.CommitHotBatchAsync(
            sessionId,
            cacheInputs,
            async ct =>
            {
                var session = await SessionRepository.GetAsync(sessionId, includeDetails: false, cancellationToken: ct);
                return new SessionSeqBaseline(session.LastMessageSeq, session.LastMessageSeq, session.LastMessageId ?? 0L);
            },
            token);

        var envelopes = new List<HotStreamMessageEnvelope>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            items[i].Message.SetId(committedItems[i].Id);
            items[i].Message.SetSessionSeq(committedItems[i].SessionSeq);
            envelopes.Add(new HotStreamMessageEnvelope
            {
                Journaled = false,
                StoredContentJson = items[i].Message.ContentJson,
                SenderType = items[i].Message.SenderType,
                ReceiverType = items[i].Message.ReceiverType,
                Operation = "Insert",
                TenantId = CurrentTenant.Id,
                SessionId = sessionId,
                SenderSessionUnitId = items[i].Message.SenderSessionUnitId,
                SenderId = items[i].Message.SenderId,
                ReceiverSessionUnitId = items[i].Message.ReceiverSessionUnitId,
                ReceiverId = items[i].Message.ReceiverId,
                CreatorId = items[i].Message.CreatorId,
                MessageId = items[i].Message.Id,
                SessionSeq = items[i].Message.SessionSeq,
                ClientMessageId = items[i].Message.ClientMessageId,
                ShortId = items[i].Message.ShortId,
                MessageType = items[i].Message.MessageType,
                CreationTime = items[i].Message.CreationTime,
                IsPrivate = items[i].Message.IsPrivate,
                QuoteMessageId = items[i].Message.QuoteMessageId,
                QuotePath = items[i].Message.QuotePath,
                ForwardMessageId = items[i].Message.ForwardMessageId,
                ForwardPath = items[i].Message.ForwardPath,
                IsRemindAll = items[i].Message.IsRemindAll,
                ReminderIds = items[i].Message.MessageReminderList.Select(r => r.SessionUnitId).ToList(),
                FollowerIds = items[i].Message.MessageFollowerList.Select(f => f.SessionUnitId).ToList(),
                ContentJson = items[i].Content != null ? System.Text.Json.JsonSerializer.Serialize(items[i].Content, items[i].Content.GetType()) : null
            });
        }

        await MessageStreamIngestor.PublishBatchAsync(sessionId, envelopes, token);

        // 权威序号与持久化流均已确认落盘，立刻唤醒下一批并发请求，避免后置缓存刷新形成队头阻塞
        releasePredecessor?.Invoke();

        if (ownedUnit != null) await ownedUnit.CompleteAsync(token);

        var last = items[^1].Message;
        try
        {
            var cacheToken = ownedUnit == null ? token : CancellationToken.None;
            var cacheEntries = new List<KeyValuePair<MessageCacheKey, MessageCacheItem>>(committedItems.Count);
            for (var i = 0; i < committedItems.Count; i++)
            {
                var item = committedItems[i];
                item.Content ??= items[i].Message.GetContentDto();
                cacheEntries.Add(new KeyValuePair<MessageCacheKey, MessageCacheItem>(
                    new MessageCacheKey(item.Id),
                    item.ToSlimRedisCopy()));
            }

            var senderLatest = items
                .Where(x => x.Sender != null)
                .GroupBy(x => x.Sender.Id)
                .Select(g => g.Last())
                .ToList();

            await Task.WhenAll(
                MessageCache.SetManyAsync(cacheEntries, CacheOptions, hideErrors: null, considerUow: false, token: cacheToken),
                SessionMaxMessageIdCache.SetAsync(new SessionMaxMessageIdCacheKey(sessionId),
                    new SessionMaxMessageIdCacheItem { MaxMessageId = last.Id }, hideErrors: null, token: cacheToken),
                Task.WhenAll(senderLatest.Select(x => SessionUnitCacheManager.UpdateLastMessageAsync(x.Sender, x.Message))));
        }
        catch (Exception ex) when (ownedUnit != null)
        {
            Logger.LogWarning(ex, "Hot window post-commit cache update failed for session {SessionId}.", sessionId);
        }

        var publishTime = Clock.Now;
        var failedOutboxEvents = new ConcurrentBag<MessageSentEto>();
        await Task.WhenAll(items.Select(async x =>
        {
            var eto = new MessageSentEto
            {
                Id = x.Message.Id,
                ReminderIdList = [.. x.Message.MessageReminderList.Select(r => r.SessionUnitId)],
                FollowerIdList = [.. x.Message.MessageFollowerList.Select(f => f.SessionUnitId)],
                HostName = CurrentHosted.Name,
                PublishTime = publishTime
            };
            try
            {
                await DistributedEventBus.PublishAsync(
                    eto,
                    onUnitOfWorkComplete: false,
                    useOutbox: false);
            }
            catch (Exception pubEx)
            {
                Logger.LogWarning(pubEx,
                    "Direct MessageSentEto publish failed for MessageId={MessageId}; queueing Outbox fallback.",
                    eto.Id);
                failedOutboxEvents.Add(eto);
            }
        }));

        if (!failedOutboxEvents.IsEmpty)
        {
            using var outboxUow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            foreach (var eto in failedOutboxEvents)
            {
                await DistributedEventBus.PublishAsync(
                    eto,
                    onUnitOfWorkComplete: true,
                    useOutbox: true);
            }
            await outboxUow.CompleteAsync(CancellationToken.None);
        }

        Logger.LogInformation("HotWindowBatch BatchId={BatchId} SessionId={SessionId} Count={Count} WaitPredecessorMs={Wait} TotalMs={Total}",
            batchId, sessionId, items.Count, waitPredecessorMs, timer.ElapsedMilliseconds);
    }
}
