using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Globalization;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Developers;

public class MessageDeveloperRequestedEventHandler(
    IMessageRepository messages,
    IDeveloperManager developers,
    IWebhookDeliveryLogRepository deliveries,
    IUnitOfWorkManager unitOfWorkManager)
    : DomainService, IDistributedEventHandler<MessageDeveloperRequestedEto>
{
    public virtual async Task HandleEventAsync(MessageDeveloperRequestedEto request)
    {
        if (unitOfWorkManager.Current?.Options.IsTransactional != true)
        {
            throw new InvalidOperationException("Developer delivery requires the transactional Chat Inbox.");
        }

        using var tenant = CurrentTenant.Change(request.TenantId);
        var message = await messages.FindAsync(request.MessageId, includeDetails: false);
        if (message == null || message.IsRollbackMessage())
        {
            return;
        }
        if (message.SessionId != request.SessionId || message.SessionSeq != request.SessionSeq)
        {
            throw new InvalidOperationException("The developer request does not match its stored message.");
        }
        if (message.ReceiverId is not long targetId || message.SenderId is not long senderId ||
            senderId == targetId || !await developers.IsEnabledAsync(targetId))
        {
            return;
        }

        var key = string.Create(CultureInfo.InvariantCulture, $"message.created:{message.Id}:{targetId}");
        if (!await deliveries.AnyAsync(delivery => delivery.DeliveryKey == key))
        {
            await deliveries.InsertAsync(new WebhookDeliveryLog(GuidGenerator.Create(), request.TenantId,
                message.Id, targetId, key, Clock.Now));
        }
    }
}
