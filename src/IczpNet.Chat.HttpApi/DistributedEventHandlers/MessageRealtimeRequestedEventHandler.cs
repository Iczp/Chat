using IczpNet.Chat.Commands;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.DistributedEventHandlers;

public class MessageRealtimeRequestedEventHandler(
    IMessageRepository messages,
    IMessageManager messageManager,
    SendMessageToClientDistributedEventHandler realtime,
    ICurrentHosted currentHosted,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager unitOfWorkManager,
    ICancellationTokenProvider cancellationTokenProvider)
    : IDistributedEventHandler<MessageRealtimeRequestedEto>, ITransientDependency
{
    public virtual async Task HandleEventAsync(MessageRealtimeRequestedEto request)
    {
        var cancellationToken = cancellationTokenProvider.Token;
        using var tenant = currentTenant.Change(request.TenantId);
        using var unitOfWork = unitOfWorkManager.Begin(isTransactional: false);
        var message = await messages.FindAsync(request.MessageId, includeDetails: false, cancellationToken: cancellationToken);
        if (message == null || message.IsRollbackMessage())
        {
            await unitOfWork.CompleteAsync(cancellationToken);
            return;
        }

        if (message.SessionId != request.SessionId || message.SessionSeq != request.SessionSeq)
        {
            throw new InvalidOperationException("The realtime request does not match its stored message.");
        }

        var payload = (await messageManager.GetOrAddManyCacheAsync([request.MessageId], token: cancellationToken))
            .SingleOrDefault().Value;
        if (payload?.SessionId != request.SessionId || payload.Id != request.MessageId ||
            payload.SessionSeq != request.SessionSeq ||
            payload.SenderSessionUnitId != message.SenderSessionUnitId ||
            payload.ReceiverSessionUnitId != message.ReceiverSessionUnitId || payload.IsPrivate != message.IsPrivate)
        {
            throw new InvalidOperationException("The realtime payload does not match its stored message.");
        }

        await realtime.HandleEventAsync(new SendMessageToClientDistributedEto
        {
            Command = (message.ForwardMessageId.HasValue ? CommandConsts.MessageForwarded : CommandConsts.MessageCreated).ToString(),
            MessageId = request.MessageId,
            SessionId = request.SessionId,
            HostName = currentHosted.Name,
            Message = payload,
            ReminderIdList = message.MessageReminderList.Select(reminder => reminder.SessionUnitId).ToList(),
            FollowerIdList = message.MessageFollowerList.Select(follower => follower.SessionUnitId).ToList()
        });
        await unitOfWork.CompleteAsync(cancellationToken);
    }
}
