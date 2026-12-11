using IczpNet.Chat.Ai;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Threading.Tasks;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Uow;

namespace IczpNet.Chat.AiRuns;

public class MessageAiRequestedEventHandler(
    IMessageRepository messages,
    IChatObjectManager chatObjects,
    IAiResolver resolver,
    IAiRunManager runs,
    IUnitOfWorkManager unitOfWorkManager) : DomainService, IDistributedEventHandler<MessageAiRequestedEto>
{
    public virtual async Task HandleEventAsync(MessageAiRequestedEto request)
    {
        var licenseQuota = LazyServiceProvider?.LazyGetService<IczpNet.Chat.Licenses.ILicenseQuotaManager>();
        if (licenseQuota != null && !licenseQuota.IsFeatureAllowed(IczpNet.Chat.Licenses.LicenseConsts.Features.Ai))
        {
            return;
        }

        using var tenant = CurrentTenant.Change(request.TenantId);
        using var unitOfWork = unitOfWorkManager.Begin(isTransactional: true);
        if (unitOfWorkManager.Current?.Options.IsTransactional != true)
        {
            throw new InvalidOperationException("AI requests require a transactional unit of work.");
        }

        var message = await messages.FindAsync(request.MessageId, includeDetails: false);
        if (message == null)
        {
            await unitOfWork.CompleteAsync();
            return;
        }

        if (message.SessionId != request.SessionId || message.SessionSeq != request.SessionSeq)
        {
            throw new InvalidOperationException("The AI request does not match its stored message.");
        }

        if (!message.IsRollbackMessage() && message.ReceiverId is long receiverId &&
            message.SenderId != receiverId && message.SenderSessionUnitId is Guid requesterId)
        {
            var receiver = await chatObjects.GetItemByCacheAsync(receiverId);
            if (receiver?.Code is { Length: > 0 } provider && resolver.HasProvider(provider))
            {
                await runs.CreateAsync(message.Id, request.SessionId, requesterId, provider);
            }
        }

        await unitOfWork.CompleteAsync();
    }
}
