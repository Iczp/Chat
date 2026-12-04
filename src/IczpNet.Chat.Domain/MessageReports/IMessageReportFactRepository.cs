using IczpNet.Chat.Enums;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.MessageReports;

public interface IMessageReportFactRepository : IRepository<MessageReportFact, long>
{
    Task<int> ApplyPendingAsync(
        int batchSize,
        MessageReportTypes? reportType = null,
        long? dateBucket = null,
        CancellationToken cancellationToken = default);

    Task<IQueryable<MessageReportAdminItemModel>> GetTotalsAsync(
        MessageReportTypes reportType,
        bool includePending);
}
