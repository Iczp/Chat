using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.AbpCommons;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;

using IczpNet.AbpCommons.RabbitMq;
using IczpNet.RedisDistributedEventBus;

namespace IczpNet.Chat;

public class Program
{
    public async static Task<int> Main(string[] args)
    {
        // Avoid .NET ThreadPool starvation during sudden HTTP/SignalR/Redis concurrency bursts.
        ThreadPool.SetMinThreads(256, 256);
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();
        try
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.AddAppSettingsSecretsJson().UseAutofac();
            Log.Logger = new LoggerConfiguration()
                .WithDailyLogFiles(builder.Configuration)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Authorization", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Mvc.Infrastructure", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Routing", Serilog.Events.LogEventLevel.Warning)
#if DEBUG
                .WriteTo.Async(sinks => sinks.Udp("127.0.0.1", 8899, System.Net.Sockets.AddressFamily.InterNetwork))
#endif
                .CreateLogger();
            builder.Host.UseSerilog();
            Log.Information("Starting IczpNet.Chat.HttpApi.Host. HostName:{HostName}", Dns.GetHostName());
            await builder.AddApplicationAsync<ChatAppDeviceHttpApiHostModule>(options =>
                options.UseConfiguredEventBus(builder.Configuration, "chat-api-v1", typeof(RedisDistributedEventBusModule)));
            var app = builder.Build();
            await app.InitializeApplicationAsync();
            // Bind after ABP initialization. Dependency outages must not trigger restart loops.
            app.MapGet("/health/startup", () => Microsoft.AspNetCore.Http.Results.Ok());
            app.MapGet("/health/live", () => Microsoft.AspNetCore.Http.Results.Ok());
            app.MapGet("/health/ready", (StackExchange.Redis.IConnectionMultiplexer redis) =>
                !app.Lifetime.ApplicationStopping.IsCancellationRequested && redis.IsConnected
                    ? Microsoft.AspNetCore.Http.Results.Ok()
                    : Microsoft.AspNetCore.Http.Results.StatusCode(503));
            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Host terminated unexpectedly!");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
