using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.MessageSections.Messages;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.DistributedEventHandlers;

public class SendMessageToClientDistributedEventHandler(
    IMessageRecipientResolver recipientResolver,
    ICancellationTokenProvider cancellationTokenProvider)
    : SendToClientDistributedEventHandler<SendMessageToClientDistributedEto>, ITransientDependency
{
    private const string DiagnosticsName = "IczpNet.Chat.Realtime";
    private static readonly ActivitySource ActivitySource = new(DiagnosticsName);
    private static readonly Meter Meter = new(DiagnosticsName);
    private static readonly Histogram<double> ResolutionDuration = Meter.CreateHistogram<double>(
        "chat.realtime.recipient_resolution.duration", "ms");
    private static readonly Histogram<int> ConnectionsPerEvent = Meter.CreateHistogram<int>(
        "chat.realtime.target_connections", "{connection}");

    [UnitOfWork(isTransactional: false)]
    public override async Task HandleEventAsync(SendMessageToClientDistributedEto eventData)
    {
        using var activity = ActivitySource.StartActivity("chat.realtime.deliver");
        var started = Stopwatch.GetTimestamp();
        var recipients = await recipientResolver.ResolveOnlineAsync(eventData, cancellationTokenProvider.Token);
        ResolutionDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        ConnectionsPerEvent.Record(recipients.Count);
        foreach (var (connectionId, scopes) in recipients)
        {
            await HubContext.Clients.Client(connectionId).ReceivedMessage(new CommandPayload
            {
                Command = eventData.Command,
                Payload = eventData,
                Scopes = scopes
            });
        }

        Logger.LogDebug("Delivered {Command} for message {MessageId} to {Count} connections",
            eventData.Command, eventData.MessageId, recipients.Count);
    }
}
