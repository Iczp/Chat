using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageReports;

public class MessageReportRequestedEventHandler(
    IMessageRepository messageRepository,
    IMessageReportFactRepository factRepository,
    ICurrentTenant currentTenant,
    IUnitOfWorkManager unitOfWorkManager,
    IDateBucket dateBucket,
    IDataFilter<ISoftDelete> softDeleteFilter) : DomainService, IDistributedEventHandler<MessageReportRequestedEto>
{
    private static readonly MessageReportTypes[] ReportTypes =
        [MessageReportTypes.Hour, MessageReportTypes.Day, MessageReportTypes.Month];

    public virtual async Task HandleEventAsync(MessageReportRequestedEto eventData)
    {
        using var tenantScope = currentTenant.Change(eventData.TenantId);
        using var uow = unitOfWorkManager.Begin(isTransactional: true);
        if (unitOfWorkManager.Current?.Options.IsTransactional != true)
        {
            throw new AbpException("Message report facts require a transactional unit of work.");
        }

        Message message;
        using (softDeleteFilter.Disable())
        {
            message = await messageRepository.GetAsync(eventData.MessageId, includeDetails: false);
        }
        if (message.SessionId != eventData.SessionId || message.SessionSeq != eventData.SessionSeq)
        {
            throw new AbpException("Message report event does not match its stored message.");
        }

        var facts = await factRepository.GetListAsync(fact => fact.MessageId == message.Id, includeDetails: false);
        var missingTypes = ReportTypes.Except(facts.Select(fact => fact.ReportType)).ToArray();
        if (missingTypes.Length > 0)
        {
            var businessTime = await dateBucket.GetBusinessTimeAsync(message.CreationTime);
            await factRepository.InsertManyAsync(missingTypes.Select(type => new MessageReportFact(
                message.Id,
                type,
                eventData.SessionId,
                message.MessageType,
                dateBucket.Create(businessTime, type),
                Clock.Now)), autoSave: true);
        }

        await uow.CompleteAsync();
    }
}
