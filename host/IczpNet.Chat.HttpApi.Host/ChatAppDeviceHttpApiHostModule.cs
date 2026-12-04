using IczpNet.AppDevice;
using IczpNet.AppDevice.EntityFrameworkCore;
using IczpNet.AppDevice.Devices;
using IczpNet.AbpCommons.RabbitMq;
using IczpNet.Chat.AppDevice;
using IczpNet.Chat.ChatHubs;
using IczpNet.Chat.ConnectionPools;
using IczpNet.OpenIddict.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Modularity;

namespace IczpNet.Chat;

[DependsOn(typeof(ChatHttpApiHostModule),typeof(IczpNet.Chat.AppDevice.ChatAppDeviceModule),typeof(AppDeviceEntityFrameworkCoreModule))]
public class ChatAppDeviceHttpApiHostModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        if (context.Services.GetConfiguration().UsesRabbitMq())
        {
            PostConfigure<AbpDistributedEventBusOptions>(options =>
            {
                options.Handlers.Remove(typeof(AbortDistributedEventHandler));
                options.Handlers.Remove(typeof(TokenRevocationEventHandler));
                options.Handlers.Remove(typeof(DeviceLogoutEventHandler));
            });
        }

        Configure<AbpDbContextOptions>(o=>o.Configure<AppDeviceDbContext>(c=>c.DbContextOptions.UseSqlServer(c.ConnectionString)));
        Configure<Volo.Abp.AspNetCore.ExceptionHandling.AbpExceptionHttpStatusCodeOptions>(o=>
        {
            foreach(var code in new[]{"InvalidIdentity","InvalidProfile","BatchLimit","InvalidSorting","UseBatchOperation"})
                o.Map("AppDevice:"+code,System.Net.HttpStatusCode.BadRequest);
            o.Map("AppDevice:ApplicationNotAllowed",System.Net.HttpStatusCode.Forbidden);
            o.Map("AppDevice:Unavailable",System.Net.HttpStatusCode.NotFound);
            o.Map("AppDevice:ConcurrencyConflict",System.Net.HttpStatusCode.Conflict);
            o.Map("AppDevice:GroupNameExists",System.Net.HttpStatusCode.Conflict);
        });
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        if (context.ServiceProvider.GetRequiredService<IConfiguration>().UsesRabbitMq())
        {
            context.ServiceProvider.GetRequiredService<RabbitMqNodeEventConsumer>().Start(
                RabbitMqNodeEventRoute.For<AbortEto, AbortDistributedEventHandler>(),
                RabbitMqNodeEventRoute.For<TokenRevokedEto, TokenRevocationEventHandler>(),
                RabbitMqNodeEventRoute.For<DeviceChangedEto, DeviceLogoutEventHandler>());
        }
    }
}
