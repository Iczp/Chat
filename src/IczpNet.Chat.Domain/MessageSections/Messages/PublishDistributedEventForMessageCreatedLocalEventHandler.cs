using IczpNet.Chat.Hosting;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.AiRuns;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// 发布分布式事件(发送消息)
/// </summary>
public class PublishDistributedEventForMessageCreatedLocalEventHandler(
    ICurrentHosted currentHosted,
    IDistributedEventBus distributedEventBus,
    IOptions<MessageReportOptions> reportOptions,
    IOptions<AiRunDispatcherOptions> aiOptions,
    IOptions<MessageOptions> messageOptions,
    IOptions<AbpDistributedEventBusOptions> eventBusOptions,
    IUnitOfWorkManager unitOfWorkManager)
    :
    DomainService,
    ILocalEventHandler<EntityCreatedEventData<Message>>,
    ITransientDependency
{
    public ICurrentHosted CurrentHosted { get; } = currentHosted;
    public IDistributedEventBus DistributedEventBus { get; } = distributedEventBus;

    public const string DeferOutboxFlushItemKey = "Chat:MessageBatch:DeferOutboxFlush";
    public const string SkipMessageSentPublishItemKey = "Chat:MessageBatch:SkipMessageSentPublish";

    protected string HandlerName => $"[{nameof(PublishDistributedEventForMessageCreatedLocalEventHandler)}]";

    [UnitOfWork]
    public async Task HandleEventAsync(EntityCreatedEventData<Message> eventData)
    {
        var message = eventData.Entity;
        if (Logger.IsEnabled(LogLevel.Debug))
        {
            Logger.LogDebug("Created message {MessageId}", message.Id);
        }
        await PublishDistributedEventAsync(message);
    }

    protected virtual async Task PublishDistributedEventAsync(Message message, bool onUnitOfWorkComplete = true, bool useOutbox = true)
    {
        var deferOutboxFlush = onUnitOfWorkComplete &&
            unitOfWorkManager.Current?.Items.TryGetValue(DeferOutboxFlushItemKey, out var deferFlag) == true &&
            deferFlag is true;
        var stageOnComplete = deferOutboxFlush;

        var reportDispatched = reportOptions.Value.DurableFactsEnabled;
        var aiDispatched = aiOptions.Value.DurableDispatchEnabled;
        var realtimeDispatched = messageOptions.Value.DurableRealtimeDispatchEnabled;
        var callCenterDispatched = messageOptions.Value.DurableCallCenterDispatchEnabled;
        var developerDispatched = messageOptions.Value.DurableDeveloperDispatchEnabled;
        if (reportDispatched)
        {
            var sessionId = RequireTransactionalDispatch<MessageReportRequestedEto>(message, useOutbox);
            await DistributedEventBus.PublishAsync(
                new MessageReportRequestedEto(CurrentTenant.Id, message.Id, sessionId, message.SessionSeq),
                onUnitOfWorkComplete: stageOnComplete, useOutbox: true);
        }
        if (aiDispatched && message.ReceiverId.HasValue &&
            message.ReceiverId != message.SenderId && message.SenderSessionUnitId.HasValue)
        {
            var sessionId = RequireTransactionalDispatch<MessageAiRequestedEto>(message, useOutbox);
            await DistributedEventBus.PublishAsync(
                new MessageAiRequestedEto(CurrentTenant.Id, message.Id, sessionId, message.SessionSeq),
                onUnitOfWorkComplete: stageOnComplete, useOutbox: true);
        }
        if (realtimeDispatched)
        {
            var sessionId = RequireTransactionalDispatch<MessageRealtimeRequestedEto>(message, useOutbox);
            await DistributedEventBus.PublishAsync(
                new MessageRealtimeRequestedEto(CurrentTenant.Id, message.Id, sessionId, message.SessionSeq),
                onUnitOfWorkComplete: stageOnComplete, useOutbox: true);
        }
        if (callCenterDispatched && message.MessageType != MessageTypes.Cmd &&
            (message.SenderType is ChatObjectTypeEnums.ShopKeeper or ChatObjectTypeEnums.ShopWaiter ||
             message.ReceiverType is ChatObjectTypeEnums.ShopKeeper or ChatObjectTypeEnums.ShopWaiter))
        {
            var sessionId = RequireTransactionalDispatch<MessageCallCenterRequestedEto>(message, useOutbox);
            await DistributedEventBus.PublishAsync(
                new MessageCallCenterRequestedEto(CurrentTenant.Id, message.Id, sessionId, message.SessionSeq),
                onUnitOfWorkComplete: stageOnComplete, useOutbox: true);
        }

        var eventData = new MessageSentEto()
        {
            Id = message.Id,
            ReminderIdList = [.. message.MessageReminderList.Select(x => x.SessionUnitId)],
            FollowerIdList = [.. message.MessageFollowerList.Select(x => x.SessionUnitId)],
            HostName = CurrentHosted.Name,
            PublishTime = Clock.Now,
            ReportDispatched = reportDispatched,
            AiDispatched = aiDispatched,
            RealtimeDispatched = realtimeDispatched,
            CallCenterDispatched = callCenterDispatched,
            DeveloperDispatched = developerDispatched,
        };

        if (developerDispatched && message.ReceiverId.HasValue && message.SenderId.HasValue &&
            message.ReceiverId != message.SenderId)
        {
            var sessionId = RequireTransactionalDispatch<MessageDeveloperRequestedEto>(message, useOutbox);
            await DistributedEventBus.PublishAsync(
                new MessageDeveloperRequestedEto(CurrentTenant.Id, message.Id, sessionId, message.SessionSeq),
                onUnitOfWorkComplete: stageOnComplete, useOutbox: true);
        }

        var skipMessageSent = unitOfWorkManager.Current?.Items.TryGetValue(SkipMessageSentPublishItemKey, out var skipFlag) == true &&
            skipFlag is true;
        if (!skipMessageSent)
        {
            await DistributedEventBus.PublishAsync(eventData, onUnitOfWorkComplete, useOutbox);
        }

        if (Logger.IsEnabled(LogLevel.Debug))
        {
            Logger.LogDebug("{HandlerName} {EventData}", HandlerName, eventData);
        }
    }

    private Guid RequireTransactionalDispatch<TEvent>(Message message, bool useOutbox)
    {
        if (!useOutbox || unitOfWorkManager.Current?.Options.IsTransactional != true ||
            eventBusOptions.Value.Outboxes.Count(box => box.Value.Selector?.Invoke(typeof(TEvent)) ?? true) != 1 ||
            message.SessionId is not Guid sessionId || message.SessionSeq <= 0)
        {
            throw new InvalidOperationException($"{typeof(TEvent).Name} requires a session sequence and a single transactional chat outbox.");
        }

        return sessionId;
    }
}
