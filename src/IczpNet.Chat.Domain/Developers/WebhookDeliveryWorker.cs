using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Developers;

public class WebhookDeliveryWorker : AsyncPeriodicBackgroundWorkerBase
{
    public WebhookDeliveryWorker(AbpAsyncTimer timer, IServiceScopeFactory scopeFactory) : base(timer, scopeFactory)
    {
        Timer.Period = 5000;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext context)
    {
        var deliveries = context.ServiceProvider.GetRequiredService<IWebhookDeliveryLogRepository>();
        var unitOfWorkManager = context.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var jobs = context.ServiceProvider.GetRequiredService<IBackgroundJobManager>();
        var clock = context.ServiceProvider.GetRequiredService<IClock>();
        var token = context.CancellationToken;
        List<Guid> ids;
        using (var read = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            ids = await deliveries.GetDueIdsAsync(clock.Now, 50, token);
            await read.CompleteAsync(token);
        }

        foreach (var id in ids)
        {
            token.ThrowIfCancellationRequested();
            bool scheduled;
            using (var reserve = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                var now = clock.Now;
                scheduled = await deliveries.TryScheduleAsync(id, now, now.AddMinutes(1), token);
                await reserve.CompleteAsync(token);
            }
            if (!scheduled)
            {
                continue;
            }

            try
            {
                await jobs.EnqueueAsync(new DeveloperJobArg { DeliveryId = id });
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                // The reservation becomes due again even when Quartz did not accept the job.
                Logger.LogWarning("Quartz enqueue failed for webhook delivery {DeliveryId}", id);
            }
        }
    }
}
