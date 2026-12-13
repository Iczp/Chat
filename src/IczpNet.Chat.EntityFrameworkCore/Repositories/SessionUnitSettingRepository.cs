using IczpNet.Chat.EntityFrameworkCore;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using System.Collections.Generic;
using System.Threading;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Timing;

namespace IczpNet.Chat.Repositories;

public class SessionUnitSettingRepository(
    IDbContextProvider<ChatDbContext> dbContextProvider,
    IClock clock) : ChatRepositoryBase<SessionUnitSetting>(dbContextProvider), ISessionUnitSettingRepository
{
    protected IClock Clock { get; } = clock;

    public Task<int> UpdateLastSendMessageAsync(Guid senderSessionUnitId, long lastSendMessageId, DateTime lastSendTime)
        => UpdateLastSendMessageAsync(senderSessionUnitId, lastSendMessageId, lastSendTime, GetCancellationToken());

    private async Task<int> UpdateLastSendMessageAsync(Guid senderSessionUnitId, long lastSendMessageId,
        DateTime lastSendTime, CancellationToken cancellationToken)
    {
        var context = await GetDbContextAsync();
        return await context.SessionUnitSetting
            .Where(x => x.SessionUnitId == senderSessionUnitId)
            .Where(x => x.LastSendMessageId == null || x.LastSendMessageId.Value < lastSendMessageId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.LastModificationTime, b => Clock.Now)
                .SetProperty(b => b.LastSendMessageId, b => lastSendMessageId)
                .SetProperty(b => b.LastSendTime, b => lastSendTime), cancellationToken);
    }

    public async Task UpdateLastSendsAsync(IReadOnlyList<(Guid Unit, long Id, DateTime Time)> sends,
        CancellationToken cancellationToken)
    {
        if (sends.Count == 0) return;
        var context = await GetDbContextAsync();
        var latest = sends.GroupBy(x => x.Unit).Select(g => g.MaxBy(x => x.Id)).ToList();
        if (latest.Count == 1 || !context.Database.IsSqlServer())
        {
            foreach (var (unit, id, time) in latest)
                await UpdateLastSendMessageAsync(unit, id, time, cancellationToken);
            return;
        }

        var entity = context.Model.FindEntityType(typeof(SessionUnitSetting))!;
        var table = context.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
        var parameters = new List<object> { Clock.Now };
        var rows = new List<string>();
        foreach (var (unit, id, time) in latest)
        {
            var i = parameters.Count;
            rows.Add($"({{{i}}},{{{i + 1}}},{{{i + 2}}})");
            parameters.AddRange([unit, id, time]);
        }
        var sql = $$"""
            UPDATE t SET LastModificationTime = {0}, LastSendMessageId = v.Id, LastSendTime = v.SentAt
            FROM {{table}} AS t
            JOIN (VALUES {{string.Join(",", rows)}}) AS v(UnitId, Id, SentAt) ON t.SessionUnitId = v.UnitId
            WHERE t.LastSendMessageId IS NULL OR t.LastSendMessageId < v.Id
            """;
        await context.Database.ExecuteSqlRawAsync(sql, parameters, cancellationToken);
    }
}
