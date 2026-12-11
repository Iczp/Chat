using System.Text.Json;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Caching;
using Volo.Abp.Caching.StackExchangeRedis;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.SqlServer;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;

namespace IczpNet.Chat.SchemaMigrator;

internal static class GroupProvisionCommand
{
    private sealed record Member(long Identity, string Name, Guid Account, Guid Unit);
    private sealed record Plan(string Server, string Chat, string Identity, Member[] Members);

    internal static async Task<int> RunAsync(string[] args)
    {
        var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        var path = Path.GetFullPath(config["GroupProvision:Manifest"] ?? throw new InvalidOperationException("Manifest required."));
        var chat = new SqlConnectionStringBuilder(config.GetConnectionString("Chat"));
        var identity = new SqlConnectionStringBuilder(config.GetConnectionString("Default"));
        if (chat.InitialCatalog != "Chat_Module_v3" || identity.InitialCatalog != "Rctea_Chat" ||
            !chat.DataSource.Equals(identity.DataSource, StringComparison.OrdinalIgnoreCase) ||
            !chat.DataSource.StartsWith("127.0.0.1", StringComparison.Ordinal))
            throw new InvalidOperationException("Expected the local test databases.");
        if (args.Length != 1 || !int.TryParse(config["GroupProvision:Limit"], out var limit) || limit is < 0 or > 500)
            throw new InvalidOperationException("Set GroupProvision__Limit to 0 for planning or 1–500 for applying.");
        using var manifestLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (!File.Exists(path))
        {
            var members = new List<Member>();
            await using var connection = new SqlConnection(chat.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT TOP (500) c.Id, c.Code, u.Id
                FROM dbo.Chat_ChatObject c
                JOIN dbo.Chat_SessionUnit u ON u.OwnerId=c.Id
                JOIN dbo.Chat_SessionUnitSetting s ON s.SessionUnitId=u.Id
                WHERE u.DestinationId=6019 AND u.IsDeleted=0 AND s.IsEnabled=1
                  AND s.IsKilled=0 AND s.IsInputEnabled=1
                  AND c.ObjectType=1 AND c.IsDeleted=0 AND c.AppUserId IS NULL
                  AND c.TenantId IS NULL AND c.Code IS NOT NULL
                ORDER BY c.Id
                """;
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                members.Add(new(reader.GetInt64(0), reader.GetString(1), Guid.NewGuid(), reader.GetGuid(2)));
            if (members.Count != 500 || members.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 500 ||
                members.Select(x => x.Identity).Distinct().Count() != 500)
                throw new InvalidOperationException("Expected 500 unique eligible identities.");
            await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(new Plan(chat.DataSource, chat.InitialCatalog, identity.InitialCatalog, members.ToArray())));
            File.Move(path + ".tmp", path);
        }

        var plan = JsonSerializer.Deserialize<Plan>(await File.ReadAllTextAsync(path))!;
        if (plan.Server != chat.DataSource || plan.Chat != chat.InitialCatalog || plan.Identity != identity.InitialCatalog || plan.Members.Length != 500)
            throw new InvalidOperationException("Manifest is for a different environment.");
        Console.WriteLine($"Planned: {plan.Members.Length}; requested: {limit}");
        if (limit == 0) return 0;
        var password = config["GroupProvision:Password"] ?? throw new InvalidOperationException("Password required in environment.");
        using var app = await AbpApplicationFactory.CreateAsync<GroupProvisionModule>(options =>
        {
            options.UseAutofac();
            options.Services.ReplaceConfiguration(config);
        });
        await app.InitializeAsync();
        try
        {
            foreach (var row in plan.Members.Take(limit))
            {
                using var scope = app.ServiceProvider.CreateScope();
                var services = scope.ServiceProvider;
                var units = services.GetRequiredService<IUnitOfWorkManager>();
                var accounts = services.GetRequiredService<IdentityUserManager>();
                var identities = services.GetRequiredService<IChatObjectManager>();
                var repository = services.GetRequiredService<IChatObjectRepository>();

                using (var uow = units.Begin(requiresNew: true, isTransactional: true))
                {
                    var existingIdentity = await repository.GetAsync(row.Identity);
                    if (existingIdentity.Code != row.Name || existingIdentity.TenantId != null ||
                        existingIdentity.ObjectType != IczpNet.Chat.Enums.ChatObjectTypeEnums.Personal ||
                        (existingIdentity.AppUserId.HasValue && existingIdentity.AppUserId != row.Account))
                        throw new InvalidOperationException($"Identity {row.Identity} changed.");
                    var account = await accounts.FindByNameAsync(row.Name);
                    if (account == null && !existingIdentity.AppUserId.HasValue)
                    {
                        account = new IdentityUser(row.Account, row.Name, $"load6019-{row.Identity}@example.invalid");
                        var created = await accounts.CreateAsync(account, password);
                        if (!created.Succeeded)
                            throw new InvalidOperationException($"Account {row.Identity}: {string.Join(",", created.Errors.Select(x => x.Code))}");
                        var role = await accounts.AddToRoleAsync(account, "IM用户");
                        if (!role.Succeeded)
                            throw new InvalidOperationException($"Role {row.Identity}: {string.Join(",", role.Errors.Select(x => x.Code))}");
                    }
                    if (account?.Id != row.Account)
                        throw new InvalidOperationException($"Account collision for identity {row.Identity}.");
                    await uow.CompleteAsync();
                }

                using (var uow = units.Begin(requiresNew: true, isTransactional: true))
                {
                    var current = await repository.GetAsync(row.Identity);
                    if (current.AppUserId.HasValue && current.AppUserId != row.Account)
                        throw new InvalidOperationException($"Binding collision for identity {row.Identity}.");
                    if (current.AppUserId != row.Account)
                        await identities.BingAppUserIdAsync(row.Identity, row.Account);
                    await uow.CompleteAsync();
                }
                Console.WriteLine($"Verified binding {row.Identity}");
            }
            return 0;
        }
        finally { await app.ShutdownAsync(); }
    }
}

[DependsOn(typeof(ChatEntityFrameworkCoreModule), typeof(AbpEntityFrameworkCoreSqlServerModule), typeof(AbpAutofacModule), typeof(AbpCachingStackExchangeRedisModule), typeof(Volo.Abp.SettingManagement.EntityFrameworkCore.AbpSettingManagementEntityFrameworkCoreModule), typeof(Volo.Abp.PermissionManagement.EntityFrameworkCore.AbpPermissionManagementEntityFrameworkCoreModule))]
public class GroupProvisionModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        PostConfigure<Volo.Abp.EventBus.Distributed.AbpDistributedEventBusOptions>(o =>
            o.Handlers.Remove(typeof(IczpNet.Chat.IdentityUsers.SeedDataByUserCreatedDistributedEventHandler)));
        Configure<AbpBackgroundWorkerOptions>(o => o.IsEnabled = false);
        Configure<AbpDistributedCacheOptions>(o => o.KeyPrefix = context.Services.GetConfiguration()["Cache:KeyPrefix"] ?? "Chat:");
        Configure<AbpDbContextOptions>(o => o.UseSqlServer());
    }
}
