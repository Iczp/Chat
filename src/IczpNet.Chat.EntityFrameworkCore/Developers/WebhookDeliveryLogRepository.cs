using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;

namespace IczpNet.Chat.Developers;

public class WebhookDeliveryLogRepository(IDbContextProvider<ChatDbContext> contextProvider)
    : ChatRepositoryBase<WebhookDeliveryLog, Guid>(contextProvider), IWebhookDeliveryLogRepository
{
    public async Task<List<Guid>> GetDueIdsAsync(DateTime now, int limit, CancellationToken cancellationToken) =>
        await Due(await GetDbSetAsync(), now).AsNoTracking()
            .OrderBy(delivery => delivery.NextAttemptAt).ThenBy(delivery => delivery.Id)
            .Select(delivery => delivery.Id).Take(Math.Clamp(limit, 1, 100)).ToListAsync(cancellationToken);

    public async Task<bool> TryScheduleAsync(Guid id, DateTime now, DateTime retryAt, CancellationToken cancellationToken)
    {
        var due = Due(await GetDbSetAsync(), now).Where(delivery => delivery.Id == id);
        if (await due.Where(delivery => delivery.AttemptCount < WebhookDeliveryLog.MaxAttempts)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(delivery => delivery.Status, WebhookDeliveryStatus.Scheduled)
                .SetProperty(delivery => delivery.NextAttemptAt, retryAt)
                .SetProperty(delivery => delivery.LeaseToken, (Guid?)null)
                .SetProperty(delivery => delivery.LeaseUntil, (DateTime?)null), cancellationToken) == 1)
        {
            return true;
        }

        await due.Where(delivery => delivery.AttemptCount >= WebhookDeliveryLog.MaxAttempts)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(delivery => delivery.Status, WebhookDeliveryStatus.Failed)
                .SetProperty(delivery => delivery.CompletedAt, now)
                .SetProperty(delivery => delivery.LastErrorCode, "attempts-exhausted")
                .SetProperty(delivery => delivery.LeaseToken, (Guid?)null)
                .SetProperty(delivery => delivery.LeaseUntil, (DateTime?)null), cancellationToken);
        return false;
    }

    public async Task<WebhookDeliveryLog> TryClaimAsync(Guid id, Guid leaseToken, DateTime leaseUntil,
        CancellationToken cancellationToken)
    {
        var deliveries = await GetDbSetAsync();
        var changed = await deliveries.Where(delivery => delivery.Id == id &&
                delivery.Status == WebhookDeliveryStatus.Scheduled && delivery.AttemptCount < WebhookDeliveryLog.MaxAttempts)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(delivery => delivery.Status, WebhookDeliveryStatus.Running)
                .SetProperty(delivery => delivery.AttemptCount, delivery => delivery.AttemptCount + 1)
                .SetProperty(delivery => delivery.NextAttemptAt, leaseUntil)
                .SetProperty(delivery => delivery.LeaseToken, leaseToken)
                .SetProperty(delivery => delivery.LeaseUntil, leaseUntil), cancellationToken);
        return changed == 1
            ? await deliveries.AsNoTracking().SingleAsync(delivery => delivery.Id == id, cancellationToken)
            : null;
    }

    public async Task<bool> FinishAsync(Guid id, Guid leaseToken, WebhookDeliveryStatus result, DateTime now,
        DateTime retryAt, int? httpStatus, string errorCode)
    {
        var deliveries = await GetDbSetAsync();
        var changed = await deliveries.Where(delivery => delivery.Id == id &&
                delivery.Status == WebhookDeliveryStatus.Running && delivery.LeaseToken == leaseToken)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(delivery => delivery.Status, result)
                .SetProperty(delivery => delivery.NextAttemptAt, retryAt)
                .SetProperty(delivery => delivery.LastHttpStatus, httpStatus)
                .SetProperty(delivery => delivery.LastErrorCode, errorCode)
                .SetProperty(delivery => delivery.CompletedAt, result == WebhookDeliveryStatus.Pending ? (DateTime?)null : now)
                .SetProperty(delivery => delivery.LeaseToken, (Guid?)null)
                .SetProperty(delivery => delivery.LeaseUntil, (DateTime?)null));
        return changed == 1;
    }

    private static IQueryable<WebhookDeliveryLog> Due(IQueryable<WebhookDeliveryLog> deliveries, DateTime now) =>
        deliveries.Where(delivery => delivery.NextAttemptAt <= now &&
            (delivery.Status == WebhookDeliveryStatus.Pending ||
             delivery.Status == WebhookDeliveryStatus.Scheduled ||
             delivery.Status == WebhookDeliveryStatus.Running));
}
