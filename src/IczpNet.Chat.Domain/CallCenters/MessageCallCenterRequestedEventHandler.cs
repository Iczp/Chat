using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;

namespace IczpNet.Chat.CallCenters;

public class MessageCallCenterRequestedEventHandler(
    IMessageRepository messages,
    ICallCenterManager callCenter,
    ICurrentTenant currentTenant)
    : IDistributedEventHandler<MessageCallCenterRequestedEto>, ITransientDependency
{
    public virtual async Task HandleEventAsync(MessageCallCenterRequestedEto request)
    {
        using var tenant = currentTenant.Change(request.TenantId);
        var message = await messages.FindAsync(request.MessageId, includeDetails: false);
        if (message == null || message.IsRollbackMessage())
        {
            return;
        }

        if (message.SessionId != request.SessionId || message.SessionSeq != request.SessionSeq)
        {
            throw new InvalidOperationException("The call center request does not match its stored message.");
        }

        await callCenter.ProcessInboxMessageAsync(message);
    }
}
