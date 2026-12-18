using IczpNet.Chat.AiRuns;
using IczpNet.Chat.AiProviders;
using IczpNet.Chat.IdentityUsers;
using IczpNet.Chat.Medias;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.Options;
using IczpNet.AbpCommons.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.AspNetCore;
using Volo.Abp.Mapperly;
using Volo.Abp.AspNetCore.Serilog;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.BackgroundWorkers.Quartz;
using Volo.Abp.BlobStoring;
using Volo.Abp.BlobStoring.Minio;
using Volo.Abp.Caching.StackExchangeRedis;
using Volo.Abp.Caching;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.DistributedEvents;
using Volo.Abp.EntityFrameworkCore.SqlServer;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Domain.Entities.Events.Distributed;
using Volo.Abp.Users;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace IczpNet.Chat;

[DependsOn(typeof(ChatApplicationModule), typeof(ChatEntityFrameworkCoreModule), typeof(AbpAutofacModule),
    typeof(AbpBackgroundJobsModule), typeof(AbpCachingStackExchangeRedisModule),
    typeof(ChatBackgroundJobsModule), typeof(ChatAiProvidersModule), typeof(AbpBackgroundWorkersQuartzModule),
    typeof(AbpEntityFrameworkCoreSqlServerModule), typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpBlobStoringMinioModule),
    typeof(AbpAspNetCoreSerilogModule), typeof(Volo.Abp.DistributedLocking.AbpDistributedLockingModule))]
public class ChatBackgroundWorkerModule : AbpModule
{
    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        // The initialization scope is disposed after startup. Entity mapping in
        // Quartz jobs must use the application's root provider instead.
        context.GetApplicationBuilder().ApplicationServices.UseStaticObjectMapper();
    }

    public override async System.Threading.Tasks.Task OnPostApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        await context.ServiceProvider
            .GetRequiredService<IczpNet.Chat.Licenses.ILicenseStateProvider>()
            .RefreshAsync(advanceHighWaterMark: true);
        if (context.ServiceProvider.GetRequiredService<IConfiguration>().GetValue<bool>("Chat:Workers:ConsumerOnly"))
            return;

        await context.AddBackgroundWorkerAsync<IczpNet.Chat.Licenses.LicenseMonitorWorker>();
        await context.AddBackgroundWorkerAsync<IczpNet.Chat.ConnectionPools.OnlineCleanupWorker>();

        if (context.ServiceProvider.GetRequiredService<IConfiguration>()
            .GetValue<bool>("MessageOptions:DurableDeveloperDispatchEnabled"))
        {
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Developers.WebhookDeliveryWorker>();
        }
        if (context.ServiceProvider.GetRequiredService<IConfiguration>().GetValue("Chat:Workers:EnablePeriodic", true))
        {
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.SessionUnits.SessionUnitFlushWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Blobs.TempBlobCleanupWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Blobs.VideoGifPropagationWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.SessionUnits.SessionUnitDisposalCleanupWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.CallCenters.CallCenterQueueWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Calls.CallCompensationWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Calls.CallRecordingWorker>();
        }
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddUnifiedAbpTiming();
        // UrlNormalizer is used by nested ChatObject mappings in this non-HTTP host.
        context.Services.AddHttpContextAccessor();
        context.Services.Replace(ServiceDescriptor.Transient<IMediaResolver, FFMpegCoreMediaResolver>());
        context.Services.AddMapperlyObjectMapper();
        context.Services.AddSingleton<Medallion.Threading.IDistributedLockProvider>(provider =>
            new Medallion.Threading.Redis.RedisDistributedSynchronizationProvider(
                provider.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>().GetDatabase()));
        var configuration = context.Services.GetConfiguration();
        context.Services.AddHttpClient();
        Configure<IczpNet.Chat.Calls.LiveKitOptions>(configuration.GetSection(IczpNet.Chat.Calls.LiveKitOptions.SectionName));
        Configure<MessageOptions>(options =>
        {
            var section = configuration.GetSection("MessageOptions");
            options.OutputTempPath = section["OutputTempPath"] ?? options.OutputTempPath;
            options.ImageSetting.ThumbnailSize = section.GetValue("ImageSetting:ThumbnailSize", options.ImageSetting.ThumbnailSize);
            options.ImageSetting.BigSize = section.GetValue("ImageSetting:BigSize", options.ImageSetting.BigSize);
            options.VideoSetting.IsGenerateSnapshot = section.GetValue("VideoSetting:IsGenerateSnapshot", options.VideoSetting.IsGenerateSnapshot);
            options.VideoSetting.ImgCaptureSeconds = section.GetValue("VideoSetting:ImgCaptureSeconds", options.VideoSetting.ImgCaptureSeconds);
            options.VideoSetting.GifSeconds = section.GetValue("VideoSetting:GifSeconds", options.VideoSetting.GifSeconds);
            options.VideoSetting.SnapshotThumbnailSize = section.GetValue("VideoSetting:SnapshotThumbnailSize", options.VideoSetting.SnapshotThumbnailSize);
            options.VideoSetting.ImgSnapshotSize = ParseSize(section["VideoSetting:ImgSnapshotSize"], options.VideoSetting.ImgSnapshotSize);
            options.VideoSetting.GifSnapshotSize = ParseSize(section["VideoSetting:GifSnapshotSize"], options.VideoSetting.GifSnapshotSize);
        });
        Configure<AttachmentUploadOptions>(options =>
        {
            configuration.GetSection("AttachmentUpload").Bind(options);
        });
        Configure<AbpBackgroundJobWorkerOptions>(options => options.DefaultTimeout = 864000);
        Configure<AbpDistributedCacheOptions>(options => options.KeyPrefix = configuration["Cache:KeyPrefix"] ?? "Chat:");
        // A queue consumer must not acquire jobs already persisted in the shared Quartz store.
        var consumerOnly = configuration.GetValue<bool>("Chat:Workers:ConsumerOnly");
        Serilog.Log.Information("Chat Worker ConsumerOnly={ConsumerOnly} Periodic={Periodic}", consumerOnly,
            configuration.GetValue("Chat:Workers:EnablePeriodic", true));
        if (consumerOnly)
        {
            // AbpQuartzModule starts persisted triggers independently of ABP worker registration.
            PostConfigure<Volo.Abp.Quartz.AbpQuartzOptions>(options =>
                options.StartSchedulerFactory = _ => System.Threading.Tasks.Task.CompletedTask);
        }
        Configure<AbpBackgroundJobOptions>(options => options.IsJobExecutionEnabled = !consumerOnly);
        Configure<AbpBackgroundWorkerOptions>(options => options.IsEnabled = !consumerOnly);
        var durableReports = configuration.GetValue<bool>("MessageReport:DurableFactsEnabled");
        var durableIdentity = configuration.GetValue<bool>("IM:Events:DurableIdentityEnabled");
        var durableAi = configuration.GetValue<bool>("AiRunDispatcher:DurableDispatchEnabled");
        var durableRealtime = configuration.GetValue<bool>("MessageOptions:DurableRealtimeDispatchEnabled");
        var durableCallCenter = configuration.GetValue<bool>("MessageOptions:DurableCallCenterDispatchEnabled");
        var durableDeveloper = configuration.GetValue<bool>("MessageOptions:DurableDeveloperDispatchEnabled");
        if (durableAi && !configuration.GetValue("AiRunDispatcher:Enabled", true))
        {
            throw new InvalidOperationException("Durable AI dispatch requires the AI run dispatcher on the Chat Worker.");
        }
        // Redis Pub/Sub broadcasts to every Host. This worker owns the two durable
        // Chat business handlers; SignalR/connection handlers remain on Chat API.
        PostConfigure<AbpDistributedEventBusOptions>(options =>
        {
            options.Handlers.Clear();
            options.Handlers.Add(typeof(IczpNet.Chat.Licenses.LicenseChangedDistributedEventHandler));
            options.Handlers.Add(typeof(MessageSentDistributedEventHandler));
            options.Handlers.Add(typeof(IczpNet.Chat.CallCenters.CallCenterMessageSentHandler));
            options.Handlers.Add(typeof(SeedDataByUserCreatedDistributedEventHandler));
            if (durableReports)
            {
                options.Handlers.Add(typeof(MessageReportRequestedEventHandler));
            }
            if (durableAi)
            {
                options.Handlers.Add(typeof(MessageAiRequestedEventHandler));
            }
            if (durableCallCenter)
            {
                options.Handlers.Add(typeof(IczpNet.Chat.CallCenters.MessageCallCenterRequestedEventHandler));
            }
            if (durableDeveloper)
            {
                options.Handlers.Add(typeof(IczpNet.Chat.Developers.MessageDeveloperRequestedEventHandler));
            }
            var isRabbitMq = string.Equals(configuration["EventBus:Provider"], "RabbitMQ", System.StringComparison.OrdinalIgnoreCase);
            if (isRabbitMq || durableReports || durableAi || durableRealtime || durableCallCenter || durableDeveloper)
            {
                options.Outboxes.Configure(ChatEntityFrameworkCoreModule.MessageOutboxName, outbox =>
                    outbox.IsSendingEnabled = !consumerOnly);
            }
            if (durableReports || durableIdentity || durableAi || durableCallCenter || durableDeveloper)
            {
                options.Inboxes.Configure(ChatEntityFrameworkCoreModule.MessageOutboxName, inbox =>
                {
                    inbox.UseDbContext<ChatDbContext>();
                    inbox.EventSelector = type => (durableReports && type == typeof(MessageReportRequestedEto)) ||
                        (durableAi && type == typeof(MessageAiRequestedEto)) ||
                        (durableCallCenter && type == typeof(MessageCallCenterRequestedEto)) ||
                        (durableDeveloper && type == typeof(MessageDeveloperRequestedEto)) ||
                        (durableIdentity && type == typeof(EntityCreatedEto<UserEto>));
                });
            }
        });
        if (durableReports || durableIdentity || durableAi || durableCallCenter || durableDeveloper)
        {
            Configure<AbpEventBusBoxesOptions>(options =>
            {
                options.InboxWaitingEventMaxCount = 100;
                options.InboxProcessorFailurePolicy = InboxProcessorFailurePolicy.RetryLater;
                options.InboxProcessorRetryBackoffFactor = 2;
                options.InboxProcessorMaxRetryCount = 8;
            });
        }
        Configure<AbpDbContextOptions>(options => options.UseSqlServer(sql => sql.CommandTimeout(60000)));
        Configure<AbpBlobStoringOptions>(options => options.Containers.ConfigureDefault(container => container.UseMinio(minio =>
        {
            minio.EndPoint = configuration["Blob:Minio:EndPoint"] ?? throw new InvalidOperationException("Blob:Minio:EndPoint is required.");
            minio.AccessKey = configuration["Blob:Minio:AccessKey"] ?? throw new InvalidOperationException("Blob:Minio:AccessKey is required.");
            minio.SecretKey = configuration["Blob:Minio:SecretKey"] ?? throw new InvalidOperationException("Blob:Minio:SecretKey is required.");
            minio.WithSSL = string.Equals(configuration["Blob:Minio:WithSSL"], "true", StringComparison.OrdinalIgnoreCase);
            minio.CreateBucketIfNotExists = true;
        })));
        if (!consumerOnly) context.Services.AddHostedService<AiRunDispatcher>();
        context.Services.AddHostedService<IczpNet.Chat.MessageSections.Messages.HotMessageDbFlusherWorker>();
        context.Services.AddHostedService<IczpNet.Chat.SessionUnits.BadgeIncrementWorker>();
    }

    private static (int Width, int Height) ParseSize(string value, (int Width, int Height) fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var parts = value.Split(',');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var width) || !int.TryParse(parts[1], out var height))
            throw new InvalidOperationException("MessageOptions video size must contain two comma-separated integers.");
        return (width, height);
    }
}
