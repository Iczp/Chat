using IczpNet.AbpCommons;
using IczpNet.AbpTrees;
using IczpNet.Chat.AiRuns;
using IczpNet.Chat.Calls;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.HttpRequests;
using IczpNet.Chat.ListSets;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.Options;
using IczpNet.Chat.QrCodes;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.ShortIds;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;
using System;
using System.Net.Http;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Mapperly;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.BlobStoring;
using IczpNet.Chat.Blobs;
using Volo.Abp.Domain;
using Volo.Abp.Imaging;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.SimpleStateChecking;
using Volo.Abp.SettingManagement;

namespace IczpNet.Chat;

[DependsOn(
    typeof(AbpDddDomainModule),
    typeof(ChatDomainSharedModule),
    typeof(AbpMapperlyModule)
)]

[DependsOn(typeof(AbpCommonsDomainModule))]
[DependsOn(typeof(AbpTreesDomainModule))]
//[DependsOn(typeof(AbpIdentityDomainModule))]
[DependsOn(typeof(AbpPermissionManagementDomainIdentityModule))]
// PusherDomainModule retired: Chat uses SignalR plus Redis distributed events.
[DependsOn(typeof(AbpBackgroundJobsAbstractionsModule))]
[DependsOn(typeof(Volo.Abp.DistributedLocking.AbpDistributedLockingAbstractionsModule))]

[DependsOn(typeof(AbpBlobStoringModule))]
[DependsOn(typeof(AbpSettingManagementDomainModule))]
//[DependsOn(typeof(AbpBlobStoringMinioModule))] //minio
[DependsOn(typeof(AbpImagingAbstractionsModule))]
public class ChatDomainModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();

        Configure<IczpNet.Chat.Options.AttachmentSignatureOptions>(configuration.GetSection("AttachmentSignature"));



        context.Services.AddMapperlyObjectMapper<ChatDomainModule>();
        context.Services.TryAddTransient<IczpNet.Chat.Calls.ILiveKitClient, IczpNet.Chat.Calls.LiveKitHttpClient>();
        Configure<CallRecordingOptions>(configuration.GetSection(CallRecordingOptions.SectionName));
        context.Services.AddHttpClient(EgressHealthProbe.ClientName, client => client.MaxResponseContentBufferSize = 16 * 1024)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        context.Services.AddHealthChecks().AddCheck<CallRecordingHealthCheck>(
            CallRecordingHealthCheck.Name, tags: [CallRecordingHealthCheck.Tag], timeout: TimeSpan.FromSeconds(15));

        context.Services.AddHttpClient(HttpRequest.ClientName);
        context.Services.AddHttpClient(IczpNet.Chat.Developers.DeveloperJob.DurableHttpClientName).RemoveAllLoggers();

        context.Services.AddTransient(typeof(IDistributedCacheListSet<,>), typeof(DistributedCacheListSet<,>));
        context.Services.TryAddSingleton<IBlobDirectUrlProvider, NullBlobDirectUrlProvider>();

        //context.Services.ConfigureConventionModuleOptions<ChatDomainModule>();
        Configure<MessageReportOptions>(configuration.GetSection("MessageReport"));


        Configure<ShortIdOptions>(options =>
        {
            options.Length = 16;
            options.UseNumbers = false;
            options.UseSpecialCharacters = false;
        });

        Configure<AbpSimpleStateCheckerOptions<ChatObject>>(options =>
        {
            options.GlobalStateCheckers.Add<ChatObjectStateChecker>();
        });
        Configure<AbpSimpleStateCheckerOptions<SessionUnit>>(options =>
        {
            options.GlobalStateCheckers.Add<SessionUnitStateChecker>();
        });

        // Redis
        var redisConfig = configuration["Redis:Configuration"];
        if (!string.IsNullOrEmpty(redisConfig))
        {
            var redisOptions = ConfigurationOptions.Parse(redisConfig);
            context.Services.TryAddSingleton<IConnectionMultiplexer>(provider => ConnectionMultiplexer.Connect(redisOptions));
        }

        Configure<AiRunDispatcherOptions>(configuration.GetSection("AiRunDispatcher"));
        Configure<LicenseOptions>(configuration.GetSection(LicenseOptions.SectionName));
        Configure<QrCodeOptions>(configuration.GetSection("Chat:QrCodes"));
        Configure<SessionUnitOptions>(configuration.GetSection("Chat:SessionUnits"));
        Configure<MessageOptions>(options =>
        {
            var messages = configuration.GetSection(nameof(MessageOptions));
            options.ChangeSyncEnabled = messages.GetValue(nameof(MessageOptions.ChangeSyncEnabled), options.ChangeSyncEnabled);
            options.DurableRealtimeDispatchEnabled = messages.GetValue<bool>(nameof(MessageOptions.DurableRealtimeDispatchEnabled));
            options.DurableCallCenterDispatchEnabled = messages.GetValue<bool>(nameof(MessageOptions.DurableCallCenterDispatchEnabled));
            options.DurableDeveloperDispatchEnabled = messages.GetValue<bool>(nameof(MessageOptions.DurableDeveloperDispatchEnabled));
            options.ChangeSyncV2Enabled = messages.GetValue(nameof(MessageOptions.ChangeSyncV2Enabled), options.ChangeSyncV2Enabled);
            options.UseSnowflakeMessageId = messages.GetValue(nameof(MessageOptions.UseSnowflakeMessageId), options.UseSnowflakeMessageId);
            options.MessageIdMode = messages[nameof(MessageOptions.MessageIdMode)] ?? options.MessageIdMode;
            options.EnableAsyncHotWindow = messages.GetValue(nameof(MessageOptions.EnableAsyncHotWindow), options.EnableAsyncHotWindow);
            options.StreamPartitionCount = messages.GetValue(nameof(MessageOptions.StreamPartitionCount), options.StreamPartitionCount);
            options.DisableSendPreLock = messages.GetValue(nameof(MessageOptions.DisableSendPreLock), options.DisableSendPreLock);
            options.ChangeSyncV2Generation = messages[nameof(MessageOptions.ChangeSyncV2Generation)] ?? options.ChangeSyncV2Generation;
            options.ReadCacheBatchSize = messages.GetValue(nameof(MessageOptions.ReadCacheBatchSize), options.ReadCacheBatchSize);
            options.ReadCacheMaxBatches = messages.GetValue(nameof(MessageOptions.ReadCacheMaxBatches), options.ReadCacheMaxBatches);
            options.ReadCacheExpiration = messages.GetValue(nameof(MessageOptions.ReadCacheExpiration), options.ReadCacheExpiration);
        });
        //AiRunDispatcher
        //context.Services.AddHostedService<AiRunDispatcher>();
    }

    public override async Task OnPostApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        //await context.AddBackgroundWorkerAsync<ConnectionWorker>();
        //await context.AddBackgroundWorkerAsync<SendMessageWorker>();


        //await context.AddBackgroundWorkerAsync<SendToRoomUnitTestWorker>();
        //await context.AddBackgroundWorkerAsync<SessionUnitRequestUnitTestWorker>();
        //await context.AddBackgroundWorkerAsync<RecorderUnitTestWorker>();

        if (context.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
            .GetValue("Chat:Workers:EnablePeriodic", true))
        {
            await context.AddBackgroundWorkerAsync<MessageReportFlushWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.Menus.MenuStatFlushWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.MessageSections.Messages.MessageChangeCleanupWorker>();
            await context.AddBackgroundWorkerAsync<IczpNet.Chat.QrCodes.QrCodeCleanupWorker>();
            if (context.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()
                .GetValue("Chat:ArticleSchedules:Enabled", false))
                await context.AddBackgroundWorkerAsync<IczpNet.Chat.MessageSections.ArticleScheduleRecoveryWorker>();
        }

        var signatureOptions = context.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<IczpNet.Chat.Options.AttachmentSignatureOptions>>();
        IczpNet.Chat.Options.AttachmentSignatureOptions.ResolveValidatedSigningKey(signatureOptions.Value);

        await base.OnPostApplicationInitializationAsync(context);
    }
}
