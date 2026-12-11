using IczpNet.Chat.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace IczpNet.Chat.SchemaMigrator;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Contains("--provision-group-6019")) return await GroupProvisionCommand.RunAsync(args);
        if (args.Contains("--backfill-message-session-seq")) return await MessageSessionSeqBackfill.RunAsync(args);
        if (args.Contains("--audit-legacy-public-blobs")) return await LegacyPublicBlobAuditCommand.RunAsync(args);
        if(args.Contains("--import-devices") || args.Contains("--import-app-versions"))return await DeviceImportCommand.RunAsync(args);
        var indexOnly = args.Length == 2 && args.Contains("--apply-session-seq-index") && args.Contains("--source-frozen");
        var auditClientIds = args.Length == 1 && args.Contains("--audit-client-message-ids");
        var statusOnly = args.Length == 1 && args.Contains("--status");
        var clientIdIndexOnly = args.Length == 2 && args.Contains("--apply-client-message-id-index") && args.Contains("--source-frozen");
        if (args.Length > 0 && !indexOnly && !auditClientIds && !clientIdIndexOnly && !statusOnly)
        {
            Console.Error.WriteLine("Unknown migration mode. Use --status, --audit-client-message-ids, or --apply-client-message-id-index --source-frozen.");
            return 2;
        }
        if (indexOnly && await MessageSessionSeqBackfill.RunAsync(["--backfill-message-session-seq", "--verify"]) != 0) return 1;
        try
        {
            var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Chat")
                ?? Environment.GetEnvironmentVariable("CHAT_CONNECTION_STRING");
            var expectedDatabase = Environment.GetEnvironmentVariable("ChatMigration__ExpectedDatabase")
                ?? Environment.GetEnvironmentVariable("CHAT_MIGRATION_EXPECTED_DATABASE")
                ?? "Chat_Module_v3";

            if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(expectedDatabase))
            {
                Console.Error.WriteLine("Both ConnectionStrings__Chat and ChatMigration__ExpectedDatabase are required.");
                return 1;
            }

            var target = new SqlConnectionStringBuilder(connectionString);
            if (string.IsNullOrWhiteSpace(target.InitialCatalog)
                || !string.Equals(target.InitialCatalog, expectedDatabase, StringComparison.OrdinalIgnoreCase)
                || IsSystemDatabase(target.InitialCatalog))
            {
                Console.Error.WriteLine($"Chat migration target database '{target.InitialCatalog}' does not match ChatMigration__ExpectedDatabase '{expectedDatabase}', or is a SQL Server system database.");
                return 1;
            }

            var options = new DbContextOptionsBuilder<ChatHttpApiHostMigrationsDbContext>()
                .UseSqlServer(connectionString, sql =>
                    sql.MigrationsAssembly(typeof(ChatHttpApiHostMigrationsDbContext).Assembly.GetName().Name)
                        .CommandTimeout(indexOnly || auditClientIds || clientIdIndexOnly ? 1800 : 30))
                .Options;

            await using var context = new ChatHttpApiHostMigrationsDbContext(options);
            var knownMigrations = context.Database.GetMigrations().ToArray();
            if (knownMigrations.Length == 0)
            {
                Console.Error.WriteLine("No Chat migrations were found in the published image.");
                return 1;
            }

            if (auditClientIds)
            {
                return await AuditClientMessageIdsAsync(context) ? 0 : 1;
            }

            if (statusOnly)
            {
                if (!await context.Database.CanConnectAsync())
                {
                    Console.Error.WriteLine("The configured Chat database does not exist or cannot be reached.");
                    return 1;
                }

                var applied = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
                var statusPending = knownMigrations.Except(applied, StringComparer.Ordinal).ToArray();
                Console.WriteLine($"Chat database '{target.InitialCatalog}': {applied.Length} applied, {statusPending.Length} pending migration(s).");
                Console.WriteLine($"Latest applied: {applied.LastOrDefault() ?? "(none)"}");
                foreach (var migration in statusPending)
                {
                    Console.WriteLine($"  Pending: {migration}");
                }
                var unknown = applied.Except(knownMigrations, StringComparer.Ordinal).ToArray();
                foreach (var migration in unknown)
                {
                    Console.Error.WriteLine($"  Unknown to this build: {migration}");
                }
                return unknown.Length == 0 ? 0 : 1;
            }
            var pending = (await context.Database.GetPendingMigrationsAsync()).ToArray();
            if (indexOnly && (pending.Length != 1 || pending[0] != "20261109112254_AddMessageSessionSeqUniqueIndex"))
                throw new InvalidOperationException("The expected SessionSeq index migration must be the only pending migration.");
            const string clientIdIndexSuffix = "_AddClientMessageIdUniqueIndex";
            var clientIdIndexPosition = Array.FindIndex(pending, migration =>
                migration.EndsWith(clientIdIndexSuffix, StringComparison.Ordinal));
            string? targetMigration = null;
            if (clientIdIndexOnly)
            {
                if (clientIdIndexPosition != 0)
                {
                    throw new InvalidOperationException("The client message ID index must be the next pending migration.");
                }

                if (!await AuditClientMessageIdsAsync(context))
                {
                    return 1;
                }
                targetMigration = pending[0];
                pending = [targetMigration];
            }
            else if (pending.Length < knownMigrations.Length && clientIdIndexPosition >= 0)
            {
                if (clientIdIndexPosition == 0)
                {
                    throw new InvalidOperationException("Apply the client message ID index with --apply-client-message-id-index --source-frozen after auditing duplicates.");
                }

                targetMigration = pending[clientIdIndexPosition - 1];
                pending = pending[..clientIdIndexPosition];
                Console.WriteLine("Database migration stops before the audited client message ID index.");
            }
            Console.WriteLine($"Chat database '{target.InitialCatalog}': {pending.Length} pending migration(s).");

            foreach (var migration in pending)
            {
                Console.WriteLine($"  {migration}");
            }

            if (pending.Length > 0)
            {
                await context.GetService<IMigrator>().MigrateAsync(targetMigration);
            }

            Console.WriteLine("Chat schema migration completed successfully.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Chat schema migration failed: {exception.GetType().Name}: {exception.Message}. Check SQL Server and migration logs.");
            return 1;
        }
    }

    private static async Task<bool> AuditClientMessageIdsAsync(ChatHttpApiHostMigrationsDbContext context)
    {
        const int senderBatchSize = 256;
        var messages = context.Set<IczpNet.Chat.MessageSections.Messages.Message>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(message => message.SenderSessionUnitId != null && message.ClientMessageId != null);
        var senders = messages.Select(message => message.SenderSessionUnitId!.Value).Distinct();
        Guid? lastSender = null;
        long checkedSenders = 0;

        while (true)
        {
            var page = lastSender.HasValue ? senders.Where(sender => sender.CompareTo(lastSender.Value) > 0) : senders;
            var batch = await page.OrderBy(sender => sender).Take(senderBatchSize).ToArrayAsync();
            if (batch.Length == 0)
            {
                Console.WriteLine($"Checked {checkedSenders} sender session units. No duplicate client message IDs detected.");
                return true;
            }

            var conflicts = await messages.Where(message => batch.Contains(message.SenderSessionUnitId!.Value))
                .GroupBy(message => new { message.SenderSessionUnitId, message.ClientMessageId })
                .Where(group => group.LongCount() > 1)
                .Select(group => new
                {
                    Sender = group.Key.SenderSessionUnitId,
                    FirstMessageId = group.Min(message => message.Id),
                    Count = group.LongCount()
                })
                .OrderBy(conflict => conflict.FirstMessageId)
                .Take(20)
                .ToListAsync();
            if (conflicts.Count > 0)
            {
                foreach (var conflict in conflicts)
                {
                    Console.Error.WriteLine($"Duplicate client message ID: sender={conflict.Sender} firstMessage={conflict.FirstMessageId} count={conflict.Count}.");
                }
                return false;
            }

            checkedSenders += batch.Length;
            lastSender = batch[^1];
        }
    }

    private static bool IsSystemDatabase(string database) =>
        database.Equals("master", StringComparison.OrdinalIgnoreCase)
        || database.Equals("model", StringComparison.OrdinalIgnoreCase)
        || database.Equals("msdb", StringComparison.OrdinalIgnoreCase)
        || database.Equals("tempdb", StringComparison.OrdinalIgnoreCase);
}
