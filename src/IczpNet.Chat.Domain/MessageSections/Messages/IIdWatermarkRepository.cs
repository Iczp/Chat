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

    Task<long?> ReadOffsetAsync(string streamKey, CancellationToken cancellationToken = default);

    Task SaveOffsetAsync(string streamKey, long offset, CancellationToken cancellationToken = default);
}
