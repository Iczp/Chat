using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.Developers;

public interface IWebhookDeliveryLogRepository : IRepository<WebhookDeliveryLog, Guid>
{
    Task<List<Guid>> GetDueIdsAsync(DateTime now, int limit, CancellationToken cancellationToken);

    Task<bool> TryScheduleAsync(Guid id, DateTime now, DateTime retryAt, CancellationToken cancellationToken);

    Task<WebhookDeliveryLog> TryClaimAsync(Guid id, Guid leaseToken, DateTime leaseUntil, CancellationToken cancellationToken);

    Task<bool> FinishAsync(Guid id, Guid leaseToken, WebhookDeliveryStatus result, DateTime now,
        DateTime retryAt, int? httpStatus, string errorCode);
}
