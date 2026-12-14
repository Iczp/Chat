using System.Threading;
using System.Threading.Tasks;

namespace IczpNet.Chat.MessageSections.Messages;

public readonly record struct IdWatermarkRange(long StartId, long EndId);

public interface IIdWatermarkRepository
{
    Task<IdWatermarkRange> ReserveRangeAsync(
        string key = IdWatermark.MessageIdKey,
        int? stepSize = null,
        CancellationToken cancellationToken = default);
}
