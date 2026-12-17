using IczpNet.Chat.Ai;
using IczpNet.Chat.AiRuns;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.Commands;
using IczpNet.Chat.Developers;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Follows;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Json;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

public class MessageSentDistributedEventHandler(
    IAiResolver aiResolver,
    IChatObjectManager chatObjectManager,
    IDistributedEventBus distributedEventBus,
    IObjectMapper objectMapper,
    IDeveloperManager developerManager,
    IUnitOfWorkManager unitOfWorkManager,
    IBackgroundJobManager backgroundJobManager,
    IIncremenetBadge incremenetBadge,
    IJsonSerializer jsonSerializer,
    IFollowManager followManager,
    ISessionUnitManager sessionUnitManager,
    IMessageReportManager messageReportManager,
    IMessageManager messageManager,
    IMessageRepository messageRepository,
    ISessionUnitCacheManager sessionUnitCacheManager,
    ICurrentHosted currentHosted,
    IAbpDistributedLock distributedLock,
    IAiRunManager aiRunManager,
    Microsoft.Extensions.Options.IOptions<AiRunDispatcherOptions> aiRunDispatcherOptions) :
    DomainService,
    IDistributedEventHandler<MessageSentEto>,
    ITransientDependency
{
    protected string HandlerName => $"{nameof(MessageSentDistributedEventHandler)}";

    protected IAbpDistributedLock DistributedLock { get; set; } = distributedLock;
    public IAiResolver AiResolver { get; } = aiResolver;
    public IChatObjectManager ChatObjectManager { get; } = chatObjectManager;
    public IDistributedEventBus DistributedEventBus { get; } = distributedEventBus;
    public IObjectMapper ObjectMapper { get; } = objectMapper;
    public IDeveloperManager DeveloperManager { get; } = developerManager;
    public IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;
    public IBackgroundJobManager BackgroundJobManager { get; } = backgroundJobManager;
    public IIncremenetBadge IncremenetBadge { get; } = incremenetBadge;
    public IJsonSerializer JsonSerializer { get; } = jsonSerializer;
    public IFollowManager FollowManager { get; } = followManager;
    public ISessionUnitManager SessionUnitManager { get; } = sessionUnitManager;
    public IMessageReportManager MessageReportManager { get; } = messageReportManager;
    public IMessageManager MessageManager { get; } = messageManager;
    public IMessageRepository MessageRepository { get; } = messageRepository;
    public ISessionUnitCacheManager SessionUnitCacheManager { get; } = sessionUnitCacheManager;
    protected ICurrentHosted CurrentHosted { get; } = currentHosted;
    public IAiRunManager AiRunManager { get; } = aiRunManager;
    public Microsoft.Extensions.Options.IOptions<AiRunDispatcherOptions> AiRunDispatcherOptions { get; } = aiRunDispatcherOptions;

    private static readonly ConcurrentDictionary<Guid, long> SessionMembersLoadedTicks = new();
    private const long SessionMembersCacheCheckIntervalMs = 30000;

    private readonly ConcurrentDictionary<string, long> ExecutedMilliseconds = [];

    public async Task HandleEventAsync(MessageSentEto eventData)
    {
        try
        {
            Logger.LogInformation($"Handle HostName:{CurrentHosted.Name},eventData:{eventData}");

            var lockerName = $"{HandlerName}-messageId-{eventData.Id}";

            await using var handle = await DistributedLock.TryAcquireAsync(lockerName, TimeSpan.FromSeconds(5));

            Logger.LogInformation("Handle=={handle},LockerName={LockerName}", handle, lockerName);

            if (handle == null)
            {
                Logger.LogWarning("Failed to acquire distributed lock {LockerName} within timeout; throwing for retry.", lockerName);
                throw new InvalidOperationException($"Failed to acquire distributed lock '{lockerName}' for MessageId={eventData.Id}.");
            }

            var s = Clock.Now.Ticks - eventData.PublishTime?.Ticks ?? 0;

            Logger.LogInformation("Handle NetDelay: {ms}ms", s / 10000);

            Logger.LogWarning("HandleEventAsync Start: MessageId={Id}, Thread={Thread}", eventData.Id, Environment.CurrentManagedThreadId);

            // 分布式事件：热路径通常仅做缓存/统计，非事务性 UOW 即可避免长事务占满连接池
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: false);

            Logger.LogWarning("After UOW: MessageId={Id}", eventData.Id);

            // 优先从 Redis MessageCache 命中，避免异步热窗模式下阻塞等待 SQL Server 落库
            var messageCacheItem = await MessageManager.GetCacheAsync(eventData.Id);
            if (messageCacheItem == null)
            {
                var message = await FindWithRetryAsync(eventData.Id);
                if (message == null)
                {
                    Logger.LogError("Message is Null: MessageId={Id}", eventData.Id);
                    return;
                }

                Logger.LogWarning("MessageRepository.GetAsync: MessageId={Id}", message.Id);

                messageCacheItem = await MessageManager.GetCacheAsync(eventData.Id)
                    ?? (await MessageManager.GetOrAddManyCacheAsync([eventData.Id])).FirstOrDefault().Value;
                if (messageCacheItem == null)
                {
                    Logger.LogError("MessageCacheItem is Null after GetOrAddManyCacheAsync: MessageId={Id}", eventData.Id);
                    return;
                }
            }

            // 优先推送消息到客户端分布式事件，避免被后续数百人角标/统计计算阻塞实时到达延时
            if (!eventData.RealtimeDispatched)
            {
                await MeasureAsync($"{nameof(PublishSendToClientDistributedAsync)}", () =>
                    PublishSendToClientDistributedAsync(messageCacheItem, eventData.ReminderIdList, eventData.FollowerIdList));
            }

            //统计消息
            if (!eventData.ReportDispatched)
            {
                await MeasureAsync($"{nameof(StatMessageAsync)}", () => StatMessageAsync(messageCacheItem));
            }

            //缓存会话单元计数增量
            await MeasureAsync($"{nameof(CachingUnitsAsync)}", () => CachingUnitsAsync(messageCacheItem));

            //// 批量更新缓存中的会话单元计数
            await MeasureAsync($"{nameof(BatchIncrementForCacheAsync)}", () => BatchIncrementForCacheAsync(messageCacheItem, eventData.ReminderIdList, eventData.FollowerIdList));

            // 后台任务:数据库会话单元计数增量
            //await MeasureAsync($"{nameof(EnqueueSessionUnitIncrementJobAsync)}", () => EnqueueSessionUnitIncrementJobAsync(messageCacheItem, eventData.ReminderIdList, eventData.FollowerIdList));

            // 后台任务:开发者
            if (!eventData.DeveloperDispatched)
            {
                await MeasureAsync($"{nameof(EnqueueDeveloperJobAsync)}", () => EnqueueDeveloperJobAsync(messageCacheItem));
            }

            // 后台任务:AI
            if (!eventData.AiDispatched)
            {
                await MeasureAsync($"{nameof(EnqueueAiJobAsync)}", () => EnqueueAiJobAsync(messageCacheItem));
            }

            var totalExecutedMilliseconds = ExecutedMilliseconds.Sum(x => x.Value);

            await uow.CompleteAsync();

            Logger.LogWarning("Complete UOW: MessageId={Id}", eventData.Id);

            Logger.LogInformation($"[{HandlerName}] TotalExecutedMilliseconds: {totalExecutedMilliseconds}ms");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "HandleEventAsync Failed for MessageId={Id}: {Error}", eventData.Id, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// 带有重试逻辑的消息查询
    /// </summary>
    private async Task<Message> FindWithRetryAsync(long id, int maxRetries = 10, int delayMs = 500)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            var entity = await MessageRepository.FindAsync(id);
            if (entity != null)
            {
                return entity;
            }
            Logger.LogWarning($"FindWithRetryAsync [Retry {i + 1}] MessageId={id} not found, waiting {delayMs}ms...");
            await Task.Delay(delayMs);
        }
        return null;
    }

    protected virtual async Task<T> MeasureAsync<T>(string name, Func<Task<T>> func)
    {
        try
        {
            var sw = Stopwatch.StartNew();
            var result = await func();
            Logger.LogInformation("[{HandlerName}] [{name}] Elapsed Time: {ms} ms", HandlerName, name, sw.ElapsedMilliseconds);
            ExecutedMilliseconds.TryAdd(name, sw.ElapsedMilliseconds);
            sw.Stop();
            return result;
        }
        catch (Exception ex)
        {
            Logger.LogError("Exe: {name} Error:{ex}", name, ex);
            return default;
        }
    }

    protected virtual async Task<bool> StatMessageAsync(MessageCacheItem message)
    {
        await MessageReportManager.StatAsync(message);

        //using var uow = UnitOfWorkManager.Begin();
        //await MessageReportManager.IncrementAsync(message);
        //await uow.CompleteAsync(); //  提前提交

        return true;
    }


    protected virtual async Task<IEnumerable<SessionUnitCacheItem>> CachingUnitsAsync(MessageCacheItem message)
    {
        var nowTicks = Environment.TickCount64;
        if (SessionMembersLoadedTicks.TryGetValue(message.SessionId, out var lastTicks) &&
            nowTicks - lastTicks < SessionMembersCacheCheckIntervalMs)
        {
            return [];
        }

        var result = await SessionUnitManager.LoadMembersIfNotExistsAsync(message.SessionId);
        SessionMembersLoadedTicks[message.SessionId] = nowTicks;
        return result;
    }

    /// <summary>
    /// 批量更新缓存中的会话单元计数
    /// </summary>
    /// <param name="message"></param>
    /// <param name="reminderIdList"></param>
    /// <param name="followerIdList"></param>
    /// <returns></returns>
    protected async Task<bool> BatchIncrementForCacheAsync(MessageCacheItem message, List<Guid> reminderIdList, List<Guid> followerIdList)
    {
        var badgeQueue = LazyServiceProvider.LazyGetService<IBadgeIncrementQueue>();
        if (badgeQueue != null)
        {
            await badgeQueue.EnqueueAsync(message, reminderIdList, followerIdList);
            return true;
        }
        await SessionUnitCacheManager.BatchIncrementAsync(message, reminderIds: reminderIdList, followerIds: followerIdList);
        return true;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="message"></param>
    /// <param name="remindSessionUnitIdList"></param>
    /// <param name="followingSessionUnitIdList"></param>
    /// <returns></returns>
    protected async Task<bool> EnqueueSessionUnitIncrementJobAsync(MessageCacheItem message, List<Guid> remindSessionUnitIdList, List<Guid> followingSessionUnitIdList)
    {
        var isPrivateMessage = message.IsPrivate;
        //var remindSessionUnitIdList = message.MessageReminderList.Select(x => x.SessionUnitId).ToList();
        //var remindSessionUnitIdList = new List<Guid>();
        //var followingSessionUnitIdList = await FollowManager.GetFollowerIdListAsync(message.SenderSessionUnitId.Value);
        // Args
        var sessionUnitIncrementJobArgs = new SessionUnitIncrementJobArgs()
        {
            SessionId = message.SessionId,
            OwnerId = message.SenderId.Value,
            SenderSessionUnitId = message.SenderSessionUnitId.Value,
            RemindSessionUnitIdList = remindSessionUnitIdList,
            PrivateBadgeSessionUnitIdList = isPrivateMessage ? [message.ReceiverSessionUnitId.Value] : [],
            FollowingSessionUnitIdList = !isPrivateMessage ? followingSessionUnitIdList : [],
            LastMessageId = message.Id,
            IsRemindAll = message.IsRemindAll,
            MessageCreationTime = message.CreationTime
        };

        Logger.LogDebug("Scheduling counter update for {MessageId}", message.Id);

        var jobId = await BackgroundJobManager.EnqueueAsync(sessionUnitIncrementJobArgs);
        Logger.LogInformation($"{nameof(SessionUnitIncrementJobArgs)} backgroupJobId:{jobId},messageId={message.Id}");

        //if (await IncremenetBadge.ShouldbeBackgroundJobAsync(message))
        //{
        //    var jobId = await BackgroundJobManager.EnqueueAsync(sessionUnitIncrementJobArgs);
        //    Logger.LogInformation($"{nameof(SessionUnitIncrementJobArgs)} backgroupJobId:{jobId},messageId={message.Id}");
        //}
        //else
        //{
        //    Logger.LogWarning($"BackgroundJobManager.IsAvailable():False, messageId={message.Id}");
        //    await SessionUnitManager.IncremenetAsync(sessionUnitIncrementJobArgs);
        //}
        return true;
    }

    /// <summary>
    /// 开发者后台任务
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    public async Task<bool> EnqueueDeveloperJobAsync(MessageCacheItem message)
    {
        var senderSessionUnit = await SessionUnitManager.GetCacheAsync(message.SenderSessionUnitId.Value);

        if (message.SenderId == message.ReceiverId)
        {
            Logger.LogInformation($"message.SenderId == message.ReceiverId:{message.ReceiverId}");
            return false;
        }

        if (!await DeveloperManager.IsEnabledAsync(message.ReceiverId))
        {
            Logger.LogInformation($"Message.ReceiverId:{message.ReceiverId},Developer is disabled.");
            return false;
        }

        //var receiver = await ChatObjectManager.GetAsync(message.ReceiverId.Value);
        if (!BackgroundJobManager.IsAvailable())
        {
            Logger.LogWarning($"BackgroundJob IsAvailable: False.");
            return false;
        }

        var developerJobArg = new DeveloperJobArg()
        {
            EventType = EventTypes.Created,
            MessageId = message.Id,
        };
        var jobId = await BackgroundJobManager.EnqueueAsync(developerJobArg);

        Logger.LogInformation($"Message is jobId:{jobId},{nameof(DeveloperJobArg)}:{developerJobArg}");

        return true;
    }

    protected virtual async Task<bool> PublishSendToClientDistributedAsync(MessageCacheItem message, List<Guid> remindSessionUnitIdList, List<Guid> followingSessionUnitIdList)
    {
        var command = message.ForwardMessageId.HasValue ? CommandConsts.MessageForwarded : CommandConsts.MessageCreated;

        var eventData = new SendMessageToClientDistributedEto()
        {
            Command = command.ToString(),
            //CacheKey = cacheKey,
            HostName = CurrentHosted.Name,
            MessageId = message.Id,
            Message = message,
            ReminderIdList = remindSessionUnitIdList,
            FollowerIdList = followingSessionUnitIdList,
        };

        Logger.LogDebug("Publishing {Command} for {MessageId}", eventData.Command, eventData.MessageId);

        await DistributedEventBus.PublishAsync(eventData, onUnitOfWorkComplete: false);

        return true;
    }



    /// <summary>
    /// AI后台任务
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    protected virtual async Task<bool> EnqueueAiJobAsync(MessageCacheItem message)
    {
        if (message.SenderId == message.ReceiverId)
        {
            Logger.LogInformation($"message.SenderId == message.ReceiverId:{message.ReceiverId}");
            return false;
        }

        var receiver = await ChatObjectManager.GetItemByCacheAsync(message.ReceiverId.Value);

        if (!AiResolver.HasProvider(receiver.Code))
        {
            Logger.LogInformation($"Not Ai provider:{receiver.Code}");
            return false;
        }

        if (AiRunDispatcherOptions.Value.Enabled)
        {
            var run = await AiRunManager.CreateAsync(
                sourceMessageId: message.Id,
                sessionId: message.SessionId,
                requesterSessionUnitId: message.SenderSessionUnitId ?? Guid.Empty,
                provider: receiver.Code);

            Logger.LogInformation("AiRun created: RunId={RunId}, Provider={Provider}, MessageId={MessageId}", run.Id, receiver.Code, message.Id);
            return true;
        }

        if (!BackgroundJobManager.IsAvailable())
        {

            Logger.LogWarning($"BackgroundJob IsAvailable: False.");
            return false;
        }
        var aiJobArg = new AiJobArg()
        {
            Provider = receiver.Code,
            EventType = EventTypes.Created,
            MessageId = message.Id,
        };
        var jobId = await BackgroundJobManager.EnqueueAsync(aiJobArg);

        Logger.LogInformation($"Message is jobId:{jobId},{nameof(AiJobArg)}:{aiJobArg}");

        return true;
    }

}
