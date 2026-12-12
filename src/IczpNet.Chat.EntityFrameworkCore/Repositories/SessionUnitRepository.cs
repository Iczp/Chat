using EFCore.BulkExtensions;
using IczpNet.AbpCommons.Extensions;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.SessionUnits;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Linq.Expressions;
using System.Text;
using System.Threading;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Repositories;

public class SessionUnitRepository(IDbContextProvider<ChatDbContext> dbContextProvider) : ChatRepositoryBase<SessionUnit, Guid>(dbContextProvider), ISessionUnitRepository
{
    public async Task LockForReadReceiptAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var context = await GetDbContextAsync();
        if (!context.Database.IsSqlServer()) return;
        if (context.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Read receipt locking requires an active transaction.");

        // Acquire X directly. An update lock could deadlock on conversion against
        // the shared lock held by the counter flush MERGE under repeatable read.
        var entity = context.Model.FindEntityType(typeof(SessionUnit))!;
        var table = context.GetService<ISqlGenerationHelper>()
            .DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
        var sql = $"SELECT [Id] FROM {table} WITH (XLOCK, ROWLOCK) WHERE [Id] = {{0}}";
        await context.Database.ExecuteSqlRawAsync(sql, new object[] { id }, cancellationToken);
    }

    public bool IsDeadlock(Exception exception)
    {
        for (var error = exception; error != null; error = error.InnerException)
            if (error is SqlException { Number: 1205 }) return true;
        return false;
    }

    protected virtual async Task<string> GetTableNameAsync(ChatDbContext context, Type typeofEntity)
    {
        return await GetTableNameForEntityAsync(context, typeofEntity);
    }

    protected virtual async Task<string> GetTableNameAsync(Type typeofEntity)
    {
        var context = await GetDbContextAsync();

        return await GetTableNameAsync(context, typeofEntity);
    }
    protected virtual Task<string> GetTableNameForEntityAsync(ChatDbContext context, Type typeofEntity)
    {
        var entityType = context.Model.FindEntityType(typeof(SessionUnit));
        var schema = entityType.GetSchema();
        var tableName = entityType.GetTableName();
        if (string.IsNullOrWhiteSpace(tableName))
        {
            tableName = "dbo";
        }
        var table = $"{schema}.{tableName}";
        return Task.FromResult(table);
    }

    private static Expression<Func<SessionUnit, bool>> GetSessionUnitPredicate(DateTime messageCreationTime, Guid? sessionId = null)
    {
        var express = SessionUnit.GetActivePredicate(messageCreationTime);

        if (sessionId.HasValue)
        {
            express = express.And(x => x.SessionId == sessionId);
        }
        return express;
    }

    private async Task<IQueryable<SessionUnit>> GetQueryableAsync(DateTime messageCreationTime, Guid? sessionId = null)
    {
        var context = await GetDbContextAsync();

        var predicate = GetSessionUnitPredicate(messageCreationTime, sessionId);

        return context.SessionUnit.Where(predicate);
    }

    protected virtual Task<int> BatchUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, List<Guid> sessionUnitIdList = null)
    {
        return BatchUpdateLastMessageIdByEf7Async(sessionId, lastMessageId);
    }

    [Obsolete("使用 BatchUpdateLastMessageIdAsync")]
    protected virtual async Task<int> BatchUpdateLastMessageIdBySqlAsync(Guid sessionId, long lastMessageId, List<Guid> sessionUnitIdList = null)
    {
        var context = await GetDbContextAsync();

        var table = await GetTableNameAsync(context, typeof(SessionUnit));

        var sql = @$"Update {table} set {nameof(SessionUnit.LastMessageId)}=@LastMessageId where {nameof(SessionUnit.SessionId)}=@SessionId and [{nameof(SessionUnit.IsDeleted)}]=@IsDeleted and {nameof(SessionUnit.LastMessageId)}<@LastMessageId";

        var parameters = new List<SqlParameter>()
        {
            new SqlParameter("@LastMessageId", lastMessageId),
            new SqlParameter("@SessionId", sessionId),
            new SqlParameter("@IsDeleted", false),
        };

        if (sessionUnitIdList.IsAny())
        {
            sql += " and id in(@SessionUnitIdList)";
            parameters.Add(new SqlParameter("@SessionUnitIdList", sessionUnitIdList));
        }

        return await context.Database.ExecuteSqlRawAsync(sql, parameters);
    }

    protected virtual async Task<int> BatchUpdateLastMessageIdByEf7Async(Guid sessionId, long lastMessageId, List<Guid> sessionUnitIdList = null)
    {
        var context = await GetDbContextAsync();

        ////EF7.0  https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-7.0/whatsnew
        return await context.SessionUnit
            .Where(x => x.SessionId == sessionId && !x.IsDeleted)
            .WhereIf(sessionUnitIdList.IsAny(), x => sessionUnitIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastMessageId, b => lastMessageId)
            //.SetProperty(b => b.LastModificationTime, b => Clock.Now)
            );
    }

    protected virtual async Task<int> UpdateSenderLastMessageIdAsync(IQueryable<SessionUnit> query, Guid senderSessionUnitId, long lastMessageId, long? ticks)
    {
        var newTicks = ticks ?? new DateTimeOffset(Clock.Now).ToUnixTimeMilliseconds();
        return await query
             .Where(x => x.Id == senderSessionUnitId)
             .Where(x => x.LastMessageId == null || x.LastMessageId < lastMessageId)
             .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                 .SetProperty(b => b.LastMessageId, b => lastMessageId)
                 .SetProperty(b => b.Ticks, b => newTicks)
             );
    }

    public virtual async Task<int> UpdateLastMessageIdAsync(Guid senderSessionUnitId, long lastMessageId)
    {
        var query = await GetQueryableAsync(Clock.Now, null);

        return await UpdateSenderLastMessageIdAsync(query, senderSessionUnitId, lastMessageId, new DateTimeOffset(Clock.Now).ToUnixTimeMilliseconds());
    }

    public virtual async Task<int> UpdateTicksAsync(Guid senderSessionUnitId, long? ticks)
    {
        var query = await GetQueryableAsync(Clock.Now, null);

        return await query
            .Where(x => x.Id == senderSessionUnitId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                .SetProperty(b => b.Ticks, b => ticks ?? new DateTimeOffset(Clock.Now).ToUnixTimeMilliseconds())
            );
    }

    public virtual async Task<int> IncrementPublicBadgeAndRemindAllCountAndUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, DateTime messageCreationTime, Guid senderSessionUnitId, bool isRemindAll)
    {
        var query = (await GetQueryableAsync(messageCreationTime, sessionId));

        var ticks = new DateTimeOffset(messageCreationTime).ToUnixTimeMilliseconds(); //messageCreationTime.Ticks;

        await UpdateSenderLastMessageIdAsync(query, senderSessionUnitId, lastMessageId, ticks);

        query = query.Where(x => x.Id != senderSessionUnitId);

        if (isRemindAll)
        {
            return await query
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.PublicBadge, b => b.PublicBadge + 1)
                    .SetProperty(b => b.LastMessageId, b => lastMessageId)
                    .SetProperty(b => b.Ticks, b => ticks)
                    .SetProperty(b => b.RemindAllCount, b => b.RemindAllCount + 1)
                );
        }

        return await query
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.PublicBadge, b => b.PublicBadge + 1)
                .SetProperty(b => b.LastMessageId, b => lastMessageId)
                .SetProperty(b => b.Ticks, b => ticks)
            );
    }

    public async Task<int> IncrementPrivateBadgeAndUpdateLastMessageIdAsync(Guid sessionId, long lastMessageId, DateTime messageCreationTime, Guid senderSessionUnitId, List<Guid> destinationSessionUnitIdList)
    {
        var query = await GetQueryableAsync(messageCreationTime, sessionId);

        var ticks = new DateTimeOffset(messageCreationTime).ToUnixTimeMilliseconds();// messageCreationTime.Ticks;

        await UpdateSenderLastMessageIdAsync(query, senderSessionUnitId, lastMessageId, ticks);

        query = query.Where(x => x.Id != senderSessionUnitId);

        return await query
            .Where(x => destinationSessionUnitIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                .SetProperty(b => b.PublicBadge, b => b.PublicBadge + 1)
                .SetProperty(b => b.PrivateBadge, b => b.PrivateBadge + 1)
                .SetProperty(b => b.LastMessageId, b => lastMessageId)
                .SetProperty(b => b.Ticks, b => ticks)
            );
    }

    public virtual async Task<int> IncrementRemindMeCountAsync(Guid sessionId, DateTime messageCreationTime, List<Guid> destinationSessionUnitIdList)
    {
        var query = await GetQueryableAsync(messageCreationTime, sessionId);

        return await query
            .Where(x => destinationSessionUnitIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.RemindMeCount, b => b.RemindMeCount + 1)
            );
    }


    public virtual async Task<int> IncrementFollowingCountAsync(Guid sessionId, DateTime messageCreationTime, List<Guid> destinationSessionUnitIdList)
    {
        var query = await GetQueryableAsync(messageCreationTime, sessionId);

        return await query
            .Where(x => destinationSessionUnitIdList.Contains(x.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.FollowingCount, b => b.FollowingCount + 1)
            );
    }

    //public virtual async Task<int> BatchUpdateNameAsync(long chatObjectId, string name, string nameSpelling, string nameSpellingAbbreviation)
    //{
    //    var query = await GetQueryableAsync(Clock.Now);

    //    var a = await query
    //         .Where(x => x.SessionUnitId == chatObjectId)
    //         .ExecuteUpdateAsync(s => s
    //             .SetProperty(b => b.OwnerName, b => name)
    //             .SetProperty(b => b.OwnerNameSpellingAbbreviation, b => nameSpellingAbbreviation)
    //         );
    //    var b = await query
    //         .Where(x => x.DestinationId == chatObjectId)
    //         .ExecuteUpdateAsync(s => s
    //             .SetProperty(b => b.DestinationName, b => name)
    //             .SetProperty(b => b.DestinationNameSpellingAbbreviation, b => nameSpellingAbbreviation)
    //         );
    //    return a + b;
    //}

    public virtual async Task<int> BatchUpdateAppUserIdAsync(long chatObjectId, Guid appUserId)
    {
        var query = await GetQueryableAsync(Clock.Now, sessionId: null);

        return await query
            .Where(x => x.OwnerId == chatObjectId)
            .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.AppUserId, b => appUserId)
             );
    }


    /// <inheritdoc />
    public virtual async Task<SessionUnit> UpdateCountersync(SessionUnitCounterInfo info)
    {
        var context = await GetDbContextAsync();

        Logger.LogInformation($"{nameof(UpdateCountersync)} {nameof(SessionUnitCounterInfo)}:{info}");

        //更新已读消息
        var count = await context.SessionUnitSetting
            .Where(x => x.SessionUnitId == info.Id)
            .Where(x => x.ReadMessageId < info.ReadMessageId)
            .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.ReadMessageId, b => info.ReadMessageId)
             );

        //更新角标
        //return 
        await context.SessionUnit
            .Where(x => x.Id == info.Id)
            .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.PublicBadge, b => info.PublicBadge)
                 .SetProperty(b => b.PrivateBadge, b => info.PrivateBadge)
                 .SetProperty(b => b.FollowingCount, b => info.FollowingCount)
                 .SetProperty(b => b.RemindMeCount, b => info.RemindMeCount)
                 .SetProperty(b => b.RemindAllCount, b => info.RemindAllCount)
                 .SetProperty(b => b.LastModificationTime, b => Clock.Now)
             );

        // 确保更新已经提交
        //await context.SaveChangesAsync();

        // 清除缓存
        //context.ChangeTracker.Clear();

        // 重新查询最新数据
        var entity = await context.SessionUnit.AsNoTracking().Where(x => x.Id == info.Id).FirstOrDefaultAsync();

        Logger.LogInformation($"{nameof(UpdateCountersync)} after update:{nameof(entity.LastMessageId)}={entity.LastMessageId}, {nameof(entity.PublicBadge)}={entity.PublicBadge}");

        return entity;
    }

    public async Task<long> ClearBadgeAsync(long ownerId)
    {
        var stopwatch = Stopwatch.StartNew();
        var unitsOfWork = LazyServiceProvider.LazyGetRequiredService<IUnitOfWorkManager>();
        using var unitOfWork = unitsOfWork.Begin(requiresNew: true, isTransactional: true);
        var context = await GetDbContextAsync();
        Logger.LogInformation("{method} ownerId:{ownerId} [START]", nameof(ClearBadgeAsync), ownerId);

        var units = context.SessionUnit.Where(unit => unit.OwnerId == ownerId);
        var settings = context.SessionUnitSetting
            .Where(setting => units.Any(unit => unit.Id == setting.SessionUnitId))
            .Select(setting => new
            {
                Setting = setting,
                SessionHead = units.Where(unit => unit.Id == setting.SessionUnitId && unit.SessionId.HasValue)
                    .Select(unit => (long?)unit.Session.LastMessageSeq).SingleOrDefault() ?? 0L
            });
        await settings.ExecuteUpdateAsync(setters => setters
            .SetProperty(row => row.Setting.ClearBadgeSessionSeq, row => row.SessionHead)
            .SetProperty(row => row.Setting.BadgeAppliedSeq, row => row.SessionHead)
            .SetProperty(row => row.Setting.CounterVersion, row => row.Setting.CounterVersion + 1));

        var result = await context.SessionUnit
            .Where(x => x.OwnerId == ownerId)
            .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.PublicBadge, b => 0)
                 .SetProperty(b => b.PrivateBadge, b => 0)
                 .SetProperty(b => b.FollowingCount, b => 0)
                 .SetProperty(b => b.RemindMeCount, b => 0)
                 .SetProperty(b => b.RemindAllCount, b => 0)
                 .SetProperty(b => b.LastModificationTime, b => Clock.Now)
             );
        await unitOfWork.CompleteAsync();
        Logger.LogInformation("{method} ownerId:{ownerId},[END] Elapsed:{elapsed}ms", nameof(ClearBadgeAsync), ownerId, stopwatch.ElapsedMilliseconds);
        return result;
    }

    /// <summary>
    /// 持久化更新会话单元盒子归属用途：
    /// 支持指定 boxId 进行盒子归档，或传入 null 将其从盒子移出（将数据库 BoxId 列设为 NULL）
    /// </summary>
    public async Task<long> UpdateBoxAsync(Guid id, Guid? boxId)
    {
        var stopwatch = Stopwatch.StartNew();
        var context = await GetDbContextAsync();
        Logger.LogInformation("{method} boxId:{boxId} [START]", nameof(UpdateBoxAsync), boxId);

        // 修复消息盒子
        var result = await context.SessionUnit
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s
                 .SetProperty(b => b.BoxId, b => boxId)
                 .SetProperty(b => b.LastModificationTime, b => Clock.Now)
             );
        Logger.LogInformation("{method} boxId:{boxId},[END] Elapsed:{elapsed}ms", nameof(UpdateBoxAsync), boxId, stopwatch.ElapsedMilliseconds);
        return result;
    }

    public async Task<int> BatchUpdateAsync(List<SessionUnitCacheItem> items)
    {
        if (items.Count == 0) return 0;

        var context = await GetDbContextAsync();
        var ids = items.Select(item => item.Id).ToList();
        // FlushDirtyProcessingJob keeps these reads stable through the bulk write
        // in the same repeatable-read transaction.
        var state = await context.SessionUnit.AsNoTracking().Where(unit => ids.Contains(unit.Id))
            .Select(unit => new
            {
                unit.Id, unit.LastMessageId, unit.Setting.CounterVersion,
                unit.Setting.ClearBadgeSessionSeq, unit.Setting.BadgeAppliedSeq
            })
            .ToDictionaryAsync(unit => unit.Id);
        var current = new List<SessionUnitCacheItem>();
        var staleWithKnownBaseline = new List<Guid>();
        var unsequenced = new List<Guid>();
        foreach (var item in items)
        {
            if (!state.TryGetValue(item.Id, out var unit)) continue;
            if (item.CounterVersion.GetValueOrDefault() != unit.CounterVersion)
            {
                if (unit.ClearBadgeSessionSeq.HasValue) staleWithKnownBaseline.Add(unit.Id);
                continue;
            }
            if (!unit.LastMessageId.HasValue || unit.LastMessageId <= item.LastMessageId)
            {
                current.Add(item);
                if (unit.BadgeAppliedSeq > 0) unsequenced.Add(unit.Id);
            }
        }

        // Legacy cache increments do not certify a contiguous SessionSeq window.
        if (unsequenced.Count != 0)
        {
            await context.SessionUnitSetting.Where(setting => unsequenced.Contains(setting.SessionUnitId))
                .ExecuteUpdateAsync(setters => setters.SetProperty(setting => setting.BadgeAppliedSeq, 0L));
        }
        var persisted = await BatchUpdateBulkExtensionsAsync(current);
        return persisted + await RestoreBadgeProjectionsAsync(staleWithKnownBaseline);
    }

    [UnitOfWork(true)]
    public async Task<int> RestoreBadgeProjectionsAsync(List<Guid> unitIds)
    {
        if (unitIds.Count == 0) return 0;

        var context = await GetDbContextAsync();
        var units = context.SessionUnit.IgnoreAutoIncludes().Where(unit => unitIds.Contains(unit.Id) && unit.SessionId.HasValue &&
            unit.Setting.ClearBadgeSessionSeq.HasValue);
        var settings = units.Select(unit => new { unit.Setting, SessionHead = unit.Session.LastMessageSeq });
        await settings.ExecuteUpdateAsync(setters =>
            setters.SetProperty(row => row.Setting.BadgeAppliedSeq, row => row.SessionHead));

        var scopes = units.Select(unit => new
        {
            Unit = unit,
            ReadSessionSeq = context.Message.Where(message => message.SessionId == unit.SessionId &&
                message.Id == unit.Setting.ReadMessageId).Select(message => (long?)message.SessionSeq).FirstOrDefault() ?? 0L
        });
        var visible = from scope in scopes
            join message in context.Message on scope.Unit.SessionId equals message.SessionId
            where
                scope.Unit.Setting.IsEnabled && !scope.Unit.Setting.IsKilled && !scope.Unit.Session.IsDeleted &&
                !message.IsRollbacked && !message.RollbackTime.HasValue &&
                message.SenderSessionUnitId != scope.Unit.Id && message.SenderId != scope.Unit.OwnerId &&
                (!message.IsPrivate || message.ReceiverSessionUnitId == scope.Unit.Id) &&
                (!scope.Unit.Setting.StartMessageId.HasValue || message.Id > scope.Unit.Setting.StartMessageId) &&
                (!scope.Unit.Setting.EndMessageId.HasValue || message.Id <= scope.Unit.Setting.EndMessageId) &&
                (!scope.Unit.Setting.HistoryFristTime.HasValue || message.CreationTime >= scope.Unit.Setting.HistoryFristTime) &&
                (!scope.Unit.Setting.HistoryLastTime.HasValue || message.CreationTime < scope.Unit.Setting.HistoryLastTime) &&
                (!scope.Unit.Setting.ClearTime.HasValue || message.CreationTime > scope.Unit.Setting.ClearTime) &&
                (!scope.Unit.Setting.ReadMessageId.HasValue ||
                    (scope.ReadSessionSeq > 0 ? message.SessionSeq > scope.ReadSessionSeq ||
                        (message.SessionSeq == 0 && message.Id > scope.Unit.Setting.ReadMessageId) :
                        message.Id > scope.Unit.Setting.ReadMessageId)) &&
                (scope.Unit.Setting.ClearBadgeSessionSeq == 0 || message.SessionSeq > scope.Unit.Setting.ClearBadgeSessionSeq) &&
                message.SessionSeq <= scope.Unit.Setting.BadgeAppliedSeq &&
                !message.DeletedList.Any(record => record.SessionUnitId == scope.Unit.Id)
            select new { UnitId = scope.Unit.Id, message.Id, message.IsPrivate, message.IsRemindAll };
        var facts = from message in visible
            join reminder in context.MessageReminder
                on new { SessionUnitId = message.UnitId, MessageId = message.Id }
                equals new { reminder.SessionUnitId, reminder.MessageId } into reminders
            from reminder in reminders.DefaultIfEmpty()
            join follower in context.MessageFollower
                on new { SessionUnitId = message.UnitId, MessageId = message.Id }
                equals new { follower.SessionUnitId, follower.MessageId } into followers
            from follower in followers.DefaultIfEmpty()
            select new { message.UnitId, message.IsPrivate, message.IsRemindAll, Reminder = reminder != null, Follower = follower != null };
        var totals = facts.GroupBy(row => row.UnitId).Select(group => new
        {
            Id = group.Key,
            PublicBadge = (int?)group.Count(row => !row.IsPrivate),
            PrivateBadge = (int?)group.Count(row => row.IsPrivate),
            RemindAllCount = (int?)group.Count(row => row.IsRemindAll),
            RemindMeCount = (int?)group.Count(row => row.Reminder),
            FollowingCount = (int?)group.Count(row => row.Follower)
        });
        var restored = await (from unit in units.AsTracking()
            join total in totals on unit.Id equals total.Id into summaries
            from total in summaries.DefaultIfEmpty()
            select new
            {
                Unit = unit,
                PublicBadge = total.PublicBadge ?? 0,
                PrivateBadge = total.PrivateBadge ?? 0,
                RemindAllCount = total.RemindAllCount ?? 0,
                RemindMeCount = total.RemindMeCount ?? 0,
                FollowingCount = total.FollowingCount ?? 0
            }).ToListAsync();
        foreach (var row in restored)
        {
            var entry = context.Entry(row.Unit);
            entry.Property(unit => unit.PublicBadge).CurrentValue = row.PublicBadge;
            entry.Property(unit => unit.PrivateBadge).CurrentValue = row.PrivateBadge;
            entry.Property(unit => unit.RemindAllCount).CurrentValue = row.RemindAllCount;
            entry.Property(unit => unit.RemindMeCount).CurrentValue = row.RemindMeCount;
            entry.Property(unit => unit.FollowingCount).CurrentValue = row.FollowingCount;
        }
        await context.SaveChangesAsync();
        return restored.Count;
    }

    protected virtual async Task<int> BatchUpdateSqlRawAsync(List<SessionUnitCacheItem> items)
    {
        if (items == null || items.Count == 0) return 0;

        var context = await GetDbContextAsync();
        var table = await GetTableNameAsync(context, typeof(SessionUnit));
        int totalEffectedRows = 0;

        // 每 200 条处理一次，防止参数超过 2100 个限制
        foreach (var batch in items.Chunk(200))
        {
            var sqlBuilder = new StringBuilder();
            var parameters = new List<SqlParameter>();
            int i = 0;

            foreach (var item in batch)
            {
                // 为每一行生成唯一的参数名
                string id = $"@Id_{i}";
                string lastMessageId = $"@LastMessageId_{i}";
                string publicBadge = $"@PublicBadge_{i}";
                string privateBadge = $"@PrivateBadge_{i}";
                string followingCount = $"@FollowingCount_{i}";
                string remindAllCount = $"@RemindAllCount_{i}";
                string remindMeCount = $"@RemindMeCount_{i}";
                var ticks = $"@Ticks_{i}";
                var sorting = $"@Sorting_{i}";

                sqlBuilder.AppendLine($@"
                UPDATE {table} 
                SET 
                    [{nameof(SessionUnit.LastMessageId)}] = {lastMessageId},
                    [{nameof(SessionUnit.PublicBadge)}] = {publicBadge},
                    [{nameof(SessionUnit.PrivateBadge)}] = {privateBadge},
                    [{nameof(SessionUnit.FollowingCount)}] = {followingCount},
                    [{nameof(SessionUnit.RemindAllCount)}] = {remindAllCount},
                    [{nameof(SessionUnit.RemindMeCount)}] = {remindMeCount},
                    [{nameof(SessionUnit.Ticks)}] = {ticks},
                    [{nameof(SessionUnit.Sorting)}] = {sorting}
                WHERE [{nameof(SessionUnit.Id)}] = {id} AND [{nameof(SessionUnit.LastMessageId)}] <= {lastMessageId}");

                parameters.Add(new SqlParameter(id, item.Id));
                parameters.Add(new SqlParameter(lastMessageId, item.LastMessageId));
                parameters.Add(new SqlParameter(publicBadge, item.PublicBadge));
                parameters.Add(new SqlParameter(privateBadge, item.PrivateBadge));
                parameters.Add(new SqlParameter(followingCount, item.FollowingCount));
                parameters.Add(new SqlParameter(remindAllCount, item.RemindAllCount));
                parameters.Add(new SqlParameter(remindMeCount, item.RemindMeCount));
                parameters.Add(new SqlParameter(ticks, item.Ticks));
                parameters.Add(new SqlParameter(sorting, item.Sorting));

                i++;
            }

            // 一次性发送这 200 条 UPDATE 语句
            totalEffectedRows += await context.Database.ExecuteSqlRawAsync(sqlBuilder.ToString(), parameters.ToArray());
        }

        return totalEffectedRows;
    }
    protected virtual async Task<int> BatchUpdateBulkExtensionsAsync(List<SessionUnitCacheItem> items)
    {
        if (items == null || items.Count == 0)
            return 0;

        var context =
            await GetDbContextAsync();

        var entities =
            items.Select(x => new SessionUnit(
            x.Id,
            x.LastMessageId.Value,
            x.PublicBadge,
            x.PrivateBadge,
            x.FollowingCount,
            x.RemindAllCount,
            x.RemindMeCount,
            x.Ticks,
            x.Sorting
        ))
            .ToList();

        await context.BulkUpdateAsync(
            entities,
            new BulkConfig
            {
                BatchSize = 1000,
                // 只更新指定字段
                PropertiesToInclude =
                [
                    nameof(SessionUnit.LastMessageId),
                    nameof(SessionUnit.PublicBadge),
                    nameof(SessionUnit.PrivateBadge),
                    nameof(SessionUnit.FollowingCount),
                    nameof(SessionUnit.RemindAllCount),
                    nameof(SessionUnit.RemindMeCount),
                    nameof(SessionUnit.Ticks),
                    nameof(SessionUnit.Sorting)
                ]
            });

        return entities.Count;
    }
}
