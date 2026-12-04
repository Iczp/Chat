using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageReports;

public class MessageReportFactRepository(
    IDbContextProvider<ChatDbContext> dbContextProvider,
    IUnitOfWorkManager unitOfWorkManager)
    : ChatRepositoryBase<MessageReportFact, long>(dbContextProvider), IMessageReportFactRepository
{
    public virtual async Task<int> ApplyPendingAsync(
        int batchSize,
        MessageReportTypes? reportType = null,
        long? dateBucket = null,
        CancellationToken cancellationToken = default)
    {
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var context = await GetDbContextAsync();
        var query = context.MessageReportFacts.Where(fact => fact.AppliedBatchId == null);
        if (reportType.HasValue)
        {
            query = query.Where(fact => fact.ReportType == reportType.Value);
        }
        if (dateBucket.HasValue)
        {
            query = query.Where(fact => fact.DateBucket == dateBucket.Value);
        }

        var facts = await query.OrderBy(fact => fact.Id)
            .Take(Math.Clamp(batchSize, 1, 512))
            .ToListAsync(cancellationToken);

        foreach (var group in facts.GroupBy(fact => fact.ReportType).OrderBy(group => group.Key))
        {
            switch (group.Key)
            {
                case MessageReportTypes.Hour:
                    await ApplyAsync(context, context.MessageReportHour, group, cancellationToken);
                    break;
                case MessageReportTypes.Day:
                    await ApplyAsync(context, context.MessageReportDay, group, cancellationToken);
                    break;
                case MessageReportTypes.Month:
                    await ApplyAsync(context, context.MessageReportMonth, group, cancellationToken);
                    break;
                default:
                    throw new InvalidOperationException("Unsupported message report granularity.");
            }
        }

        // A concurrent flush either applies the same fact or advances its report's
        // version. EF concurrency checks (or the report's unique index on insert)
        // reject the stale batch and the work unit rolls back every affected row.
        await uow.CompleteAsync(cancellationToken);
        return facts.Count;
    }

    private async Task ApplyAsync<T>(
        ChatDbContext context,
        DbSet<T> totals,
        IEnumerable<MessageReportFact> facts,
        CancellationToken cancellationToken) where T : MessageReportBase, new()
    {
        var ids = facts.Select(fact => fact.Id).ToArray();
        var buckets = context.MessageReportFacts.Where(fact => ids.Contains(fact.Id))
            .Select(fact => new { fact.SessionId, fact.DateBucket, fact.MessageType })
            .Distinct();
        var reports = await (
            from total in totals
            join bucket in buckets
                on new { total.SessionId, total.DateBucket, total.MessageType } equals bucket
            select total)
            .ToDictionaryAsync(total => (total.SessionId, total.DateBucket, total.MessageType), cancellationToken);

        foreach (var group in facts.GroupBy(fact => (fact.SessionId, fact.DateBucket, fact.MessageType)))
        {
            if (!reports.TryGetValue(group.Key, out var report))
            {
                report = new T
                {
                    SessionId = group.Key.SessionId,
                    DateBucket = group.Key.DateBucket,
                    MessageType = group.Key.MessageType
                };
                report.SetId(GuidGenerator.Create());
                totals.Add(report);
            }

            var batchId = checked(report.AppliedThroughBatchId + 1);
            report.AppliedThroughBatchId = batchId;
            report.Count = checked(report.Count + group.Sum(fact => fact.Delta));
            foreach (var fact in group)
            {
                fact.MarkApplied(batchId);
            }
        }
    }

    public virtual async Task<IQueryable<MessageReportAdminItemModel>> GetTotalsAsync(
        MessageReportTypes reportType,
        bool includePending)
    {
        var context = await GetDbContextAsync();
        IQueryable<MessageReportBase> totals = reportType switch
        {
            MessageReportTypes.Hour => context.MessageReportHour,
            MessageReportTypes.Day => context.MessageReportDay,
            MessageReportTypes.Month => context.MessageReportMonth,
            _ => throw new ArgumentOutOfRangeException(nameof(reportType))
        };
        var baseline = totals.Select(report => new MessageReportAdminItemModel
        {
            SessionId = report.SessionId,
            DateBucket = report.DateBucket,
            MessageType = report.MessageType,
            Count = report.Count
        });

        if (!includePending)
        {
            return baseline;
        }

        var pending = context.MessageReportFacts
            .Where(fact => fact.ReportType == reportType && fact.AppliedBatchId == null)
            .Select(fact => new MessageReportAdminItemModel
            {
                SessionId = fact.SessionId,
                DateBucket = fact.DateBucket,
                MessageType = fact.MessageType,
                Count = fact.Delta
            });

        return baseline.Concat(pending)
            .GroupBy(report => new { report.SessionId, report.DateBucket, report.MessageType })
            .Select(bucket => new MessageReportAdminItemModel
            {
                SessionId = bucket.Key.SessionId,
                DateBucket = bucket.Key.DateBucket,
                MessageType = bucket.Key.MessageType,
                Count = bucket.Sum(report => report.Count)
            });
    }
}
