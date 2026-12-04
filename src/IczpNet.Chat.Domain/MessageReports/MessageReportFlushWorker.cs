using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageReports;

public class MessageReportFlushWorker : AsyncPeriodicBackgroundWorkerBase
{
    public MessageReportFlushWorker(
        IMessageReportManager messageReportManager,
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory,
        IOptions<MessageReportOptions> options) : base(timer, serviceScopeFactory)
    {
        Timer.Period = options.Value.DurableFactsEnabled
            ? Math.Clamp(options.Value.DurableFactsFlushPeriodSeconds, 1, 60) * 1000
            : options.Value.FlushToDbTimerPeriodSeconds * 1000;
        DurableFactsEnabled = options.Value.DurableFactsEnabled;
        MessageReportManager = messageReportManager;
    }

    public IMessageReportManager MessageReportManager { get; }
    private bool DurableFactsEnabled { get; }

    [UnitOfWork]
    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var stopwatch = Stopwatch.StartNew();

        await MessageReportManager.CompensateAsync(workerContext.CancellationToken);

        if (!DurableFactsEnabled)
        {
            Logger.LogInformation("{handler} Flush Elapsed:{elapsed}ms", nameof(MessageReportFlushWorker), stopwatch.ElapsedMilliseconds);
        }
    }
}
