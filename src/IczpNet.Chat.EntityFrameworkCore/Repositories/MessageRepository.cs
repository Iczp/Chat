using IczpNet.Chat.Articles;
using IczpNet.Chat.Blobs;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.RedEnvelopes;
using IczpNet.Chat.SessionUnits;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using IczpNet.Chat.MessageSections.MessageFollowers;
using System.Data;
using System.Text.Json;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using IczpNet.Chat.Specifications;
using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Repositories;

public class MessageRepository(IDbContextProvider<ChatDbContext> dbContextProvider) : ChatRepositoryBase<Message, long>(dbContextProvider), IMessageRepository
{
    public override async Task InsertManyAsync(IEnumerable<Message> entities, bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        var batch = entities.ToList();
        // Only newly constructed links with no additional state can bypass EF.
        // Keep the graph path for other providers and non-transactional callers.
        var links = new List<(Message Owner, MessageFollower Link)>();
        if (autoSave && context.Database.IsSqlServer() && context.Database.CurrentTransaction != null &&
            batch.Sum(x => x.MessageFollowerList.Count) >= 42 &&
            batch.All(m => m.Id >= 0 && context.Entry(m).State == EntityState.Detached &&
                m.MessageFollowerList.All(f => (f.MessageId == 0 || f.MessageId == m.Id) &&
                    f.SessionUnit == null && f.ExtraProperties.Count == 0 && f.CreationTime == default &&
                    !f.CreatorId.HasValue && !f.LastModificationTime.HasValue && !f.LastModifierId.HasValue)))
        {
            foreach (var message in batch)
            {
                links.AddRange(message.MessageFollowerList.Select(f => (message, f)));
                message.MessageFollowerList.Clear();
            }
        }
        var timer = Stopwatch.StartNew();
        // ABP sees the batch leader as CurrentUser. Preserve the original actor on
        // each new child (content, follower, reminder, counters) before SaveChanges.
        foreach (var message in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            context.ChangeTracker.TrackGraph(message, node =>
            {
                if (message.CreatorId.HasValue && node.Entry.Metadata.FindProperty("CreatorId")?.ClrType == typeof(Guid?))
                    node.Entry.Property("CreatorId").CurrentValue ??= message.CreatorId;
                // ABP applies the current principal when the entry starts tracking.
                node.Entry.State = EntityState.Added;
            });
        }
        if (autoSave) await context.SaveChangesAsync(cancellationToken);
        if (links.Count == 0) return;

        var graphMs = timer.ElapsedMilliseconds;
        var model = context.Model.FindEntityType(typeof(MessageFollower))!;
        var table = context.GetService<ISqlGenerationHelper>().DelimitIdentifier(model.GetTableName()!, model.GetSchema());
        if (context.Database.GetDbConnection() is SqlConnection sqlConnection &&
            context.Database.CurrentTransaction?.GetDbTransaction() is SqlTransaction sqlTransaction)
        {
            using var dt = new DataTable();
            dt.Columns.Add(nameof(MessageFollower.MessageId), typeof(long));
            dt.Columns.Add(nameof(MessageFollower.SessionUnitId), typeof(Guid));
            dt.Columns.Add(nameof(MessageFollower.IsRead), typeof(bool));
            dt.Columns.Add(nameof(MessageFollower.ConcurrencyStamp), typeof(string));
            dt.Columns.Add(nameof(MessageFollower.CreationTime), typeof(DateTime));
            dt.Columns.Add(nameof(MessageFollower.CreatorId), typeof(Guid));
            dt.Columns.Add("ExtraProperties", typeof(string));

            foreach (var (owner, link) in links)
            {
                dt.Rows.Add(
                    owner.Id,
                    link.SessionUnitId,
                    link.IsRead,
                    link.ConcurrencyStamp,
                    owner.CreationTime,
                    owner.CreatorId.HasValue ? owner.CreatorId.Value : DBNull.Value,
                    "{}");
            }

            using var bulkCopy = new SqlBulkCopy(sqlConnection, SqlBulkCopyOptions.Default, sqlTransaction)
            {
                DestinationTableName = table,
                BatchSize = 4096,
                BulkCopyTimeout = 60
            };
            foreach (DataColumn col in dt.Columns)
            {
                bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);
            }
            await bulkCopy.WriteToServerAsync(dt, cancellationToken);
        }
        else
        {
            foreach (var chunk in links.Chunk(2048))
            {
                var payload = JsonSerializer.Serialize(chunk.Select(x => new
                {
                    MessageId = x.Owner.Id, x.Link.SessionUnitId, x.Link.IsRead,
                    x.Link.ConcurrencyStamp, x.Owner.CreationTime, x.Owner.CreatorId
                }));
                var sql = $$"""
                    INSERT INTO {{table}} ([MessageId],[SessionUnitId],[IsRead],[ConcurrencyStamp],[CreationTime],[CreatorId],[ExtraProperties])
                    SELECT [MessageId],[SessionUnitId],[IsRead],[ConcurrencyStamp],[CreationTime],[CreatorId],{1}
                    FROM OPENJSON({0}) WITH ([MessageId] bigint,[SessionUnitId] uniqueidentifier,[IsRead] bit,
                        [ConcurrencyStamp] nvarchar(40),[CreationTime] datetime2,[CreatorId] uniqueidentifier)
                    """;
                await context.Database.ExecuteSqlRawAsync(sql, new object[] { payload, "{}" }, cancellationToken);
            }
        }
        var linksMs = timer.ElapsedMilliseconds - graphMs;
        var skipFixup = LazyServiceProvider?.LazyGetService<IUnitOfWorkManager>()?.Current?.Items
            .ContainsKey(PublishDistributedEventForMessageCreatedLocalEventHandler.SkipMessageSentPublishItemKey) == true;
        if (!skipFixup)
        {
            // Fixup restores the collections for the pending Message created events.
            // Attach as existing rows so UOW completion cannot insert them twice.
            foreach (var (owner, link) in links)
            {
                link.MessageId = owner.Id;
                link.Message = owner;
                var entry = context.Entry(link);
                entry.Property(x => x.CreationTime).CurrentValue = owner.CreationTime;
                entry.Property(x => x.CreatorId).CurrentValue = owner.CreatorId;
                entry.State = EntityState.Unchanged;
            }
        }
        if (timer.ElapsedMilliseconds >= 100)
            Logger.LogInformation("Message graph {GraphMs} ms, {Rows} links {LinkMs} ms, fixup {FixupMs} ms",
            graphMs, links.Count, linksMs, timer.ElapsedMilliseconds - graphMs - linksMs);
    }

    internal const string ClientMessageIdIndexName = "UX_Chat_Message_SenderUnit_ClientMsgId";

    public bool IsClientMessageIdConflict(Exception exception) =>
        exception is DbUpdateException update &&
        BlobDbExceptionHelper.IsUniqueConstraintViolation(update) &&
        update.InnerException?.Message.Contains(ClientMessageIdIndexName, StringComparison.OrdinalIgnoreCase) == true;

    public async Task<SessionMessageWindowCacheItem> GetReadWindowAsync(Guid sessionId, long minMessageId,
        long maxMessageId, int batchSize, bool isDescending, CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        var query = context.Message.AsNoTracking().Where(x => x.SessionId == sessionId &&
            x.Id > minMessageId && x.Id < maxMessageId);
        query = isDescending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id);
        var items = await query.Select(x => new SessionMessageWindowCacheItem.Entry
        {
            Id = x.Id, IsPrivate = x.IsPrivate, SenderSessionUnitId = x.SenderSessionUnitId,
            ReceiverSessionUnitId = x.ReceiverSessionUnitId, CreationTime = x.CreationTime
        }).Take(batchSize + 1).ToListAsync(cancellationToken);
        var result = new SessionMessageWindowCacheItem { MinMessageId = minMessageId, MaxMessageId = maxMessageId };
        if (items.Count > batchSize)
        {
            if (isDescending) result.MinMessageId = items[^1].Id;
            else result.MaxMessageId = items[^1].Id;
            items.RemoveAt(items.Count - 1);
        }
        result.Items = items.OrderBy(x => x.Id).ToList();
        return result;
    }

    private async Task<IQueryable<Message>> GetVisibleQueryAsync(Guid sessionUnitId, CancellationToken cancellationToken)
    {
        var context = await GetDbContextAsync();
        var unit = await context.SessionUnit.AsNoTracking()
            .SingleAsync(x => x.Id == sessionUnitId, cancellationToken);
        return context.Message.AsNoTracking()
            .Where(x => x.SessionId == unit.SessionId)
            .Where(new OwnerMessageSpecification(unit.OwnerId, sessionUnitId).ToExpression());
    }

    public async Task<List<long>> GetVisibleIdsAsync(Guid sessionUnitId, long? minMessageId, long? maxMessageId,
        int maxResultCount, bool isDescending, CancellationToken cancellationToken = default)
    {
        var query = await GetVisibleQueryAsync(sessionUnitId, cancellationToken);
        if (minMessageId.HasValue) query = query.Where(x => x.Id > minMessageId.Value);
        if (maxMessageId.HasValue) query = query.Where(x => x.Id < maxMessageId.Value);
        query = isDescending ? query.OrderByDescending(x => x.Id) : query.OrderBy(x => x.Id);
        return await query.Select(x => x.Id).Take(maxResultCount).ToListAsync(cancellationToken);
    }

    public async Task<long> CountVisibleAsync(Guid sessionUnitId, long? minMessageId, long? maxMessageId,
        CancellationToken cancellationToken = default)
    {
        var query = await GetVisibleQueryAsync(sessionUnitId, cancellationToken);
        if (minMessageId.HasValue) query = query.Where(x => x.Id > minMessageId.Value);
        if (maxMessageId.HasValue) query = query.Where(x => x.Id < maxMessageId.Value);
        return await query.LongCountAsync(cancellationToken);
    }

    public async Task<SessionUnitCounterInfo> GetUnreadCountersAsync(Guid sessionUnitId, long? readMessageId = null,
        long afterSessionSeq = 0, long? throughSessionSeq = null, CancellationToken cancellationToken = default,
        bool? isImmersed = null)
    {
        var context = await GetDbContextAsync();
        var scope = await context.SessionUnit.AsNoTracking().Where(unit => unit.Id == sessionUnitId)
            .Select(unit => new
            {
                unit.OwnerId,
                unit.SessionId,
                EffectiveReadMessageId = readMessageId ?? unit.Setting.ReadMessageId,
                ReadSessionSeq = context.Message
                    .Where(message => message.SessionId == unit.SessionId &&
                        message.Id == (readMessageId ?? unit.Setting.ReadMessageId))
                    .Select(message => (long?)message.SessionSeq).SingleOrDefault() ?? 0,
                unit.Setting.ClearBadgeSessionSeq,
                unit.PublicBadge,
                unit.PrivateBadge,
                unit.FollowingCount,
                unit.RemindAllCount,
                unit.RemindMeCount,
                Enabled = unit.Setting.IsEnabled && !unit.Setting.IsKilled && !unit.Session.IsDeleted &&
                    (!isImmersed.HasValue || unit.Setting.IsImmersed == isImmersed)
            }).SingleAsync(cancellationToken);

        var counters = new SessionUnitCounterInfo
        {
            Id = sessionUnitId,
            OwnerId = scope.OwnerId,
            ReadMessageId = scope.EffectiveReadMessageId
        };
        if (!scope.Enabled || !scope.SessionId.HasValue)
        {
            return counters;
        }
        if (!scope.ClearBadgeSessionSeq.HasValue && !readMessageId.HasValue && afterSessionSeq == 0)
        {
            // A pre-migration zero badge is not evidence that the unit has never been cleared.
            counters.PublicBadge = scope.PublicBadge;
            counters.PrivateBadge = scope.PrivateBadge;
            counters.FollowingCount = scope.FollowingCount;
            counters.RemindAllCount = scope.RemindAllCount;
            counters.RemindMeCount = scope.RemindMeCount;
            return counters;
        }

        var query = context.Message.AsNoTracking()
            .Where(message => message.SessionId == scope.SessionId &&
                !message.IsRollbacked && !message.RollbackTime.HasValue &&
                message.SenderSessionUnitId != sessionUnitId && message.SenderId != scope.OwnerId)
            .Where(new OwnerMessageSpecification(scope.OwnerId, sessionUnitId).ToExpression());
        if (scope.EffectiveReadMessageId.HasValue)
        {
            query = scope.ReadSessionSeq > 0
                ? query.Where(message => message.SessionSeq > scope.ReadSessionSeq ||
                    (message.SessionSeq == 0 && message.Id > scope.EffectiveReadMessageId.Value))
                : query.Where(message => message.Id > scope.EffectiveReadMessageId.Value);
        }
        var floor = Math.Max(scope.ClearBadgeSessionSeq.GetValueOrDefault(), afterSessionSeq);
        if (floor > 0)
        {
            query = query.Where(message => message.SessionSeq > floor);
        }
        if (throughSessionSeq.HasValue)
        {
            query = query.Where(message => message.SessionSeq <= throughSessionSeq.Value);
        }

        // Each fact is unique per (SessionUnitId, MessageId). Left joins keep the
        // aggregate arguments scalar, including on SQL Server.
        var facts = from message in query
                    join follower in context.MessageFollower.Where(row => row.SessionUnitId == sessionUnitId)
                        on message.Id equals follower.MessageId into followers
                    from follower in followers.DefaultIfEmpty()
                    join reminder in context.MessageReminder.Where(row => row.SessionUnitId == sessionUnitId)
                        on message.Id equals reminder.MessageId into reminders
                    from reminder in reminders.DefaultIfEmpty()
                    select new { message.IsPrivate, message.IsRemindAll, Follower = follower != null, Reminder = reminder != null };
        var counts = await facts.GroupBy(_ => 1).Select(messages => new
        {
            Public = messages.Count(message => !message.IsPrivate),
            Private = messages.Count(message => message.IsPrivate),
            Following = messages.Count(message => message.Follower),
            RemindAll = messages.Count(message => message.IsRemindAll),
            RemindMe = messages.Count(message => message.Reminder)
        }).SingleOrDefaultAsync(cancellationToken);
        counters.PublicBadge = counts?.Public ?? 0;
        counters.PrivateBadge = counts?.Private ?? 0;
        counters.FollowingCount = counts?.Following ?? 0;
        counters.RemindAllCount = counts?.RemindAll ?? 0;
        counters.RemindMeCount = counts?.RemindMe ?? 0;
        return counters;
    }

    public async Task<bool> CanReadAsync(Guid sessionUnitId, long messageId, bool includeReferences = false,
        CancellationToken cancellationToken = default)
    {
        var query = await GetVisibleQueryAsync(sessionUnitId, cancellationToken);
        if (await query.AnyAsync(x => x.Id == messageId, cancellationToken)) return true;
        if (!includeReferences) return false;
        var context = await GetDbContextAsync();
        if (!await context.Message.AnyAsync(x => x.Id == messageId && !x.IsPrivate && !x.IsRollbacked, cancellationToken)) return false;
        return await query.AnyAsync(x => x.QuoteMessageId == messageId ||
            x.HistoryContentList.Any(c => c.HistoryMessageList.Any(h => h.MessageId == messageId)), cancellationToken);
    }

    public async Task<bool> CanReadAttachmentAsync(Guid sessionUnitId, long targetMessageId, long? childMessageId = null,
        CancellationToken cancellationToken = default)
    {
        var query = await GetVisibleQueryAsync(sessionUnitId, cancellationToken);
        var rootSessionId = await query
            .Where(x => x.Id == targetMessageId && !x.IsRollbacked && !x.RollbackTime.HasValue)
            .Select(x => x.SessionId)
            .FirstOrDefaultAsync(cancellationToken);
        if (rootSessionId == null)
        {
            return false;
        }

        if (!childMessageId.HasValue || childMessageId.Value == targetMessageId)
        {
            return true;
        }

        var context = await GetDbContextAsync();
        var childAlive = await context.Message.AsNoTracking().AnyAsync(
            x => x.Id == childMessageId.Value && !x.IsPrivate && !x.IsRollbacked && !x.RollbackTime.HasValue,
            cancellationToken);
        if (!childAlive)
        {
            return false;
        }

        // Verify childMessageId is genuinely reachable from targetMessageId within 1..5 hops
        // via HistoryContent -> HistoryMessage or same-session QuoteMessageId.
        var visited = new HashSet<long> { targetMessageId };
        var frontier = new List<long> { targetMessageId };
        for (int depth = 1; depth <= 5 && frontier.Count > 0 && visited.Count < 500; depth++)
        {
            var historyChildren = await context.Message.AsNoTracking()
                .Where(m => frontier.Contains(m.Id) && !m.IsRollbacked && !m.RollbackTime.HasValue)
                .SelectMany(m => m.HistoryContentList.SelectMany(c => c.HistoryMessageList.Select(h => h.MessageId)))
                .Distinct()
                .ToListAsync(cancellationToken);

            var quoteChildren = await context.Message.AsNoTracking()
                .Where(m => frontier.Contains(m.Id) && m.QuoteMessageId.HasValue && m.SessionId.HasValue && !m.IsRollbacked && !m.RollbackTime.HasValue)
                .Join(
                    context.Message.AsNoTracking().Where(q => q.SessionId.HasValue && !q.IsPrivate && !q.IsRollbacked && !q.RollbackTime.HasValue),
                    m => m.QuoteMessageId!.Value,
                    q => q.Id,
                    (m, q) => new { ParentSessionId = m.SessionId!.Value, ChildSessionId = q.SessionId!.Value, ChildId = q.Id })
                .Where(x => x.ParentSessionId == x.ChildSessionId)
                .Select(x => x.ChildId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var candidateIds = historyChildren
                .Concat(quoteChildren)
                .Where(id => !visited.Contains(id))
                .Distinct()
                .Take(200)
                .ToList();

            if (candidateIds.Count == 0)
            {
                break;
            }

            var aliveCandidateIds = await context.Message.AsNoTracking()
                .Where(m => candidateIds.Contains(m.Id) && !m.IsPrivate && !m.IsRollbacked && !m.RollbackTime.HasValue)
                .Select(m => m.Id)
                .ToListAsync(cancellationToken);

            var nextFrontier = new List<long>();
            foreach (var cid in aliveCandidateIds)
            {
                if (cid == childMessageId.Value)
                {
                    return true;
                }

                if (visited.Add(cid))
                {
                    nextFrontier.Add(cid);
                }
            }

            frontier = nextFrontier;
        }

        return false;
    }

    public virtual async Task<bool> HasVisibleBlobForOwnersAsync(
        Guid blobId,
        IReadOnlyCollection<long> ownerIds,
        CancellationToken cancellationToken = default)
    {
        if (blobId == Guid.Empty || ownerIds == null || ownerIds.Count == 0)
        {
            return false;
        }

        var context = await GetDbContextAsync();
        var owners = ownerIds.Distinct().ToList();

        // DB-side EXISTS check combining BlobMessageRef -> Message -> active SessionUnit visibility + DeletedRecorder.
        var hasBoundRef = await context.BlobMessageRef.AsNoTracking()
            .Where(r => r.BlobId == blobId && r.SessionId.HasValue)
            .Join(
                context.Message.AsNoTracking().Where(m => m.SessionId.HasValue && !m.IsRollbacked && !m.RollbackTime.HasValue),
                r => r.MessageId,
                m => m.Id,
                (r, m) => m)
            .Where(m => context.SessionUnit.Any(u =>
                u.SessionId == m.SessionId &&
                owners.Contains(u.OwnerId) &&
                !u.Setting.IsKilled &&
                (!m.IsPrivate || m.SenderSessionUnitId == u.Id || m.ReceiverSessionUnitId == u.Id) &&
                (!u.Setting.StartMessageId.HasValue || m.Id > u.Setting.StartMessageId.Value) &&
                (!u.Setting.EndMessageId.HasValue || m.Id <= u.Setting.EndMessageId.Value) &&
                (!u.Setting.HistoryFristTime.HasValue || m.CreationTime >= u.Setting.HistoryFristTime.Value) &&
                (!u.Setting.HistoryLastTime.HasValue || m.CreationTime < u.Setting.HistoryLastTime.Value) &&
                (!u.Setting.ClearTime.HasValue || m.CreationTime > u.Setting.ClearTime.Value) &&
                !context.DeletedRecorder.Any(d => d.SessionUnitId == u.Id && d.MessageId == m.Id)))
            .AnyAsync(cancellationToken);

        if (hasBoundRef)
        {
            return true;
        }

        static IQueryable<Message> FilterVisibleForOwners(
            IQueryable<Message> query,
            ChatDbContext db,
            List<long> ownerList)
            => query.Where(m =>
                m.SessionId.HasValue &&
                !m.IsRollbacked &&
                !m.RollbackTime.HasValue &&
                db.SessionUnit.Any(u =>
                    u.SessionId == m.SessionId &&
                    ownerList.Contains(u.OwnerId) &&
                    !u.Setting.IsKilled &&
                    (!m.IsPrivate || m.SenderSessionUnitId == u.Id || m.ReceiverSessionUnitId == u.Id) &&
                    (!u.Setting.StartMessageId.HasValue || m.Id > u.Setting.StartMessageId.Value) &&
                    (!u.Setting.EndMessageId.HasValue || m.Id <= u.Setting.EndMessageId.Value) &&
                    (!u.Setting.HistoryFristTime.HasValue || m.CreationTime >= u.Setting.HistoryFristTime.Value) &&
                    (!u.Setting.HistoryLastTime.HasValue || m.CreationTime < u.Setting.HistoryLastTime.Value) &&
                    (!u.Setting.ClearTime.HasValue || m.CreationTime > u.Setting.ClearTime.Value) &&
                    !db.DeletedRecorder.Any(d => d.SessionUnitId == u.Id && d.MessageId == m.Id)));

        if (await FilterVisibleForOwners(
                context.ImageMessage.AsNoTracking()
                    .Where(x => x.BlobId == blobId || x.ThumbnailBlobId == blobId || x.OriginalBlobId == blobId)
                    .SelectMany(x => x.MessageList),
                context,
                owners).AnyAsync(cancellationToken))
        {
            return true;
        }

        if (await FilterVisibleForOwners(
                context.VideoContent.AsNoTracking()
                    .Where(x => x.BlobId == blobId || x.SnapshotBlobId == blobId || x.SnapshotThumbnailBlobId == blobId || x.GifBlobId == blobId)
                    .SelectMany(x => x.MessageList),
                context,
                owners).AnyAsync(cancellationToken))
        {
            return true;
        }

        if (await FilterVisibleForOwners(
                context.SoundContent.AsNoTracking()
                    .Where(x => x.BlobId == blobId)
                    .SelectMany(x => x.MessageList),
                context,
                owners).AnyAsync(cancellationToken))
        {
            return true;
        }

        return await FilterVisibleForOwners(
            context.FileContent.AsNoTracking()
                .Where(x => x.BlobId == blobId)
                .SelectMany(x => x.MessageList),
            context,
            owners).AnyAsync(cancellationToken);
    }

    public async Task<bool> TrySetVideoGifAsync(Guid videoContentId, Guid gifBlobId, string gifUrl,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        var affected = await context.VideoContent
            .Where(x => x.Id == videoContentId && x.GifBlobId == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(v => v.GifBlobId, gifBlobId)
                .SetProperty(v => v.GifUrl, gifUrl),
                cancellationToken);
        return affected > 0;
    }
    /// <inheritdoc />
    public virtual async Task<int> IncrementReadedCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.ReadedCounter
            .Where(x => messageIdList.Contains(x.MessageId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Count, b => b.Count + 1)
            );
    }

    /// <inheritdoc />
    public virtual async Task<int> IncrementOpenedCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.OpenedCounter
            .Where(x => messageIdList.Contains(x.MessageId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Count, b => b.Count + 1)
            );
    }

    /// <inheritdoc />
    public virtual async Task<int> IncrementFavoritedCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.FavoritedCounter
            .Where(x => messageIdList.Contains(x.MessageId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Count, b => b.Count + 1)
            );
    }

    /// <inheritdoc />
    public async Task<int> IncrementDeletedCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.DeletedCounter
            .Where(x => messageIdList.Contains(x.MessageId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Count, b => b.Count + 1)
            );
    }

    /// <inheritdoc />
    public async Task<int> IncrementQuoteCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.Message
            .Where(x => messageIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.QuoteCount, b => b.QuoteCount + 1)
            );
    }

    /// <inheritdoc />
    public async Task<int> IncrementForwardCountAsync(List<long> messageIdList)
    {
        var context = await GetDbContextAsync();

        return await context.Message
            .Where(x => messageIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.ForwardCount, b => b.ForwardCount + 1)
            );
    }

    /// <inheritdoc />
    public virtual async Task<List<Blob>> GetBlobsAsNoTrackingAsync(
        IReadOnlyCollection<Guid> blobIds,
        CancellationToken cancellationToken = default)
    {
        if (blobIds == null || blobIds.Count == 0)
        {
            return [];
        }

        var distinctIds = blobIds.Where(x => x != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return [];
        }

        var db = await GetDbContextAsync();
        return await db.Blob
            .AsNoTracking()
            .Where(x => distinctIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task<int> BindBlobsToMessageAsync(
        long messageId,
        Guid? sessionId,
        IReadOnlyCollection<Guid> blobIds,
        BlobRefSourceTypes sourceType,
        Guid? creatorId = null,
        DateTime? now = null,
        bool markAsBound = true,
        CancellationToken cancellationToken = default)
    {
        if (blobIds == null || blobIds.Count == 0)
        {
            return 0;
        }

        var distinctBlobIds = blobIds.Where(x => x != Guid.Empty).Distinct().ToList();
        if (distinctBlobIds.Count == 0)
        {
            return 0;
        }

        var time = now ?? Clock.Now;
        var db = await GetDbContextAsync();

        if (markAsBound)
        {
            // Conditional claim: only already-Bound or still-valid unexpired Temp blobs can be claimed for sending.
            await db.Blob
                .Where(x => distinctBlobIds.Contains(x.Id) &&
                    (x.Status == BlobStatus.Bound ||
                     (x.Status == BlobStatus.Temp && (!x.ExpireTime.HasValue || x.ExpireTime.Value >= time))) &&
                    (x.Status != BlobStatus.Bound || x.ExpireTime != null))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BlobStatus.Bound)
                    .SetProperty(b => b.ExpireTime, (DateTime?)null)
                    .SetProperty(b => b.LastModificationTime, time)
                    .SetProperty(b => b.LastModifierId, creatorId)
                    .SetProperty(b => b.ConcurrencyStamp, Guid.NewGuid().ToString("N")),
                    cancellationToken);

            var boundCount = await db.Blob.CountAsync(
                x => distinctBlobIds.Contains(x.Id) && x.Status == BlobStatus.Bound,
                cancellationToken);
            if (boundCount < distinctBlobIds.Count)
            {
                throw new Volo.Abp.BusinessException(ChatErrorCodes.Blobs.AttachmentNotFoundOrForbidden);
            }
        }

        var existingBlobIds = await db.BlobMessageRef
            .Where(x => x.MessageId == messageId && distinctBlobIds.Contains(x.BlobId))
            .Select(x => x.BlobId)
            .ToListAsync(cancellationToken);

        var newBlobIds = distinctBlobIds.Except(existingBlobIds).ToList();
        if (newBlobIds.Count == 0)
        {
            return 0;
        }

        var insertedBlobIds = await TryInsertNewRefsIdempotentlyAsync(
            db, messageId, sessionId, newBlobIds, sourceType, creatorId, time, cancellationToken);
        if (insertedBlobIds.Count == 0)
        {
            return 0;
        }

        await db.Blob
            .Where(x => insertedBlobIds.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.RefCount, b => b.RefCount + 1)
                .SetProperty(b => b.LastModificationTime, time)
                .SetProperty(b => b.LastModifierId, creatorId),
                cancellationToken);

        return insertedBlobIds.Count;
    }

    private async Task<List<Guid>> TryInsertNewRefsIdempotentlyAsync(
        ChatDbContext db,
        long messageId,
        Guid? sessionId,
        List<Guid> candidateBlobIds,
        BlobRefSourceTypes sourceType,
        Guid? creatorId,
        DateTime time,
        CancellationToken cancellationToken)
    {
        try
        {
            var refs = candidateBlobIds
                .Select(blobId => (blobId, messageId, sessionId, sourceType))
                .ToList();
            await InsertBlobMessageRefsAsync(refs, creatorId, time, cancellationToken);
            return candidateBlobIds;
        }
        catch (DbUpdateException ex) when (BlobDbExceptionHelper.IsUniqueConstraintViolation(ex))
        {
            DetachPendingBlobMessageRefs(db);

            // Concurrent writer won unique index (BlobId, MessageId): probe row-by-row and count ONLY rows inserted by THIS transaction.
            var actuallyInserted = new List<Guid>(candidateBlobIds.Count);
            foreach (var blobId in candidateBlobIds)
            {
                try
                {
                    await InsertBlobMessageRefsAsync(
                        [(blobId, messageId, sessionId, sourceType)], creatorId, time, cancellationToken);
                    actuallyInserted.Add(blobId);
                }
                catch (DbUpdateException innerEx) when (BlobDbExceptionHelper.IsUniqueConstraintViolation(innerEx))
                {
                    DetachPendingBlobMessageRefs(db);
                }
            }

            return actuallyInserted;
        }
    }

    private static void DetachPendingBlobMessageRefs(ChatDbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries<BlobMessageRef>()
                     .Where(e => e.State == EntityState.Added)
                     .ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public virtual async Task InsertBlobMessageRefsAsync(
        IReadOnlyCollection<(Guid BlobId, long MessageId, Guid? SessionId, BlobRefSourceTypes SourceType)> refs,
        Guid? creatorId = null,
        DateTime? now = null,
        CancellationToken cancellationToken = default)
    {
        if (refs == null || refs.Count == 0)
        {
            return;
        }

        var time = now ?? Clock.Now;
        var guidGenerator = LazyServiceProvider.LazyGetRequiredService<IGuidGenerator>();
        var repository = LazyServiceProvider.LazyGetRequiredService<IRepository<BlobMessageRef, Guid>>();
        var entities = refs.DistinctBy(x => (x.BlobId, x.MessageId))
            .Select(item => new BlobMessageRef(
                guidGenerator.Create(), item.BlobId, item.MessageId, item.SessionId, item.SourceType)
            {
                CreationTime = time,
                CreatorId = creatorId
            })
            .ToList();

        await repository.InsertManyAsync(entities, autoSave: true, cancellationToken: cancellationToken);
    }

    public virtual async Task<List<Message>> GetCacheMissMessagesAsync(
        IReadOnlyCollection<long> messageIds,
        CancellationToken cancellationToken = default)
    {
        if (messageIds == null || messageIds.Count == 0)
        {
            return [];
        }

        var distinctIds = messageIds.Where(x => x > 0).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return [];
        }

        var db = await GetDbContextAsync();
        var messages = await db.Message.AsNoTracking()
            .Where(x => distinctIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        await LoadMessageContentsBatchAsync(messages, cancellationToken);
        return messages;
    }

    public virtual async Task LoadMessageContentsBatchAsync(
        IReadOnlyCollection<Message> messages,
        CancellationToken cancellationToken = default)
    {
        if (messages == null || messages.Count == 0)
        {
            return;
        }

        var db = await GetDbContextAsync();

        // 1. 批量无跟踪加载单层引用消息
        var quoteIds = messages
            .Where(x => x.QuoteMessageId.HasValue && x.QuoteMessage == null)
            .Select(x => x.QuoteMessageId!.Value)
            .Distinct()
            .ToList();

        var allTargetMessages = new List<Message>(messages);
        if (quoteIds.Count > 0)
        {
            var existingMap = messages.ToDictionary(x => x.Id);
            var missingQuoteIds = quoteIds.Where(id => !existingMap.ContainsKey(id)).ToList();
            var fetchedQuotes = missingQuoteIds.Count == 0
                ? []
                : await db.Message.AsNoTracking()
                    .Where(x => missingQuoteIds.Contains(x.Id))
                    .ToListAsync(cancellationToken);

            var quoteMap = new Dictionary<long, Message>(existingMap);
            foreach (var q in fetchedQuotes)
            {
                quoteMap[q.Id] = q;
                allTargetMessages.Add(q);
            }

            foreach (var msg in messages)
            {
                if (msg.QuoteMessageId.HasValue && msg.QuoteMessage == null &&
                    quoteMap.TryGetValue(msg.QuoteMessageId.Value, out var qMsg))
                {
                    msg.AttachQuoteMessage(qMsg);
                }
            }
        }

        // 2. 仅按本批消息实际出现的 MessageType 分组批量投影内容表（避免 13 张子表笛卡尔积 Join 与 N+1 懒加载）
        var messageById = allTargetMessages
            .Where(x => !x.IsRollbacked && !x.RollbackTime.HasValue)
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => g.ToList());
        if (messageById.Count == 0)
        {
            return;
        }

        var byType = allTargetMessages
            .Where(x => !x.IsRollbacked && !x.RollbackTime.HasValue && x.MessageType != MessageTypes.Template)
            .GroupBy(x => x.MessageType);

        foreach (var group in byType)
        {
            var ids = group.Select(x => x.Id).Distinct().ToList();
            if (ids.Count == 0) continue;

            switch (group.Key)
            {
                case MessageTypes.Text:
                    {
                        var rows = await db.Set<TextContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.TextContentList.Count == 0) m.TextContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Cmd:
                    {
                        var rows = await db.Set<CmdContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.CmdContentList.Count == 0) m.CmdContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Image:
                    {
                        var rows = await db.Set<ImageContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.ImageContentList.Count == 0) m.ImageContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Sound:
                    {
                        var rows = await db.Set<SoundContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.SoundContentList.Count == 0) m.SoundContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Video:
                    {
                        var rows = await db.Set<VideoContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.VideoContentList.Count == 0) m.VideoContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.File:
                    {
                        var rows = await db.Set<FileContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.FileContentList.Count == 0) m.FileContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Link:
                    {
                        var rows = await db.Set<LinkContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.LinkContentList.Count == 0) m.LinkContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Html:
                    {
                        var rows = await db.Set<HtmlContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.HtmlContentList.Count == 0) m.HtmlContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Article:
                    {
                        var rows = await db.Set<ArticleContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.ArticleContentList.Count == 0) m.ArticleContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Location:
                    {
                        var rows = await db.Set<LocationContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.LocationContentList.Count == 0) m.LocationContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.Contacts:
                    {
                        var rows = await db.Set<ContactsContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.ContactsContentList.Count == 0) m.ContactsContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.RedEnvelope:
                    {
                        var rows = await db.Set<RedEnvelopeContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.RedEnvelopeContentList.Count == 0) m.RedEnvelopeContentList.Add(r.Content);
                        break;
                    }
                case MessageTypes.History:
                    {
                        var rows = await db.Set<HistoryContent>().AsNoTracking()
                            .SelectMany(c => c.MessageList.Where(m => ids.Contains(m.Id)), (c, m) => new { MessageId = m.Id, Content = c })
                            .ToListAsync(cancellationToken);
                        foreach (var r in rows)
                            foreach (var m in messageById[r.MessageId])
                                if (m.HistoryContentList.Count == 0) m.HistoryContentList.Add(r.Content);
                        break;
                    }
            }
        }
    }



    public virtual async Task<Message> InsertForwardedMessageAsync(
        Message message,
        IContentEntity existingContent,
        CancellationToken cancellationToken = default)
    {
        var db = await GetDbContextAsync();
        if (existingContent != null)
        {
            var unproxied = Castle.DynamicProxy.ProxyUtil.GetUnproxiedInstance(existingContent);
            var entry = db.Entry(unproxied);
            if (entry.State == EntityState.Detached)
            {
                entry.State = EntityState.Unchanged;
            }
        }
        return await InsertAsync(message, autoSave: true, cancellationToken: cancellationToken);
    }

    public virtual async Task<List<(Guid Id, string Container, string Name, Guid? StorageObjectId)>> ClaimExpiredTempBlobsAsync(
        DateTime now,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        var db = await GetDbContextAsync();
        var candidates = await db.Blob
            .AsNoTracking()
            .Where(x => !x.IsDeleted &&
                x.Status == BlobStatus.Temp &&
                x.ExpireTime.HasValue &&
                x.ExpireTime.Value < now &&
                x.RefCount <= 0)
            .OrderBy(x => x.ExpireTime)
            .Take(batchSize)
            .Select(x => new { x.Id, x.Container, x.Name, x.StorageObjectId })
            .ToListAsync(cancellationToken);

        var claimed = new List<(Guid Id, string Container, string Name, Guid? StorageObjectId)>(candidates.Count);
        foreach (var item in candidates)
        {
            var stamp = Guid.NewGuid().ToString("N");
            var affected = await db.Blob
                .Where(x => x.Id == item.Id &&
                    !x.IsDeleted &&
                    x.Status == BlobStatus.Temp &&
                    x.RefCount <= 0 &&
                    x.ExpireTime.HasValue &&
                    x.ExpireTime.Value < now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BlobStatus.Expired)
                    .SetProperty(b => b.IsDeleted, true)
                    .SetProperty(b => b.DeletionTime, now)
                    .SetProperty(b => b.LastModificationTime, now)
                    .SetProperty(b => b.ConcurrencyStamp, stamp),
                    cancellationToken);

            if (affected == 1)
            {
                claimed.Add((item.Id, item.Container, item.Name, item.StorageObjectId));
            }
        }

        return claimed;
    }

    public virtual async Task<bool> TryIncrementBlobObjectRefCountAsync(
        Guid storageObjectId,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        var db = await GetDbContextAsync();
        var stamp = Guid.NewGuid().ToString("N");
        var affected = await db.BlobObject
            .Where(x => x.Id == storageObjectId &&
                !x.IsDeleted &&
                x.Status == BlobObjectStatus.Ready)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.RefCount, o => o.RefCount + 1)
                .SetProperty(o => o.LastModificationTime, now)
                .SetProperty(o => o.ConcurrencyStamp, stamp),
                cancellationToken);

        return affected == 1;
    }

    //public virtual async Task<int> IncrementRecorderAsync(List<long> messageIdList)
    //{
    //    var context = await GetDbContextAsync();

    //    return await context.Message
    //        .Where(x => messageIdList.Contains(x.Id))
    //        .ExecuteUpdateAsync(s => s
    //            .SetProperty(b => b.FavoritedCount, b => context.FavoritedRecorder.Count(f => f.MessageId == b.Id))
    //            .SetProperty(b => b.ReadedCount, b => context.ReadedRecorder.Count(f => f.MessageId == b.Id))
    //            .SetProperty(b => b.OpenedCount, b => context.OpenedRecorder.Count(f => f.MessageId == b.Id))
    //        );
    //}
}
