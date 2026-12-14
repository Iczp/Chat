using System.Threading.Tasks;
using System;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.SessionUnitSettings;

public interface ISessionUnitSettingRepository : IRepository<SessionUnitSetting>
{
    Task<int> UpdateLastSendMessageAsync(Guid senderSessionUnitId, long lastSendMessageId, DateTime lastSendTime);

    Task UpdateLastSendsAsync(System.Collections.Generic.IReadOnlyList<(Guid Unit, long Id, DateTime Time)> sends,
        System.Threading.CancellationToken cancellationToken);

    Task UpdateLastSendsAsync(
        System.Collections.Generic.IReadOnlyList<(Guid Unit, Guid SessionId, long Id, long SessionSeq, DateTime Time)> sends,
        System.Threading.CancellationToken cancellationToken);
}
