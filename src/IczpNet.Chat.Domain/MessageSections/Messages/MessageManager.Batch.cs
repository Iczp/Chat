using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using System;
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
            // Keep accepting requests for the next transaction while this session's
            // previous writer is busy. A failed predecessor must not poison the queue.
            try
            {
                await predecessor;
                var waitPredecessorMs = (long)Stopwatch.GetElapsedTime(batch.CreatedTimestamp).TotalMilliseconds;
                lock (BatchGate) batch.Sealed = true;
                await PersistMessagesAsync(sessionId, batch.Items, uow, batchId: batch.BatchId, waitPredecessorMs: waitPredecessorMs);
                batch.Completion.SetResult();
            }
            catch (Exception ex)
            {
                batch.Completion.SetException(ex);
            }
            finally
            {
                lock (BatchGate)
                {
                    if (Tails[key] == batch) Tails.Remove(key);
                }
                batch.Released.SetResult();
            }
        }
        await batch.Completion.Task;
    }

    private async Task PersistMessagesAsync(Guid sessionId, List<PendingMessage> items,
        IUnitOfWork ownedUnit, bool cleanupOnRollback = false, string batchId = null, long waitPredecessorMs = 0)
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
        if (items.Count > 1 && items[0].Message.Id > 0)
        {
            items.Sort((a, b) => a.Message.Id.CompareTo(b.Message.Id));
            first = items[0];
            last = items[^1].Message;
        }
        var upper = items.Count == 1
            ? await SessionRepository.UpdateLastMessageSeqAsync(sessionId, token)
            : await SessionRepository.AllocateMessageRangeAsync(sessionId, items.Count, token);
        for (var i = 0; i < items.Count; i++)
            items[i].Message.SetSessionSeq(upper - items.Count + i + 1);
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

        await SessionRepository.UpdateLastMessageIdAsync(sessionId, last.Id);
        if (ownedUnit == null)
        {
            if (items.Count == 1)
                await SessionUnitSettingRepository.UpdateLastSendMessageAsync(first.Sender.Id, last.Id, last.CreationTime);
            else
                await SessionUnitSettingRepository.UpdateLastSendsAsync(
                    items.Select(x => (x.Sender.Id, x.Message.Id, x.Message.CreationTime)).ToList(), token);
        }
        foreach (var item in items)
        {
            await UpdateQuoteCountAsync(item.Message.QuotePath);
            await UpdateForwardCountAsync(item.Message.ForwardPath);
        }
        var updated = timer.ElapsedMilliseconds;
        token.ThrowIfCancellationRequested();
        foreach (var item in items) RegisterRollbackCleanup(item.Message, sessionId);
        if (ownedUnit != null)
        {
            await ownedUnit.CompleteAsync(token);
            SchedulePostCommitCacheUpdates(items, last, cleanupOnRollback);
        }
        else
        {
            await Task.WhenAll(items.Select(x => SetCacheInternalAsync(x.Message, x.Sender, x.Snapshot, null,
                cleanupOnRollback ? false : null, false, token, ReferenceEquals(x.Message, last))));
            await Task.WhenAll(items.Select(x => SessionUnitCacheManager.UpdateLastMessageAsync(x.Sender, x.Message)));
        }
        var cached = timer.ElapsedMilliseconds;

        if (items.Count == 1)
        {
            if (committed.HasValue)
                Logger.LogInformation(
                    "Send transaction MessageId={MessageId} SequenceToCompleteMs={SequenceToCompleteMs} CompleteToCommittedCallbackMs={CompleteToCommittedCallbackMs} SequenceToCommittedCallbackMs={SequenceToCommittedCallbackMs} AfterCommittedCallbackMs={AfterCommittedCallbackMs}",
                    last.Id, cached - allocated, committed.Value - cached, committed.Value - allocated, timer.ElapsedMilliseconds - committed.Value);
            Logger.LogInformation(
                "CreateMessageAsync MessageId={MessageId} TotalMs={TotalMs} PrepareMs={PrepareMs} SequenceMs={SequenceMs} CachePrepareMs={CachePrepareMs} InsertMs={InsertMs} AttachmentsMs={AttachmentsMs} CacheWriteMs={CacheWriteMs} FinalUpdatesMs={FinalUpdatesMs}",
                last.Id, first.PreparationMs + cached, first.PreparationMs, allocated, beforeInsert - allocated,
                inserted - beforeInsert, bound - inserted, cached - updated, updated - bound);
        }
        else
            Logger.LogInformation(
                "MessageBatch BatchId={BatchId} Host={Host} FirstId={First} LastId={Last} Count={Count} WaitPredecessorMs={WaitPredecessorMs} SequenceMs={Sequence} InsertMs={Insert} AttachmentsMs={Attachments} UpdatesMs={Updates} CacheMs={Cache} CompleteMs={Complete} SequenceToCommittedCallbackMs={LockWindow} TotalMs={Total}",
                batchId, Environment.MachineName, first.Message.Id, last.Id, items.Count, waitPredecessorMs, allocated,
                inserted - beforeInsert, bound - inserted, updated - bound, cached - updated,
                timer.ElapsedMilliseconds - cached, committed - allocated, timer.ElapsedMilliseconds);
    }

    private void SchedulePostCommitCacheUpdates(List<PendingMessage> items, Message last, bool cleanupOnRollback)
    {
        var snapshotItems = items.ToArray();
        _ = Task.Run(async () =>
        {
            try
            {
                using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
                {
                    if (snapshotItems.Length == 1)
                    {
                        var single = snapshotItems[0];
                        await SessionUnitSettingRepository.UpdateLastSendMessageAsync(
                            single.Sender.Id, single.Message.Id, single.Message.CreationTime);
                    }
                    else
                    {
                        await SessionUnitSettingRepository.UpdateLastSendsAsync(
                            snapshotItems.Select(x => (x.Sender.Id, x.Message.Id, x.Message.CreationTime)).ToList(),
                            CancellationToken.None);
                    }
                    await uow.CompleteAsync(CancellationToken.None);
                }

                await Task.WhenAll(snapshotItems.Select(x => SetCacheInternalAsync(x.Message, x.Sender, x.Snapshot, null,
                    cleanupOnRollback ? false : null, false, CancellationToken.None, ReferenceEquals(x.Message, last))));
                await Task.WhenAll(snapshotItems.Select(x => SessionUnitCacheManager.UpdateLastMessageAsync(x.Sender, x.Message)));
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Post-commit cache/last-send update failed for session {SessionId} (LastMessageId={LastId}).",
                    last.SessionId, last.Id);
            }
        });
    }
}
