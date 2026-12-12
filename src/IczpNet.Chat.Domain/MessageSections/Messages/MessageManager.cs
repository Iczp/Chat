using IczpNet.AbpCommons;
using IczpNet.AbpCommons.Extensions;
using IczpNet.Chat.ChatObjects;
//using IczpNet.Chat.ChatPushers;
using IczpNet.Chat.DeletedRecorders;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Follows;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.MessageSections.MessageReminders;
using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.Options;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.SessionUnitSettings;
using IczpNet.Chat.Settings;
using IczpNet.Chat.Ulids;
using IczpNet.Chat.ShortIds;
using IczpNet.Chat.Specifications;
using StackExchange.Redis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Json;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Settings;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageSections.Messages;

public partial class MessageManager(
    IDeletedRecorderManager deletedRecorderManager,
    IMessageRepository repository,
    IShortIdGenerator shortIdGenerator,
    IObjectMapper objectMapper,
    IMessageValidator messageValidator,
    //IChatPusher chatPusher,
    IDistributedEventBus distributedEventBus,
    ICurrentHosted currentHosted,
    ISessionUnitManager sessionUnitManager,
    ISessionUnitCacheManager sessionUnitCacheManager,
    IUnitOfWorkManager unitOfWorkManager,
    ISessionRepository sessionRepository,
    IChatObjectRepository chatObjectRepository,
    ISettingProvider settingProvider,
    IJsonSerializer jsonSerializer,
    IRepository<MessageReminder> messageReminderRepository,
    ISessionUnitSettingRepository sessionUnitSettingRepository,
    IFollowManager followManager,
    IDistributedCache<SessionMaxMessageIdCacheItem, SessionMaxMessageIdCacheKey> sessionMaxMessageIdCache,
    IDistributedCache<MessageCacheItem, MessageCacheKey> messageCache,
    IMessageCacheManager messageCacheManager,
    ICancellationTokenProvider cancellationTokenProvider,
    IOptions<MessageOptions> options,
    IUlidGenerator ulidGenerator,
    ISessionGenerator sessionGenerator) : DomainService, IMessageManager
{
    protected IObjectMapper ObjectMapper { get; } = objectMapper;
    public IDeletedRecorderManager DeletedRecorderManager { get; } = deletedRecorderManager;
    protected IMessageRepository Repository { get; } = repository;
    public IShortIdGenerator ShortIdGenerator { get; } = shortIdGenerator;
    protected IMessageValidator MessageValidator { get; } = messageValidator;
    protected ISessionUnitManager SessionUnitManager { get; } = sessionUnitManager;
    public ISessionUnitCacheManager SessionUnitCacheManager { get; } = sessionUnitCacheManager;
    protected IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;
    //protected IChatPusher ChatPusher { get; } = chatPusher;
    public IDistributedEventBus DistributedEventBus { get; } = distributedEventBus;
    public ICurrentHosted CurrentHosted { get; } = currentHosted;
    protected ISessionRepository SessionRepository { get; } = sessionRepository;
    public IChatObjectRepository ChatObjectRepository { get; } = chatObjectRepository;
    protected ISessionUnitSettingRepository SessionUnitSettingRepository { get; } = sessionUnitSettingRepository;
    public IFollowManager FollowManager { get; } = followManager;
    public IDistributedCache<SessionMaxMessageIdCacheItem, SessionMaxMessageIdCacheKey> SessionMaxMessageIdCache { get; } = sessionMaxMessageIdCache;
    public IDistributedCache<MessageCacheItem, MessageCacheKey> MessageCache { get; } = messageCache;
    protected IMessageCacheManager MessageCacheManager { get; } = messageCacheManager;
    public IOptions<MessageOptions> Options { get; } = options;
    public IUlidGenerator UlidGenerator { get; } = ulidGenerator;

    public MessageOptions Config => Options.Value;
    protected ISettingProvider SettingProvider { get; } = settingProvider;
    protected IJsonSerializer JsonSerializer { get; } = jsonSerializer;
    protected IRepository<MessageReminder> MessageReminderRepository { get; } = messageReminderRepository;
    protected ISessionGenerator SessionGenerator { get; } = sessionGenerator;
    protected virtual DistributedCacheEntryOptions CacheOptions => Config.CacheOptions;

    /// <summary>
    /// 通用游标分片器
    /// </summary>
    /// <param name="baseQuery"></param>
    /// <param name="minMessageId"></param>
    /// <param name="maxMessageId"></param>
    /// <param name="batchSize"></param>
    /// <param name="max"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async IAsyncEnumerable<List<long>> LoadMessageIdsAsync(IQueryable<Message> baseQuery, long? minMessageId = null, long? maxMessageId = null, int batchSize = 1000, int max = int.MaxValue, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        long? cursor = maxMessageId;
        var total = 0;
        var batchIndex = 0;
        var totalSw = Stopwatch.StartNew();
        var method = nameof(LoadMessageIdsAsync);
        while (total < max)
        {
            batchIndex++;

            var swQuery = Stopwatch.StartNew();

            var takeSize = Math.Min(batchSize, max - total);

            var batch = await baseQuery
                .AsNoTracking()
                .WhereIf(cursor.HasValue, x => x.Id < cursor.Value)
                //  不包含 minMessageId
                .WhereIf(minMessageId.HasValue, x => x.Id > minMessageId.Value)
                //倒序
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .Take(takeSize)
                .ToListAsync(cancellationToken);
            swQuery.Stop();

            if (batch.Count == 0)
            {
                Logger.LogInformation(
                       "{Method} finished. batches={BatchIndex}, total={TotalCount}, elapsed={Elapsed}ms",
                       method,
                       batchIndex - 1,
                       total,
                       totalSw.ElapsedMilliseconds);
                yield break;
            }

            Logger.LogInformation(
                    "{Method} batchSize={batchSize}, batch#{BatchIndex} batch count={Count} rows in Elapsed={Elapsed}ms",
                    method,
                    batchSize,
                    batchIndex,
                    batch.Count,
                    swQuery.ElapsedMilliseconds);

            cursor = batch[^1];

            total += batch.Count;

            yield return batch;

            // 已经达到最大数量
            if (total >= max)
            {
                yield break;
            }
        }
    }

    public async Task<List<long>> BuildCacheAsync(Guid sessionId, long? minMessageId, long? maxMessageId, int max = 5000, int batchSize = 1000)
    {
        var method = nameof(BuildCacheAsync);

        Logger.LogInformation("[{method}] minMessageId:{maxMeminMessageIdssageId}, maxMessageId:{maxMessageId}", method, minMessageId, maxMessageId);

        var queryable = (await Repository.GetQueryableAsync())
            .Where(x => x.SessionId == sessionId);

        var result = new List<long>();

        var batchIndex = 0;

        await foreach (var batch in LoadMessageIdsAsync(
            queryable,
            minMessageId: minMessageId,
            maxMessageId: maxMessageId,
            max: max,
            batchSize: batchSize))
        {
            // 处理
            var ids = batch;
            Logger.LogInformation("[{method}] batchIndex:{batchIndex},count:{count},ids: [{start},...,{end}]", method, batchIndex, ids.Count, ids.FirstOrDefault(), ids.LastOrDefault());
            // 写入redis 倒序 保证会话消息连续性
            await SessionUnitCacheManager.AppendSessionMessagesAsync(sessionId, ids);
            batchIndex++;
            result.AddRange(ids);
        }

        return result;
    }

    public async Task<List<long>> BuildAllCacheAsync(Guid sessionId, long? minMessageId, int max = 5000, int batchSize = 1000)
    {
        var loopIndex = 0;
        var result = new List<long>();
        while (loopIndex < 1e4)
        {
            var buildMaxId = await SessionUnitCacheManager.GetMinMessageIdAsync(sessionId);
            var buildResult = await BuildCacheAsync(sessionId, minMessageId, maxMessageId: buildMaxId, max, batchSize);
            if ((buildResult.Count == 0))
            {
                break;
            }
            result.AddRange(buildResult);
            loopIndex++;
        }
        return result;
    }

    public async Task<bool> RemoveCacheAsync(Guid sessionId)
    {
        return await SessionUnitCacheManager.RemoveSessionMessagesAsync(sessionId);
    }


    public Task<List<long>> GetHistoryAsync(SessionUnitCacheItem unit, long? maxMessageId, int maxResultCount = 20)
    {
        return GetReadIdsAsync(unit, null, maxMessageId, maxResultCount, true);
    }

    public Task<List<long>> GetLatestAsync(SessionUnitCacheItem unit, long minMessageId, int maxResultCount = 20)
    {
        return GetReadIdsAsync(unit, minMessageId, null, maxResultCount, false);
    }

    private async Task<List<long>> GetReadIdsAsync(SessionUnitCacheItem unit, long? minMessageId,
        long? maxMessageId, int maxResultCount, bool isDescending)
    {
        if (maxResultCount <= 0) return [];
        var token = cancellationTokenProvider.Token;
        var cache = MessageCacheManager;
        SessionUnitSettingCacheItem settings;
        (SessionMessageWindowCacheItem Recent, SessionMessageWindowCacheItem History, string Version) snapshot;
        try
        {
            var settingsTask = cache.GetReadSettingsAsync(unit.Id, async () => ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingCacheItem>(
                await SessionUnitSettingRepository.GetAsync(x => x.SessionUnitId == unit.Id, cancellationToken: token)), token);
            var windowsTask = cache.GetReadWindowsAsync(unit.SessionId.Value, token);
            await Task.WhenAll(settingsTask, windowsTask);
            settings = await settingsTask;
            snapshot = await windowsTask;
        }
        catch (RedisException)
        {
            return await Repository.GetVisibleIdsAsync(unit.Id, minMessageId, maxMessageId, maxResultCount, isDescending, token);
        }
        Assert.If(settings.IsKilled == true, "已经删除的会话单元!");
        var lower = Math.Max(minMessageId ?? 0, settings.StartMessageId ?? 0);
        var upper = maxMessageId ?? long.MaxValue;
        if (settings.EndMessageId.HasValue && settings.EndMessageId.Value < long.MaxValue)
            upper = Math.Min(upper, settings.EndMessageId.Value + 1);
        var result = new List<long>(maxResultCount);
        var batchSize = Math.Clamp(Config.ReadCacheBatchSize, 16, 512);
        var batches = Math.Clamp(Config.ReadCacheMaxBatches, 1, 16);
        try
        {
            for (var batch = 0; batch < batches && lower < upper; batch++)
            {
                token.ThrowIfCancellationRequested();
                if (batch > 0) snapshot = await cache.GetReadWindowsAsync(unit.SessionId.Value, token);
                var window = SelectReadWindow(snapshot.Recent, snapshot.History, lower, upper, isDescending);
                var candidates = GetReadCandidates(window, lower, upper, isDescending);
                if (window == null || (candidates.Count == 0 &&
                    (isDescending ? window.MinMessageId > lower : window.MaxMessageId < upper)))
                {
                    // Only cold windows are locked; warm reads never acquire a lock or query Message SQL.
                    var distributedLock = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.DistributedLocking.IAbpDistributedLock>();
                    await using var handle = await distributedLock.TryAcquireAsync(
                        $"Chat:ReadWindow:{unit.SessionId}:{isDescending}:{lower}:{upper}", TimeSpan.FromSeconds(2), token);
                    if (handle == null) break;
                    snapshot = await cache.GetReadWindowsAsync(unit.SessionId.Value, token);
                    window = SelectReadWindow(snapshot.Recent, snapshot.History, lower, upper, isDescending);
                    candidates = GetReadCandidates(window, lower, upper, isDescending);
                    if (window == null || (candidates.Count == 0 &&
                        (isDescending ? window.MinMessageId > lower : window.MaxMessageId < upper)))
                    {
                        window = await Repository.GetReadWindowAsync(unit.SessionId.Value, lower, upper, batchSize, isDescending, token);
                        await cache.StoreReadWindowAsync(unit.SessionId.Value, window, snapshot.Version, token);
                        candidates = GetReadCandidates(window, lower, upper, isDescending);
                    }
                }
                var eligible = candidates.Where(x => OwnerMessageSpecification.IsVisible(x, unit.Id, settings)).ToList();
                var deleted = await cache.GetDeletedIdsAsync(unit.Id, eligible.Select(x => x.Id).ToList(),
                    ids => DeletedRecorderManager.GetRecorderMessageIdListAsync(unit.Id, ids), token);
                foreach (var candidate in eligible)
                {
                    if (!deleted.Contains(candidate.Id))
                    {
                        result.Add(candidate.Id);
                        if (result.Count == maxResultCount) return result;
                    }
                }
                // Continue from the last scanned candidate, never subtract/add one and never skip the extra boundary Id.
                if (isDescending ? window.MinMessageId <= lower : window.MaxMessageId >= upper) return result;
                if (candidates.Count == 0) break;
                if (isDescending) upper = candidates[^1].Id;
                else lower = candidates[^1].Id;
            }
        }
        catch (RedisException)
        {
            // Preserve visibility and bounded work if Redis is unavailable.
        }
        if (lower < upper && result.Count < maxResultCount)
            result.AddRange(await Repository.GetVisibleIdsAsync(unit.Id, lower, upper,
                maxResultCount - result.Count, isDescending, token));
        return result;
    }

    private static SessionMessageWindowCacheItem SelectReadWindow(SessionMessageWindowCacheItem recent,
        SessionMessageWindowCacheItem history, long lower, long upper, bool descending)
    {
        bool Covers(SessionMessageWindowCacheItem window) => window != null &&
            (descending ? upper <= window.MaxMessageId && upper > window.MinMessageId
                        : lower >= window.MinMessageId && lower < window.MaxMessageId);
        return Covers(recent) ? recent : Covers(history) ? history : null;
    }

    private static List<SessionMessageWindowCacheItem.Entry> GetReadCandidates(SessionMessageWindowCacheItem window,
        long lower, long upper, bool descending)
    {
        if (window == null) return [];
        var query = window.Items.Where(x => x.Id > lower && x.Id < upper);
        // Certified windows are already ascending; avoid sorting each high-frequency request.
        return (descending ? query.Reverse() : query).ToList();
    }

    public Task<long> GetSessionMessageTotalCountAsync(SessionUnitCacheItem unit, long minMessageId = 0, long maxMessageId = long.MaxValue)
    {
        return Repository.CountVisibleAsync(unit.Id, minMessageId, maxMessageId,
            cancellationTokenProvider.Token);
    }

    /// <inheritdoc />
    public virtual async Task CreateSessionUnitByMessageAsync(SessionUnitCacheItem senderSessionUnit)
    {
        //ShopKeeper
        if (senderSessionUnit.DestinationObjectType == ChatObjectTypeEnums.ShopKeeper)
        {
            //await SessionGenerator.AddShopWaitersIfNotContains(senderSessionUnit.Session, senderSessionUnit.Owner, senderSessionUnit.DestinationId.Value);
            var session = await SessionRepository.GetAsync(senderSessionUnit.SessionId.Value);
            var owner = await ChatObjectRepository.GetAsync(senderSessionUnit.OwnerId);
            await SessionGenerator.AddShopWaitersIfNotContains(session, owner, senderSessionUnit.DestinationId.Value);
        }
        await Task.Yield();
    }

    /// <inheritdoc />
    public virtual Task<Message> CreateCallSummaryAsync(SessionUnitCacheItem senderSessionUnit,
        IczpNet.Chat.Calls.CallContentInfo content, string clientMessageId)
    {
        ArgumentNullException.ThrowIfNull(content);
        return CreateIdempotentMessageAsync(senderSessionUnit, null, clientMessageId, null, null, null, content);
    }

    public virtual Task<Message> CreateMessageAsync(
        SessionUnitCacheItem senderSessionUnit,
        Func<Message, Task<IContentEntity>> action,
        string clientMessageId = null,
        Guid? receiverSessionUnitId = null,
        long? quoteMessageId = null,
        List<Guid> remindList = null) => CreateIdempotentMessageAsync(senderSessionUnit, action,
            clientMessageId, receiverSessionUnitId, quoteMessageId, remindList);

    private async Task<Message> CreateIdempotentMessageAsync(SessionUnitCacheItem senderSessionUnit,
        Func<Message, Task<IContentEntity>> action, string clientMessageId, Guid? receiverSessionUnitId,
        long? quoteMessageId, List<Guid> remindList, IczpNet.Chat.Calls.CallContentInfo callSummary = null)
    {
        // Hold the existing distributed lock through the independent transaction commit.
        Assert.NotNull(senderSessionUnit, "Sender session unit required.");
        clientMessageId = string.IsNullOrWhiteSpace(clientMessageId) ? UlidGenerator.Generate() : clientMessageId;
        if (clientMessageId.Length > 26)
            throw new Volo.Abp.UserFriendlyException("客户端消息Id最多26个字符。");
        var licenseQuota = LazyServiceProvider?.LazyGetService<IczpNet.Chat.Licenses.ILicenseQuotaManager>();
        if (licenseQuota != null)
        {
            var requiredFeature = callSummary != null ? IczpNet.Chat.Licenses.LicenseConsts.Features.Call : null;
            await licenseQuota.EnsureMessageSendAllowedAsync(senderSessionUnit, requiredFeature);
        }
        var digest = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(clientMessageId)));
        var lockName = $"Chat:Send:{senderSessionUnit.Id}:{digest}";
        var cancellationToken = cancellationTokenProvider.Token;
        var distributedLock = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.DistributedLocking.IAbpDistributedLock>();
        if (distributedLock is Volo.Abp.DistributedLocking.NullAbpDistributedLock)
            throw new InvalidOperationException("Chat message sending requires a distributed lock provider.");
        await using var handle = await distributedLock.TryAcquireAsync(lockName, TimeSpan.FromSeconds(10), cancellationToken);
        if (handle == null) throw new Volo.Abp.UserFriendlyException("Message is being processed. Retry with the same ClientMessageId.");

        try
        {
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            var existing = await Repository.FindAsync(x => x.SenderSessionUnitId == senderSessionUnit.Id &&
                x.ClientMessageId == clientMessageId, cancellationToken: cancellationToken);
            var sendClock = System.Diagnostics.Stopwatch.StartNew();
            long? sequenceReturnedMs = null;
            long? committedMs = null;
            if (existing == null)
            {
                // Register before the core adds its own completion callbacks.
                uow.OnCompleted(() =>
                {
                    committedMs = sendClock.ElapsedMilliseconds;
                    return Task.CompletedTask;
                });
            }

            var message = existing ?? await CreateMessageCoreAsync(senderSessionUnit, action, clientMessageId,
                receiverSessionUnitId, quoteMessageId, remindList, callSummary: callSummary,
                onSequenceAllocated: () => sequenceReturnedMs = sendClock.ElapsedMilliseconds);
            var completeStartedMs = sendClock.ElapsedMilliseconds;
            cancellationToken.ThrowIfCancellationRequested();
            await uow.CompleteAsync(cancellationToken);
            if (sequenceReturnedMs is long allocated && committedMs is long committed)
            {
                Logger.LogInformation(
                    "Send transaction MessageId={MessageId} SequenceToCompleteMs={SequenceToCompleteMs} CompleteToCommittedCallbackMs={CompleteToCommittedCallbackMs} SequenceToCommittedCallbackMs={SequenceToCommittedCallbackMs} AfterCommittedCallbackMs={AfterCommittedCallbackMs}",
                    message.Id, completeStartedMs - allocated, committed - completeStartedMs,
                    committed - allocated, sendClock.ElapsedMilliseconds - committed);
            }
            return message;
        }
        catch (Exception exception) when (Repository.IsClientMessageIdConflict(exception))
        {
            using var read = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
            var committed = await Repository.FindAsync(x => x.SenderSessionUnitId == senderSessionUnit.Id &&
                x.ClientMessageId == clientMessageId, cancellationToken: cancellationToken);
            if (committed == null)
            {
                throw new Volo.Abp.UserFriendlyException("该客户端消息 ID 已使用，请使用新的 ID。");
            }

            await read.CompleteAsync(cancellationToken);
            return committed;
        }
    }

    public async Task<Message> CreateRoomCommandInCurrentTransactionAsync(
        SessionUnitCacheItem senderSessionUnit, CmdContentInfo content, string clientMessageId)
    {
        var uow = UnitOfWorkManager.Current;
        if (uow?.Options.IsTransactional != true)
            throw new InvalidOperationException("Room commands require the current transactional unit of work.");
        if (string.IsNullOrWhiteSpace(clientMessageId) || clientMessageId.Length > 26)
            throw new ArgumentException("A stable client message ID of at most 26 characters is required.", nameof(clientMessageId));
        var entity = ObjectMapper.Map<CmdContentInfo, CmdContent>(content);
        return await CreateMessageCoreAsync(senderSessionUnit, _ => Task.FromResult<IContentEntity>(entity),
            clientMessageId, cleanupOnRollback: true);
    }

    public async Task<Message> CreateAnnouncementCommandInCurrentTransactionAsync(
        SessionUnitCacheItem senderSessionUnit, CmdContentInfo content, string clientMessageId)
    {
        var uow = UnitOfWorkManager.Current;
        if (uow?.Options.IsTransactional != true)
            throw new InvalidOperationException("Announcement commands require the current transactional unit of work.");
        if (string.IsNullOrWhiteSpace(clientMessageId) || clientMessageId.Length > 26)
            throw new ArgumentException("A stable client message ID of at most 26 characters is required.", nameof(clientMessageId));
        var entity = ObjectMapper.Map<CmdContentInfo, CmdContent>(content);
        return await CreateMessageCoreAsync(senderSessionUnit, _ => Task.FromResult<IContentEntity>(entity),
            clientMessageId, cleanupOnRollback: true);
    }

    private async Task<Message> CreateMessageCoreAsync(
        SessionUnitCacheItem senderSessionUnit,
        Func<Message, Task<IContentEntity>> action,
        string clientMessageId = null,
        Guid? receiverSessionUnitId = null,
        long? quoteMessageId = null,
        List<Guid> remindList = null,
        bool cleanupOnRollback = false,
        IczpNet.Chat.Calls.CallContentInfo callSummary = null,
        Action onSequenceAllocated = null)
    {

        Assert.If(!await SettingProvider.IsTrueAsync(ChatSettings.IsMessageSenderEnabled), $"MessageSender main switch is off.");

        Assert.NotNull(senderSessionUnit, $"Unable to send message, senderSessionUnit is null");

        Assert.If(!senderSessionUnit.IsInputEnabled, $"Unable to send message, input status is disabled,senderSessionUnitId:{senderSessionUnit.Id}");

        Assert.If(senderSessionUnit.MuteExpireTime > Clock.Now, $"Unable to send message,sessionUnit has been muted.senderSessionUnitId:{senderSessionUnit.Id}");

        if (senderSessionUnit.DestinationObjectType == ChatObjectTypeEnums.Room
            && senderSessionUnit.SessionId.HasValue
            && !senderSessionUnit.IsStatic
            && !senderSessionUnit.IsCreator
            && !senderSessionUnit.IsAdmin)
        {
            var sessionIdToCheck = senderSessionUnit.SessionId.Value;
            if (await SessionRepository.AnyAsync(session => session.Id == sessionIdToCheck && session.IsAllMuted,
                cancellationToken: cancellationTokenProvider.Token))
            {
                throw new Volo.Abp.UserFriendlyException("当前群已开启全员禁言");
            }
        }

        var sw = Stopwatch.StartNew();

        // Create SessionUnit By Message
        await CreateSessionUnitByMessageAsync(senderSessionUnit);

        var sessionId = senderSessionUnit.SessionId.Value;

        //cache
        //await SessionUnitManager.GetOrAddCacheListAsync(sessionId);
        //var unitCacheList = await SessionUnitCacheManager.GetOrSetListBySessionAsync(
        //    sessionId,
        //    async (sessionId) =>
        //    {
        //        return await SessionUnitManager.GetCacheListBySessionIdAsync(sessionId);
        //    });

        if (string.IsNullOrWhiteSpace(clientMessageId))
        {
            clientMessageId = UlidGenerator.Generate();
        }


        var message = new Message(senderSessionUnit)
        {
            CreationTime = Clock.Now,
            ClientMessageId = clientMessageId,
            //SessionKey = "",

        };

        message.SetShortId(shortId: ShortIdGenerator.Create());

        //senderSessionUnit.Setting.SetLastSendMessage(message);//并发时可能导致锁表

        // 私有消息
        if (receiverSessionUnitId.HasValue)
        {
            var receiver = await SessionUnitManager.GetCacheAsync(receiverSessionUnitId.Value);
            Assert.If(receiver.SessionId != senderSessionUnit.SessionId || !receiver.IsEnabled, "Invalid private message receiver.");
            message.SetPrivateMessage(receiverSessionUnitId.Value);
        }

        //quote message
        if (quoteMessageId.HasValue && quoteMessageId.Value > 0)
        {
            Assert.If(!await Repository.CanReadAsync(senderSessionUnit.Id, quoteMessageId.Value), "Quoted message is not visible.");
            var quoteMessage = await Repository.GetAsync(quoteMessageId.Value);

            Assert.If(quoteMessage.IsRollbacked, "Cannot quote a rollbacked message.");

            Assert.If(quoteMessage.IsPrivate && (!receiverSessionUnitId.HasValue ||
                !((quoteMessage.SenderSessionUnitId == senderSessionUnit.Id && quoteMessage.ReceiverSessionUnitId == receiverSessionUnitId) ||
                  (quoteMessage.ReceiverSessionUnitId == senderSessionUnit.Id && quoteMessage.SenderSessionUnitId == receiverSessionUnitId))),
                "Private message quotes must stay between the original participants.");

            Assert.If(quoteMessage.SessionId != senderSessionUnit.SessionId, $"QuoteMessageId:{quoteMessageId.Value} not in same session");

            message.SetQuoteMessage(quoteMessage);
        }

        // message content
        IContentEntity messageContent = null;
        if (callSummary != null)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(callSummary);
            message.SetMessageType(MessageTypes.Call);
            message.SetSize(System.Text.Encoding.UTF8.GetByteCount(json));
            message.SetContentJson(json);
        }
        else
        {
            messageContent = await action(message);
            Assert.NotNull(messageContent, $"Message content is null");
            if (!message.ForwardMessageId.HasValue)
            {
                await PrepareAndValidateAttachmentAsync(senderSessionUnit, messageContent);
                messageContent.SetOwnerId(senderSessionUnit.OwnerId);
            }
            if (messageContent.Id == Guid.Empty)
            {
                messageContent.SetId(GuidGenerator.Create());
            }
            message.SetMessageContent(messageContent);
            message.SetContentJson(SerializeContentJsonForStorage(message));
        }

        //设置提醒
        await ApplyRemindIdListAsync(senderSessionUnit, message, remindList);

        //设置关注者
        await ApplyMessageFollowersAsync(senderSessionUnit, message);

        // Message Validator
        await MessageValidator.CheckAsync(message);

        ////sessionUnitCount
        //var sessionUnitCount = message.IsPrivateMessage() ? 2 : unitCacheList.Count();

        //message.SetSessionUnitCount(sessionUnitCount);

        // Resolve the sender projection before taking the session row lock.
        // It depends on the already authorized session unit, not the message ID.
        var senderSnapshot = message.SenderSessionUnit == null && message.SenderSessionUnitId.HasValue
            ? await SessionUnitManager.MapToSenderAsync(senderSessionUnit)
            : null;
        var preparationMs = sw.ElapsedMilliseconds;

        // Allocate as late as possible to avoid holding the session row lock during validation.
        var sessionSeq = await SessionRepository.UpdateLastMessageSeqAsync(sessionId, cancellationTokenProvider.Token);
        onSequenceAllocated?.Invoke();
        message.SetSessionSeq(sessionSeq);
        var sequenceEndMs = sw.ElapsedMilliseconds;

        if (cleanupOnRollback)
            await MessageCacheManager.PrepareRoomMessageWriteAsync(sessionId);

        var beforeInsertMs = sw.ElapsedMilliseconds;

        // Save
        message = message.ForwardMessageId.HasValue
            ? await Repository.InsertForwardedMessageAsync(message, messageContent, cancellationTokenProvider.Token)
            : await Repository.InsertAsync(message, autoSave: true);

        var insertEndMs = sw.ElapsedMilliseconds;
        await BindAttachmentsAfterInsertAsync(message, messageContent);

        // Finish fallible SQL writes before publishing the message to Redis.
        var beforeUpdatesMs = sw.ElapsedMilliseconds;
        await SessionRepository.UpdateLastMessageIdAsync(sessionId, message.Id);

        // update SessionUnitSetting LastSendMessageId
        await SessionUnitSettingRepository.UpdateLastSendMessageAsync(senderSessionUnit.Id, message.Id, message.CreationTime);

        //更新引用次数
        await UpdateQuoteCountAsync(message.QuotePath);

        ////更新转发次数
        await UpdateForwardCountAsync(message.ForwardPath);

        cancellationTokenProvider.Token.ThrowIfCancellationRequested();
        var transaction = UnitOfWorkManager.Current;
        if (transaction?.Options.IsTransactional == true)
        {
            var rollbackMessageId = message.Id;
            transaction.Failed += (_, _) =>
            {
                if (transaction.IsCompleted) return;
                try
                {
                    // Request cancellation can itself be the cause of rollback.
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    Task.WhenAll(
                        MessageCache.RemoveAsync(new MessageCacheKey(rollbackMessageId), hideErrors: false, considerUow: false, token: cleanup.Token),
                        SessionMaxMessageIdCache.RemoveAsync(new SessionMaxMessageIdCacheKey(sessionId), hideErrors: false, considerUow: false, token: cleanup.Token),
                        SessionUnitCacheManager.RemoveSessionMessageAsync(sessionId, rollbackMessageId))
                        .GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "Failed to clean rolled-back message cache {MessageId}", rollbackMessageId);
                }
            };
        }

        // 缓存消息
        var beforeCacheMs = sw.ElapsedMilliseconds;
        await SetCacheInternalAsync(message, senderSessionUnit, senderSnapshot, null,
            cleanupOnRollback ? false : null, false, cancellationTokenProvider.Token);

        // update Session LastMessage
        await SessionUnitCacheManager.UpdateLastMessageAsync(senderSessionUnit, message);

        var cacheEndMs = sw.ElapsedMilliseconds;
        // 发出事件 (移动到本地事伯 MessageCreated)
        //await PublishDistributedEventAsync(message, message.ForwardMessageId.HasValue ? Command.Forward : Command.Created);

        ////以下可能导致锁表
        //await SessionUnitManager.UpdateLastMessageIdAsync(senderSessionUnit.MessageId, message.MessageId);

        //await CurrentUnitOfWork.SaveChangesAsync();

        //var isPrivateMessage = message.IsPrivateMessage();
        //// Args
        //var sessionUnitIncrementJobArgs = new SessionUnitIncrementJobArgs()
        //{
        //    SessionId = message.SessionId.Value,
        //    SenderSessionUnitId = message.SenderSessionUnitId.Value,
        //    RemindSessionUnitIdList = message.MessageReminderList.Select(x => x.SessionUnitId).ToList(),
        //    PrivateBadgeSessionUnitIdList = isPrivateMessage ? [message.ReceiverSessionUnitId.Value] : [],
        //    FollowingSessionUnitIdList = !isPrivateMessage ? await FollowManager.GetFollowerIdListAsync(message.SenderSessionUnitId.Value) : [],
        //    LastMessageId = message.MessageId,
        //    IsRemindAll = message.IsRemindAll,
        //    MessageCreationTime = message.CreationTime
        //};

        //Logger.LogInformation($"{nameof(SessionUnitIncrementJobArgs)}:{JsonSerializer.Serialize(sessionUnitIncrementJobArgs)}");

        //if (await ShouldbeBackgroundJobAsync(senderSessionUnit, message))
        //{
        //    var jobId = await BackgroundJobManager.EnqueueAsync(sessionUnitIncrementJobArgs);
        //    Logger.LogInformation($"{nameof(SessionUnitIncrementJobArgs)} backgroupJobId:{jobId}");
        //}
        //else
        //{
        //    Logger.LogWarning($"BackgroundJobManager.IsAvailable():False");
        //    await SessionUnitManager.IncremenetAsync(sessionUnitIncrementJobArgs);
        //}

        Logger.LogInformation(
            "CreateMessageAsync MessageId={MessageId} TotalMs={TotalMs} PrepareMs={PrepareMs} SequenceMs={SequenceMs} CachePrepareMs={CachePrepareMs} InsertMs={InsertMs} AttachmentsMs={AttachmentsMs} CacheWriteMs={CacheWriteMs} FinalUpdatesMs={FinalUpdatesMs}",
            message.Id, sw.ElapsedMilliseconds, preparationMs, sequenceEndMs - preparationMs,
            beforeInsertMs - sequenceEndMs, insertEndMs - beforeInsertMs, beforeUpdatesMs - insertEndMs,
            cacheEndMs - beforeCacheMs, beforeCacheMs - beforeUpdatesMs);

        return message;
    }

    /// <summary>
    /// 更新转发次数
    /// </summary>
    /// <param name="forwardPath"></param>
    /// <returns></returns>
    protected virtual async Task UpdateForwardCountAsync(string forwardPath)
    {
        var messageIdList = await ResolveMessageIdAsync(forwardPath);

        if (messageIdList.Count != 0)
        {
            await Repository.IncrementForwardCountAsync(messageIdList);
        }
    }

    /// <summary>
    /// 更新引用次数
    /// </summary>
    /// <param name="quotePath"></param>
    /// <returns></returns>
    protected virtual async Task UpdateQuoteCountAsync(string quotePath)
    {
        var messageIdList = await ResolveMessageIdAsync(quotePath);

        if (messageIdList.Count != 0)
        {
            await Repository.IncrementQuoteCountAsync(messageIdList);
        }
    }

    /// <summary>
    /// 解析消息Id
    /// </summary>
    /// <param name="messageIdPath"></param>
    /// <returns></returns>
    protected virtual Task<List<long>> ResolveMessageIdAsync(string messageIdPath)
    {
        var messageIdList = new List<long>();

        if (!messageIdPath.IsNullOrWhiteSpace())
        {
            messageIdList = messageIdPath.Split(Message.Delimiter)
                .Where(x => long.TryParse(x, out _))
                .Select(long.Parse)
                .ToList();
        }

        return Task.FromResult(messageIdList);
    }

    //protected virtual async Task<bool> ShouldbeBackgroundJobAsync(SessionUnit senderSessionUnit, Message message)
    //{
    //    await Task.Yield();

    //    return BackgroundJobManager.IsAvailable();

    //    //var useBackgroundJobSenderMinSessionUnitCount = await SettingProvider.GetWalletAsync<int>(ChatSettings.UseBackgroundJobSenderMinSessionUnitCount);

    //    //return BackgroundJobManager.IsAvailable() && !message.IsPrivate && message.SessionUnitCount > useBackgroundJobSenderMinSessionUnitCount;

    //    ////return false;
    //}

    //protected virtual async Task BatchUpdateSessionUnitAsync(SessionUnit senderSessionUnit, Message message)
    //{
    //    Logger.LogInformation($"BatchUpdateSessionUnitAsync");

    //    await SessionUnitManager.UpdateCachesAsync(senderSessionUnit, message);

    //    if (await ShouldbeBackgroundJobAsync(senderSessionUnit, message))
    //    {
    //        var jobId = await BackgroundJobManager.EnqueueAsync(new UpdateStatsForSessionUnitArgs()
    //        {
    //            SenderSessionUnitId = senderSessionUnit.MessageId,
    //            MessageId = message.MessageId,
    //        });

    //        Logger.LogInformation($"JobId:{jobId}");

    //        return;
    //    }
    //    //
    //    await SessionUnitManager.BatchUpdateAsync(senderSessionUnit, message);
    //}


    [GeneratedRegex("@([^@ ]+) ?")]
    private static partial Regex RemindNameRegex();

    /// <summary>
    /// 提取提醒人Id列表
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    protected virtual async Task<List<Guid>> ApplyReminderIdListForTextContentAsync(SessionUnitCacheItem senderSessionUnit, Message message)
    {
        var unitIdList = new List<Guid>();
        //@XXX
        if (message.MessageType != MessageTypes.Text)
        {
            return unitIdList;
        }
        //Guid.TryParse(message.Receiver, out Guid roomId);
        var textContent = message.GetContentEntity() as TextContent;

        Assert.If(textContent == null, "TextContent is null");

        var text = textContent.Text;

        var reg = RemindNameRegex();

        //例如我想提取 @中的NAME值
        var match = reg.Match(text);

        var nameList = new List<string>();

        for (var i = 0; i < match.Groups.Count; i++)
        {
            string value = match.Groups[i].Value;

            if (!value.IsNullOrWhiteSpace() && !value.StartsWith("@"))
            {
                nameList.Add(value);
            }
        }
        if (nameList.Count == 0)
        {
            return unitIdList;
        }
        var textList = new string[] { "所有人", "everyone" };

        if (nameList.Any(x => textList.Contains(x)))
        {
            //creator or manager
            //if (senderSessionUnit.Setting.IsCreator)
            //{
            message.SetRemindAll();
            //}
            return unitIdList;
        }

        unitIdList = await SessionUnitManager.GetIdListByNameAsync(senderSessionUnit.SessionId.Value, nameList);

        return unitIdList;
    }

    /// <summary>
    /// 设置提醒
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <param name="remindIdList"></param>
    /// <returns></returns>
    protected virtual async Task<List<Guid>> ApplyRemindIdListAsync(SessionUnitCacheItem senderSessionUnit, Message message, List<Guid> remindIdList)
    {
        //私有消息不设置提醒
        if (message.IsPrivateMessage())
        {
            return [];
        }

        var finalRemindIdList = await ApplyReminderIdListForTextContentAsync(senderSessionUnit, message);

        if (remindIdList.IsAny())
        {
            finalRemindIdList = finalRemindIdList.Concat(remindIdList).Distinct().ToList();
        }

        if (finalRemindIdList.Count == 0)
        {
            return [];
        }

        message.SetReminder(finalRemindIdList, ReminderTypes.Normal);

        //await SessionUnitManager.IncrementRemindMeCountAsync(message.CreationTime, finalRemindIdList);

        return finalRemindIdList;
    }


    /// <summary>
    /// 设置关注
    /// </summary>
    /// <param name="senderSessionUnit"></param>
    /// <param name="message"></param>
    /// <returns></returns>
    protected virtual async Task<List<Guid>> ApplyMessageFollowersAsync(SessionUnitCacheItem senderSessionUnit, Message message)
    {
        var followerIdList = await FollowManager.GetFollowerIdListAsync(senderSessionUnit.Id);
        message.SetFollowerIds(followerIdList);
        return followerIdList;
    }

    /// <inheritdoc />
    public virtual async Task<MessageInfo<TContentInfo>> SendAsync<TContentInfo, TContentEntity>(
        SessionUnitCacheItem senderSessionUnit,
        MessageInput<TContentInfo> input)
        where TContentInfo : IContentInfo
        where TContentEntity : IContentEntity
    {
        var messageContent = ObjectMapper.Map<TContentInfo, TContentEntity>(input.Content);
        return await SendAsync<TContentInfo, TContentEntity>(senderSessionUnit, input, messageContent);
    }

    /// <inheritdoc />
    public virtual async Task<MessageInfo<TContentInfo>> SendAsync<TContentInfo, TContentEntity>(
        SessionUnitCacheItem senderSessionUnit,
        MessageInput input,
        TContentEntity contentEntity)
        where TContentInfo : IContentInfo
        where TContentEntity : IContentEntity
    {
        var message = await CreateMessageAsync(senderSessionUnit,
            async (entity) => await Task.FromResult(contentEntity),
            clientMessageId: input.ClientMessageId,
            quoteMessageId: input.QuoteMessageId,
            remindList: input.RemindList,
            receiverSessionUnitId: input.ReceiverSessionUnitId);

        //var output = ObjectMapper.Map<Message, MessageInfo<object>>(message);
        var output = ObjectMapper.Map<Message, MessageInfo<TContentInfo>>(message);
        //var output = new MessageInfo<TContentInfo>() { MessageId = message.MessageId };
        output.SenderSessionUnit ??= await SessionUnitManager.MapToSenderAsync(senderSessionUnit);
        //if (message.IsPrivateMessage())
        //{
        //    var receiverSessionUnit = await SessionUnitManager.GetCacheAsync(input.ReceiverSessionUnitId.Value);

        //    Assert.If(receiverSessionUnit.SessionId != senderSessionUnit.SessionId, $"Fail ReceiverSessionUnitId:{input.ReceiverSessionUnitId}");

        //    await ChatPusher.ExecutePrivateAsync(
        //    [
        //        senderSessionUnit, receiverSessionUnit
        //    ], output, input.IgnoreConnections);
        //}
        //else
        //{
        //    await ChatPusher.ExecuteBySessionIdAsync(message.SessionId.Value, output, input.IgnoreConnections);
        //}
        return output;
    }

    /// <inheritdoc />
    public virtual async Task<Dictionary<string, long>> RollbackAsync(Message message)
    {
        if (message.IsRollbackMessage())
            return new Dictionary<string, long> { { "MessageId", message.Id } };

        int allowRollbackHours = await SettingProvider.GetAsync<int>(ChatSettings.AllowRollbackHours);

        var nowTime = Clock.Now;

        //var message = await Repository.GetWalletAsync(messageId);

        //Assert.If(message.Sender != LoginInfo.UserId, $"无权限撤回别人消息！");

        Assert.If(nowTime > message.CreationTime.AddHours(allowRollbackHours), $"超过{allowRollbackHours}小时的消息不能被撤回！");

        if (Config.ChangeSyncEnabled)
        {
            var change = await LazyServiceProvider.LazyGetRequiredService<IMessageChangeRepository>()
                .AppendRollbackAsync(message, nowTime, "撤回消息", cancellationTokenProvider.Token);
            if (change.AlreadyApplied)
                return new Dictionary<string, long> { { "MessageId", message.Id } };
            message.Rollback(change.ChangedAt);
            message.SetMessageChangeId(change.Version);
        }
        else
        {
            message.Rollback(nowTime);
        }

        //(移动到本地事伯 MessageCreated)
        //await PublishDistributedEventAsync(message, Command.Rollback);

        //await Repository.UpdateAsync(message, true);
        await UnitOfWorkManager.Current.SaveChangesAsync();

        return new Dictionary<string, long>() { { "MessageId", message.Id } };
    }

    /// <summary>Records a shared message update change in the current transactional unit of work.</summary>
    public virtual async Task<long?> RecordMessageUpdatedAsync(
        Message message,
        DateTime? time = null,
        string description = null,
        Action<Message> applyChanges = null)
    {
        if (!Config.ChangeSyncEnabled)
        {
            applyChanges?.Invoke(message);
            return null;
        }

        var change = await LazyServiceProvider.LazyGetRequiredService<IMessageChangeRepository>()
            .AppendUpdateAsync(message, time ?? Clock.Now, description, cancellationTokenProvider.Token);
        applyChanges?.Invoke(message);
        message.SetMessageChangeId(change.Version);
        await UnitOfWorkManager.Current.SaveChangesAsync();
        return change.Version;
    }

        //return await ChatPusher.ExecuteBySessionIdAsync(message.SessionId.Value, new RollbackMessageCommandPayload
        //{
        //    MessageId = message.Id,
        //});

    /// <inheritdoc />
    public virtual async Task<List<Message>> ForwardAsync(Guid sessionUnitId, long sourceMessageId, List<Guid> targetSessionUnitIdList)
    {
        var currentSessionUnit = await SessionUnitManager.GetAsync(sessionUnitId);

        Assert.If(!currentSessionUnit.Setting.IsEnabled, $"Current session unit disabled.", nameof(currentSessionUnit.Setting.IsEnabled));

        Assert.If(!await Repository.CanReadAsync(sessionUnitId, sourceMessageId), "Source message is not visible.");
        var sourceMessage = (await Repository.GetCacheMissMessagesAsync([sourceMessageId], cancellationTokenProvider.Token))
            .FirstOrDefault()
            ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Message), sourceMessageId);

        Assert.If(sourceMessage.IsRollbackMessage(), $"message already rollback：{sourceMessageId}", nameof(currentSessionUnit.Setting.IsEnabled));

        Assert.If(sourceMessage.IsDisabledForward(), $"MessageType:'{sourceMessage.MessageType}' is disabled forward");

        Assert.If(sourceMessage.IsPrivateMessage(), $"Private messages cannot be forward");

        Assert.If(currentSessionUnit.SessionId != sourceMessage.SessionId, $"The sender and message are not in the same session, messageSessionId:{sourceMessage.SessionId}", nameof(currentSessionUnit.SessionId));

        var messageContent = sourceMessage.GetTypedContentEntity();

        Assert.NotNull(messageContent, $"MessageContent is null. Source message:{sourceMessage}");

        var messageList = new List<Message>();

        var args = new List<(Guid, MessageInfo<object>)>();

        foreach (var targetSessionUnitId in targetSessionUnitIdList.Distinct())
        {
            var targetSessionUnit = await SessionUnitManager.GetCacheAsync(targetSessionUnitId);

            Assert.If(!targetSessionUnit.IsEnabled, $"Target session unit disabled,key:{targetSessionUnit.Id}");

            Assert.If(!targetSessionUnit.IsInputEnabled, $"Target session unit input state is disabled,key:{targetSessionUnit.Id}");

            Assert.If(currentSessionUnit.OwnerId != targetSessionUnit.OwnerId, $"[TargetSessionUnitId:{targetSessionUnitId}] is fail.");

            var newMessage = await CreateMessageAsync(targetSessionUnit, async (x) =>
            {
                x.SetForwardMessage(sourceMessage);
                await Task.Yield();
                return messageContent;
            });
            messageList.Add(newMessage);

            //await PublishDistributedEventAsync(newMessage, Command.Forward);

            var output = ObjectMapper.Map<Message, MessageInfo<object>>(newMessage);

            //var output = new MessageInfo<object>() { MessageId = newMessage.MessageId };

            args.Add((newMessage.SessionId.Value, output));
        }

        ////push
        //foreach (var arg in args)
        //{
        //    await ChatPusher.ExecuteBySessionIdAsync(arg.Item1, arg.Item2, null);
        //}

        return messageList;
    }

    /// <inheritdoc />
    public Task<bool> IsRemindAsync(long messageId, Guid sessionUnitId)
    {
        return MessageReminderRepository.AnyAsync(x => x.MessageId == messageId && x.SessionUnitId == sessionUnitId);
    }

    public async Task<List<long>> GetRemindMessageIdListAsync(Guid sessionUnitId, List<long> messageIdList)
    {
        if (messageIdList == null || messageIdList.Count == 0)
        {
            return [];
        }
        return (await MessageReminderRepository.GetQueryableAsync())
            .Where(x => messageIdList.Contains(x.MessageId) && x.SessionUnitId == sessionUnitId)
            .Select(x => x.MessageId)
            .ToList();
    }

    public virtual async Task<MessageCacheItem> SetCacheAsync(
        Message message,
        SessionUnitCacheItem senderSessionUnit = null,
        DistributedCacheEntryOptions options = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default) =>
        await SetCacheInternalAsync(message, senderSessionUnit, null, options, hideErrors, considerUow, token);

    private async Task<MessageCacheItem> SetCacheInternalAsync(
        Message message,
        SessionUnitCacheItem senderSessionUnit,
        SessionUnitSenderInfo senderSnapshot,
        DistributedCacheEntryOptions options,
        bool? hideErrors,
        bool considerUow,
        CancellationToken token)
    {
        var messageInfo = ObjectMapper.Map<Message, MessageCacheItem>(message);

        //fix: 导航属性没有加载完全 改为手动转换Map
        if (message.SenderSessionUnit == null && message.SenderSessionUnitId.HasValue)
        {
            senderSessionUnit ??= await SessionUnitManager.GetCacheAsync(message.SenderSessionUnitId.Value);
            //messageInfo.SenderSessionUnit = ObjectMapper.Map<SessionUnit, SessionUnitSenderInfo>(senderSessionUnit);
            messageInfo.SenderSessionUnit = senderSnapshot ?? await SessionUnitManager.MapToSenderAsync(senderSessionUnit);
        }

        messageInfo.Content ??= message.GetContentDto();

        // Both values are ready. Await both writes before publishing the sorted-set entry.
        var slim = messageInfo.ToSlimRedisCopy();
        await Task.WhenAll(
            SessionMaxMessageIdCache.SetAsync(new SessionMaxMessageIdCacheKey(message.SessionId.Value),
                new SessionMaxMessageIdCacheItem { MaxMessageId = message.Id }, hideErrors: hideErrors, token: token),
            MessageCache.SetAsync(new MessageCacheKey(messageInfo.Id), slim, options ?? CacheOptions, hideErrors, considerUow, token));

        return messageInfo;
    }

    public async Task<MessageCacheItem> GetCacheAsync(
        long messageId,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var item = await MessageCache.GetAsync(new MessageCacheKey(messageId), hideErrors, considerUow, token);
        var list = item == null ? new List<MessageCacheItem>() : [item];
        await PopulateSessionSeqAsync(list, token);
        await HydrateSenderSessionUnitsAsync(list);
        return item;
    }

    public async Task<KeyValuePair<MessageCacheKey, MessageCacheItem>[]> GetManyCacheAsync(
        IEnumerable<long> messageIds,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var items = await MessageCache.GetManyAsync(messageIds.Select(x => new MessageCacheKey(x)), hideErrors, considerUow, token);
        var nonNullItems = items.Where(x => x.Value != null).Select(x => x.Value).ToList();
        await PopulateSessionSeqAsync(nonNullItems, token);
        await HydrateSenderSessionUnitsAsync(nonNullItems);
        return items;
    }

    public async Task<KeyValuePair<MessageCacheKey, MessageCacheItem>[]> GetOrAddManyCacheAsync(
        IEnumerable<long> messageIds,
        Func<DistributedCacheEntryOptions> optionsFactory = null,
        bool? hideErrors = null,
        bool considerUow = false,
        CancellationToken token = default)
    {
        var cacheKeys = messageIds.Select(x => new MessageCacheKey(x));

        var list = await MessageCache.GetOrAddManyAsync(cacheKeys, async (keys) =>
        {
            var missingIds = keys.Select(x => x.MessageId).ToList();

            var entities = await Repository.GetCacheMissMessagesAsync(missingIds, token)
                ?? await Repository.GetListAsync(x => missingIds.Contains(x.Id), cancellationToken: token);

            var dict = entities.ToDictionary(
                x => new MessageCacheKey(x.Id),
                x =>
                {
                    var mapped = ObjectMapper.Map<Message, MessageCacheItem>(x);
                    mapped.Content ??= x.GetContentDto();
                    return mapped.ToSlimRedisCopy();
                });

            return [.. keys.Select(x =>
                new KeyValuePair<MessageCacheKey, MessageCacheItem>(x, dict.TryGetValue(x, out var cacheItem) ? cacheItem : null)
            )];

        }, optionsFactory ?? (() => CacheOptions), hideErrors, considerUow, token);

        var nonNullItems = list.Where(x => x.Value != null).Select(x => x.Value).ToList();
        await PopulateSessionSeqAsync(nonNullItems, token);
        await HydrateSenderSessionUnitsAsync(nonNullItems);
        return list;

    }

    private async Task HydrateSenderSessionUnitsAsync(List<MessageCacheItem> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        // Deduplicate sender SessionUnitIds across messages and quoted messages so a page of
        // N messages only triggers a single batch lookup for the few distinct senders.
        var messages = items.Select(x => (MessageInfo<object>)x)
            .Concat(items.Where(x => x.QuoteMessage != null).Select(x => x.QuoteMessage)).ToList();
        var distinctUnitIds = messages
            .Where(x => x.SenderSessionUnitId.HasValue)
            .Select(x => x.SenderSessionUnitId!.Value)
            .Distinct()
            .ToList();
        if (distinctUnitIds.Count == 0)
        {
            return;
        }

        var units = await SessionUnitManager.GetCacheManyAsync(distinctUnitIds);
        var validUnits = units.Where(x => x.Value != null).Select(x => x.Value).ToList();
        if (validUnits.Count == 0)
        {
            return;
        }

        var senders = (await SessionUnitManager.MapToSenderAsync(validUnits))
            .ToDictionary(x => x.Id);
        foreach (var message in messages)
        {
            if (message.SenderSessionUnitId.HasValue &&
                senders.TryGetValue(message.SenderSessionUnitId.Value, out var sender) &&
                (message.SenderSessionUnit?.Owner == null || sender.Owner != null))
            {
                message.SenderSessionUnit = sender;
            }
        }
    }

    private async Task PopulateSessionSeqAsync(IEnumerable<MessageCacheItem> items, CancellationToken token)
    {
        var entries = items.SelectMany(x => x.QuoteMessage == null
            ? new MessageInfo[] { x }
            : [x, x.QuoteMessage]).Where(x => x.SessionSeq <= 0 && x.Id > 0).ToList();
        if (entries.Count == 0) return;

        var entriesById = entries.ToLookup(x => x.Id);
        var query = await Repository.GetQueryableAsync();
        foreach (var ids in entriesById.Select(x => x.Key).Chunk(500))
        {
            var projected = query.Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.SessionSeq });
            var values = projected is IAsyncEnumerable<object>
                ? await EntityFrameworkQueryableExtensions.ToListAsync(projected, token)
                : projected.ToList();
            foreach (var value in values)
                foreach (var entry in entriesById[value.Id]) entry.SessionSeq = value.SessionSeq;
        }
    }

    public async Task<long> GetMaxMessageIdAsync(Guid sessionId)
    {
        var cache = await SessionMaxMessageIdCache.GetOrAddAsync(new SessionMaxMessageIdCacheKey(sessionId), async () =>
        {
            var queryable = await Repository.GetQueryableAsync();

            var list = await queryable
                .Where(x => x.SessionId == sessionId)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .Take(1)
                .ToListAsync();

            var maxMessageId = list.FirstOrDefault();

            return new SessionMaxMessageIdCacheItem()
            {
                MaxMessageId = maxMessageId
            };
        }, () => CacheOptions);

        return cache.MaxMessageId;
    }

    public async Task SetMaxMessageIdAsync(Guid sessionId, long messageId)
    {
        await SessionMaxMessageIdCache.SetAsync(new SessionMaxMessageIdCacheKey(sessionId), new SessionMaxMessageIdCacheItem()
        {
            MaxMessageId = messageId
        });
    }
}
