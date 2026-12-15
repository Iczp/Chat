using Serilog;
using IczpNet.AbpCommons;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.AspNetCore;

using IczpNet.AbpCommons.RabbitMq;
using IczpNet.RedisDistributedEventBus;

namespace IczpNet.Chat;

public class Program
{
    public static async Task Main(string[] args)
    {
        // Avoid .NET ThreadPool starvation during concurrent MessageSentEto bursts.
        ThreadPool.SetMinThreads(256, 256);
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();
        try
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.AddAppSettingsSecretsJson().UseAutofac();
            Log.Logger = new LoggerConfiguration().WithDailyLogFiles(builder.Configuration)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Authorization", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Mvc.Infrastructure", Serilog.Events.LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.AspNetCore.Routing", Serilog.Events.LogEventLevel.Warning).CreateLogger();
            builder.Host.UseSerilog();
            Log.Information("Starting IczpNet.Chat.BackgroundWorker");
            await builder.AddApplicationAsync<ChatAppDeviceBackgroundWorkerModule>(options =>
                options.UseConfiguredEventBus(builder.Configuration, "chat-worker-v1", typeof(RedisDistributedEventBusModule)));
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
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "IczpNet.Chat.BackgroundWorker terminated unexpectedly");
            throw;
        }
        finally { await Log.CloseAndFlushAsync(); }
    }
}
