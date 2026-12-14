using IczpNet.AbpCommons;
using IczpNet.AbpCommons.Extensions;
using IczpNet.Chat.BaseAppServices;
using IczpNet.Chat.BaseDtos;
using IczpNet.Chat.DataFilters;
using IczpNet.Chat.DeletedRecorders;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Enums.Dtos;
using IczpNet.Chat.FavoritedRecorders;
using IczpNet.Chat.Follows;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageSections.Messages.Dtos;
using IczpNet.Chat.OpenedRecorders;
using IczpNet.Chat.ReadedRecorders;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.Specifications;
using IczpNet.Chat.SessionUnitSettings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Runtime.CompilerServices;
using System.Threading;
using Volo.Abp.Users;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageServices;

/// <summary>
/// 消息管理器
/// </summary>
public partial class MessageAppService(
    IDeletedRecorderManager deletedRecorderManager,
    IMessageRepository repository,
    IReadedRecorderManager readedRecorderManager,
    IOpenedRecorderManager openedRecorderManager,
    IFavoritedRecorderManager favoriteManager,
    IFollowManager followManager,
    ISessionUnitCacheManager sessionUnitCacheManager,
    ISessionUnitRepository sessionUnitRepository,
    ISessionUnitSettingManager sessionUnitSettingManager,
    ISessionUnitFriendshipMapper sessionUnitFriendshipMapper,
    IMessageManager messageManager) : ChatAppService, IMessageAppService
{
    public IDeletedRecorderManager DeletedRecorderManager { get; } = deletedRecorderManager;
    protected IMessageRepository Repository { get; } = repository;
    protected IReadedRecorderManager ReadedRecorderManager { get; } = readedRecorderManager;
    protected IOpenedRecorderManager OpenedRecorderManager { get; } = openedRecorderManager;
    protected IFavoritedRecorderManager FavoritedRecorderManager { get; } = favoriteManager;
    protected IFollowManager FollowManager { get; } = followManager;
    public ISessionUnitCacheManager SessionUnitCacheManager { get; } = sessionUnitCacheManager;
    protected ISessionUnitRepository SessionUnitRepository { get; } = sessionUnitRepository;
    public ISessionUnitSettingManager SessionUnitSettingManager { get; } = sessionUnitSettingManager;
    public ISessionUnitFriendshipMapper SessionUnitFriendshipMapper { get; } = sessionUnitFriendshipMapper;
    protected IMessageManager MessageManager { get; } = messageManager;
    //protected ILogger Logger => LazyServiceProvider.LazyGetService<ILogger>(provider => LoggerFactory?.CreateLogger(GetType().FullName!) ?? NullLogger.Instance);

    /// <summary>
    /// 获取禁止转发的消息类型
    /// </summary>
    /// <returns></returns>
    [HttpGet]
    [AllowAnonymous]
    public Task<List<EnumDto>> GetDisabledForwardListAsync()
    {
        var result = MessageExtentions.DisabledForwardList
            .Select(x => new EnumDto()
            {
                Name = Enum.GetName(x),
                Description = x.GetDescription(),
                Value = (int)x
            })
            .ToList();

        return Task.FromResult(result);
    }

    private async Task<IQueryable<Message>> CreateQueryableAsync(SessionUnit entity, MessageGetListInput input)
    {
        var sessionId = entity.SessionId;
        var sessionUnitId = entity.Id;
        //var setting = entity.Setting;

        var setting = await SessionUnitSettingManager.GetOrAddCacheAsync(sessionUnitId);

        //var deletedIdList = await DeletedRecorderManager.GetDeletedMessageIdListAsync(sessionUnitId);

        //var followingIdList = await FollowManager.GetFollowingIdListAsync(sessionUnitId);

        var normalizedExts = input.Extensions?
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim().TrimStart('.').ToLower())
            .Distinct()
            .ToList();

        var query = (await Repository.GetQueryableAsync())
            .Where(x => x.SessionId == sessionId)
            .Where(new OwnerMessageSpecification(entity.OwnerId, entity.Id).ToExpression())
            //排除已删除的消息
            .Where(x => !x.DeletedList.Any(d => d.SessionUnitId == sessionUnitId && d.MessageId == x.Id))
            //排除已删除的消息 -- 删除数据量大小，不稳定
            //.WhereIf(deletedIdList.Count != 0, x => !deletedIdList.Contains(x.Id))
            .WhereIf(setting.HistoryFristTime.HasValue, x => x.CreationTime >= setting.HistoryFristTime)
            .WhereIf(setting.HistoryLastTime.HasValue, x => x.CreationTime < setting.HistoryLastTime)
            .WhereIf(setting.ClearTime.HasValue, x => x.CreationTime > setting.ClearTime)

            .WhereIf(input.StartTime.HasValue, x => x.CreationTime >= input.StartTime)
            .WhereIf(input.EndTime.HasValue, x => x.CreationTime < input.EndTime)

            .WhereIf(input.MessageTypes.IsAny(), x => input.MessageTypes.Contains(x.MessageType))

            //.WhereIf(input.IsFollowed.HasValue, x => followingIdList.Contains(x.SenderSessionUnitId.Value))
            .WhereIf(input.IsFollowed.HasValue, x => x.MessageFollowerList.Any(d => d.SessionUnitId == sessionUnitId))

            .WhereIf(input.IsRemind == true, x => x.IsRemindAll || x.MessageReminderList.Any(x => x.SessionUnitId == sessionUnitId))
            .WhereIf(input.SenderId.HasValue, x => x.SenderId == input.SenderId)
            .WhereIf(input.ForwardDepth.HasValue, x => x.ForwardDepth == input.ForwardDepth.Value)
            .WhereIf(input.QuoteDepth.HasValue, x => x.QuoteDepth == input.QuoteDepth.Value)
            .WhereIf(input.MinMessageId.HasValue, x => x.Id > input.MinMessageId)
            .WhereIf(input.MaxMessageId.HasValue, x => x.Id < input.MaxMessageId)
            .WhereIf(input.MinSize.HasValue, x => x.Size >= input.MinSize)
            .WhereIf(input.MaxSize.HasValue, x => x.Size < input.MaxSize)
            .WhereIf(!input.Keyword.IsNullOrWhiteSpace(), x =>
                x.TextContentList.Any(d => d.Text.Contains(input.Keyword)) ||
                x.FileContentList.Any(f => f.FileName.Contains(input.Keyword)) ||
                x.ImageContentList.Any(i => i.FileName.Contains(input.Keyword)) ||
                x.VideoContentList.Any(v => v.FileName.Contains(input.Keyword)) ||
                x.SoundContentList.Any(s => s.FileName.Contains(input.Keyword)))
            .WhereIf(normalizedExts != null && normalizedExts.Count > 0, x =>
                x.FileContentList.Any(f => normalizedExts.Contains(f.Suffix.ToLower())) ||
                x.ImageContentList.Any(i => normalizedExts.Contains(i.Suffix.ToLower())) ||
                x.VideoContentList.Any(v => normalizedExts.Contains(v.Suffix.ToLower())) ||
                x.SoundContentList.Any(s => normalizedExts.Contains(s.Suffix.ToLower())))
            ;

        return query;

    }

    /// <summary>
    /// 填充设置信息
    /// </summary>
    /// <param name="result"></param>
    /// <returns></returns>
    private async Task FillSettingsAsync(PagedResultDto<MessageOwnerDto> result)
    {
        var senderUnitIdList = result.Items
            .Where(x => x.SenderSessionUnitId != null)
            .Select(x => x.SenderSessionUnitId.Value)
            .Distinct()
            .ToList();

        var settings = await SessionUnitSettingManager.GetOrAddManyCacheAsync(senderUnitIdList);

        var settingsMap = settings.ToDictionary(x => x.Key, x => x.Value);

        //foreach (var item in result.Items)
        //{
        //    if (item.SenderSessionUnitId.HasValue && settingsMap.TryGetValue(item.SenderSessionUnitId.Value, out var senderSetting))
        //    {
        //        item.SenderSessionUnit.Setting = ObjectMapper.Map<SessionUnitSettingCacheItem, SessionUnitSettingSimpleDto>(senderSetting);
        //    }
        //}
    }

    /// <summary>
    /// 统计信息
    /// </summary>
    /// <param name="sessionUnitId"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    private async Task FillStatisticsAsync(Guid sessionUnitId, PagedResultDto<MessageOwnerDto> result)
    {
        var followingIdList = await FollowManager.GetFollowingIdListAsync(sessionUnitId);

        // 一次性获取(实时查询)
        var messageIdList = result.Items.Select(x => x.Id).ToList();
        var readMessageIdList = await ReadedRecorderManager.GetRecorderMessageIdListAsync(sessionUnitId, messageIdList);
        var openedMessageIdList = await OpenedRecorderManager.GetRecorderMessageIdListAsync(sessionUnitId, messageIdList);
        var favoritedMessageIdList = await FavoritedRecorderManager.GetRecorderMessageIdListAsync(sessionUnitId, messageIdList);
        var remindMessageIdList = await MessageManager.GetRemindMessageIdListAsync(sessionUnitId, messageIdList);

        foreach (var e in result.Items)
        {
            e.IsReaded = readMessageIdList.Contains(e.Id);
            e.IsOpened = openedMessageIdList.Contains(e.Id);
            e.IsFavorited = favoritedMessageIdList.Contains(e.Id);
            e.IsFollowing = e.SenderSessionUnitId.HasValue && followingIdList.Contains(e.SenderSessionUnitId.Value);
            e.IsRemindMe = remindMessageIdList.Contains(e.Id);
        }

    }

    /// <summary>
    /// 好友关系
    /// </summary>
    /// <param name="ownerId"></param>
    /// <param name="result"></param>
    /// <returns></returns>
    private async Task FillFriendshipAsync(long ownerId, PagedResultDto<MessageOwnerDto> result)
    {
        // friendship
        var distnactionIds = result.Items
            .Where(x => x.SenderSessionUnit != null)
            .Select(x => x.SenderSessionUnit.OwnerId)
            .Distinct()
            .ToHashSet();

        if (distnactionIds.Count == 0)
        {
            return;
        }

        var friendsMap = await SessionUnitManager.LoadFriendsMapAsync([ownerId]);

        var unitIdMap = friendsMap.GetOrDefault(ownerId)?.ToDictionary(x => x.DestinationId, x => x.SessionUnitId);

        if (unitIdMap == null || unitIdMap.Count == 0)
        {
            return;
        }

        var targetUnitIds = unitIdMap
            .Where(x => distnactionIds.Contains(x.Key))
            .Select(x => x.Value)
            .Distinct()
            .ToList();

        if (targetUnitIds.Count == 0)
        {
            return;
        }

        var friendshipSessionUnits = await SessionUnitCacheManager.GetManyAsync(targetUnitIds);

        var friendMap = friendshipSessionUnits
            .Select(x => x.Value)
            .Where(x => x != null && x.DestinationId.HasValue)
            .DistinctBy(x => x!.DestinationId!.Value)
            .ToDictionary(x => x!.DestinationId!.Value, x => x!);

        //var destnactions = await SessionUnitManager.FindManyAsync(ownerId, distnactionIds);

        //var friendsMap = destnactions
        //    .GroupBy(x => x.DestinationId)
        //    .ToDictionary(x => x.Key, g => g.FirstOrDefault());

        foreach (var item in result.Items)
        {
            if (item.SenderSessionUnit == null)
            {
                Logger.LogWarning($"item.SenderSessionUnit is null, MessageId:{item.Id}");
                continue;
            }

            var friendshipSessionUnit = friendMap.GetValueOrDefault(item.SenderSessionUnit.OwnerId);

            if (friendshipSessionUnit != null)
            {
                item.SenderSessionUnit.Friendship = SessionUnitFriendshipMapper.Map(friendshipSessionUnit);
            }
        }
    }

    /// <summary>
    /// 消息 - 总数量
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    public async Task<long> GetTotalCountAsync(MessageGetListInput input)
    {
        var sessionUnitId = input.SessionUnitId;
        var entity = await GetAndCheckPolicyAsync(GetListPolicyName, sessionUnitId);
        var query = await CreateQueryableAsync(entity, input);
        return query.Count();
    }

    /// <summary>
    /// 获取消息列表
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [HttpGet]
    [UnitOfWork(true, IsolationLevel.ReadUncommitted)]
    public async Task<PagedResultDto<MessageOwnerDto>> GetListAsync(MessageGetListInput input)
    {
        var sessionUnitId = input.SessionUnitId;

        var entity = await GetAndCheckPolicyAsync(GetListPolicyName, sessionUnitId);

        //Assert.NotNull(entity.Session, "session is null");

        var followingIdList = await FollowManager.GetFollowingIdListAsync(sessionUnitId);

        var query = await CreateQueryableAsync(entity, input);

        var result = await GetPagedListAsync<Message, MessageOwnerDto>(query, input,
            x => x.OrderByDescending(x => x.Id));

        await FillStatisticsAsync(sessionUnitId, result);

        await FillFriendshipAsync(entity.OwnerId, result);

        return result;
    }

    /// <summary>
    /// 消息列表
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    /// <summary>
    /// 跨会话/单会话统一附件与媒体检索
    /// </summary>
    [HttpGet]
    [UnitOfWork(true, IsolationLevel.ReadUncommitted)]
    public async Task<PagedResultDto<MessageOwnerDto>> GetAttachmentListAsync(AttachmentGetListInput input)
    {
        if (input.SessionUnitId.HasValue)
        {
            await GetAndCheckPolicyAsync(GetListPolicyName, input.SessionUnitId.Value);
        }

        var currentUserId = CurrentUser.GetId();
        var unitQueryable = (await SessionUnitRepository.GetQueryableAsync())
            .Where(u => u.Owner.AppUserId == currentUserId && !u.Setting.IsKilled && u.SessionId.HasValue)
            .WhereIf(input.OwnerId.HasValue, u => u.OwnerId == input.OwnerId.Value)
            .WhereIf(input.SessionUnitId.HasValue, u => u.Id == input.SessionUnitId.Value)
            .WhereIf(input.SessionId.HasValue, u => u.SessionId == input.SessionId.Value);

        var units = await AsyncExecuter.ToListAsync(
            unitQueryable.Select(u => new
            {
                u.Id,
                u.OwnerId,
                SessionId = u.SessionId!.Value,
                u.Setting.HistoryFristTime,
                u.Setting.HistoryLastTime,
                u.Setting.ClearTime,
            }));

        if (units.Count == 0)
        {
            return new PagedResultDto<MessageOwnerDto>(0, []);
        }

        var sessionIds = units.Select(u => u.SessionId).Distinct().ToList();
        var unitIds = units.Select(u => u.Id).ToList();

        var types = input.MessageTypes != null && input.MessageTypes.Count > 0
            ? input.MessageTypes
            : [MessageTypes.Image, MessageTypes.Video, MessageTypes.Sound, MessageTypes.File, MessageTypes.Link];

        var normalizedExts = input.Extensions?
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim().TrimStart('.').ToLower())
            .Distinct()
            .ToList();

        var query = (await Repository.GetQueryableAsync())
            .Where(x => x.SessionId.HasValue && sessionIds.Contains(x.SessionId.Value))
            .Where(x => !x.IsDeleted)
            .Where(x => types.Contains(x.MessageType))
            .Where(x => !x.DeletedList.Any(d => unitIds.Contains(d.SessionUnitId) && d.MessageId == x.Id))
            .WhereIf(input.StartTime.HasValue, x => x.CreationTime >= input.StartTime)
            .WhereIf(input.EndTime.HasValue, x => x.CreationTime < input.EndTime)
            .WhereIf(input.SenderId.HasValue, x => x.SenderId == input.SenderId)
            .WhereIf(input.MinSize.HasValue, x => x.Size >= input.MinSize)
            .WhereIf(input.MaxSize.HasValue, x => x.Size < input.MaxSize)
            .WhereIf(!input.Keyword.IsNullOrWhiteSpace(), x =>
                x.TextContentList.Any(d => d.Text.Contains(input.Keyword)) ||
                x.FileContentList.Any(f => f.FileName.Contains(input.Keyword)) ||
                x.ImageContentList.Any(i => i.FileName.Contains(input.Keyword)) ||
                x.VideoContentList.Any(v => v.FileName.Contains(input.Keyword)) ||
                x.SoundContentList.Any(s => s.FileName.Contains(input.Keyword)))
            .WhereIf(normalizedExts != null && normalizedExts.Count > 0, x =>
                x.FileContentList.Any(f => normalizedExts.Contains(f.Suffix.ToLower())) ||
                x.ImageContentList.Any(i => normalizedExts.Contains(i.Suffix.ToLower())) ||
                x.VideoContentList.Any(v => normalizedExts.Contains(v.Suffix.ToLower())) ||
                x.SoundContentList.Any(s => normalizedExts.Contains(s.Suffix.ToLower())));

        if (units.Count == 1)
        {
            var single = units[0];
            query = query
                .WhereIf(single.HistoryFristTime.HasValue, x => x.CreationTime >= single.HistoryFristTime)
                .WhereIf(single.HistoryLastTime.HasValue, x => x.CreationTime < single.HistoryLastTime)
                .WhereIf(single.ClearTime.HasValue, x => x.CreationTime > single.ClearTime);
        }

        if (string.IsNullOrWhiteSpace(input.Sorting))
        {
            input.Sorting = $"{nameof(Message.Id)} desc";
        }

        var result = await GetPagedListAsync<Message, MessageOwnerDto>(query, input);

        if (units.Count == 1)
        {
            await FillStatisticsAsync(units[0].Id, result);
            await FillFriendshipAsync(units[0].OwnerId, result);
        }

        return result;
    }

    public async Task<ExtraPagedResultDto<MessageOwnerDto>> GetListFastAsync(MessageFastGetListInput input)
    {
        var sessionUnitId = input.SessionUnitId;

        var entity = await GetAndCheckPolicyAsync(GetListPolicyName, sessionUnitId);

        var query = await CreateQueryableAsync(entity, input);

        var idQueryable = query.Select(x => x.Id);

        var pageSize = input.MaxResultCount;

        var skip = input.SkipCount;

        var ids = await idQueryable
            .OrderByDescending(x => x)
            .Skip(skip)
            // 多取一条
            .Take(pageSize + 1)
            .ToListAsync();

        var hasMore = ids.Count > pageSize;

        long? nextCursorId = null;

        if (hasMore)
        {
            nextCursorId = ids.Last();
            ids.RemoveAt(ids.Count - 1);
        }

        var messages = await MessageManager.GetOrAddManyCacheAsync(ids);

        var cacheItems = messages.Select(x => x.Value).ToList();

        var items = await MapToMessagesAsync(input.CompactSenders ? CompactSenderSources(cacheItems) : cacheItems);

        // 不统计真实数量，防止全表扫描
        var totalCount = input.IsRealTotalCount == true
            ? idQueryable.Count()
            : skip + ids.Count + (hasMore ? 1 : 0);

        var tempResult = new PagedResultDto<MessageOwnerDto>(totalCount, items);
        await FillStatisticsAsync(sessionUnitId, tempResult);
        await FillFriendshipAsync(entity.OwnerId, tempResult);

        object extra = input.CompactSenders
            ? new
            {
                NextCursorId = nextCursorId,
                Senders = ExtractCompactOwnerSenders(items)
            }
            : new
            {
                NextCursorId = nextCursorId,
            };

        var result = new ExtraPagedResultDto<MessageOwnerDto>(totalCount, items, extra);
        //await FillSettingsAsync(result);

        return result;
    }

    /// <summary>
    /// 加载到缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="minMessageId"></param>
    /// <param name="max"></param>
    /// <param name="batchSize"></param>
    /// <returns></returns>
    public async Task<int> BuildCacheAsync(Guid sessionId, long? minMessageId, int max = 5000, int batchSize = 1000)
    {
        var result = await MessageManager.BuildAllCacheAsync(sessionId, minMessageId,  max, batchSize);
        return result.Count;
    }

    /// <summary>
    /// 移除消息缓存
    /// </summary>
    /// <param name="sessionId"></param>
    /// <returns></returns>
    public async Task<bool> RemoveCacheAsync(Guid sessionId)
    {
        return await MessageManager.RemoveCacheAsync(sessionId);
    }

    /// <summary>
    /// 最新消息(Redis 优先)
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    public async Task<ExtraPagedResultDto<MessageFastDto>> GetLatestAsync(MessageGetLatestInput input)
    {
        if (input.AfterSeq.HasValue || input.ThroughSeq.HasValue)
        {
            Assert.If((input.AfterSeq ?? 0) < 0, $"参数 {nameof(input.AfterSeq)} 不能小于 0");
            return await GetAuthoritativeSeqWindowAsync(input.SessionUnitId, input.MaxResultCount, input.AfterSeq, null, input.ThroughSeq, descending: false, input.CompactSenders);
        }

        if (input.Authoritative)
        {
            Assert.If(input.MinMessageId < 0, $"参数 {nameof(input.MinMessageId)} 不能小于 0");
            return await GetAuthoritativeWindowAsync(input.SessionUnitId, input.MaxResultCount, input.MinMessageId, null, descending: false, input.CompactSenders);
        }

        Assert.If(input.MinMessageId <= 0, $"参数 {nameof(input.MinMessageId)} 要大于 0");
        var unit = await SessionUnitManager.GetCacheAsync(input.SessionUnitId);
        await CheckPolicyForUserAsync(unit.OwnerId, () => CheckPolicyAsync(GetListPolicyName));

        var pageSize = input.MaxResultCount;

        // 多取一条
        var messageIdList = await MessageManager.GetLatestAsync(unit, input.MinMessageId, pageSize + 1);

        var totalCount = (long)messageIdList.Count;

        var hasMore = messageIdList.Count > pageSize;

        long? nextCursorId = null;

        if (hasMore)
        {
            messageIdList.RemoveAt(messageIdList.Count - 1);
            nextCursorId = messageIdList.LastOrDefault();
            // A lower bound; HasMore and NextCursorId drive pagination without a large-table COUNT.
        }

        var items = input.CompactSenders
            ? await MapCompactMessagesAsync(messageIdList)
            : await MapToMessageFasterAsync(messageIdList);

        object extra = input.CompactSenders
            ? new
            {
                HasMore = hasMore,
                NextCursorId = nextCursorId,
                Senders = ExtractCompactSenders(items)
            }
            : new
            {
                HasMore = hasMore,
                NextCursorId = nextCursorId,
            };

        return new ExtraPagedResultDto<MessageFastDto>(totalCount, items, extra);
    }

    /// <summary>
    /// 历史消息(Redis 优先)
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    public async Task<ExtraPagedResultDto<MessageFastDto>> GetHistoryAsync(MessageGetHistoryInput input)
    {
        if (input.BeforeSeq.HasValue)
        {
            Assert.If(input.BeforeSeq.Value < 0, $"参数 {nameof(input.BeforeSeq)} 不能小于 0");
            return await GetAuthoritativeSeqWindowAsync(input.SessionUnitId, input.MaxResultCount, null, input.BeforeSeq, null, descending: true, input.CompactSenders);
        }

        if (input.Authoritative)
            return await GetAuthoritativeWindowAsync(input.SessionUnitId, input.MaxResultCount, null, input.MaxMessageId, descending: true, input.CompactSenders);

        var unit = await SessionUnitManager.GetCacheAsync(input.SessionUnitId);
        await CheckArticleManagementOrOwnerAsync(unit.OwnerId, () => CheckPolicyAsync(GetListPolicyName));

        var pageSize = input.MaxResultCount;

        // 多取一条
        var messageIdList = await MessageManager.GetHistoryAsync(unit, input.MaxMessageId, pageSize + 1);

        var totalCount = (long)messageIdList.Count;

        var hasMore = messageIdList.Count > pageSize;

        long? nextCursorId = null;

        if (hasMore)
        {
            messageIdList.RemoveAt(messageIdList.Count - 1);
            nextCursorId = messageIdList.LastOrDefault();
            // A lower bound; HasMore and NextCursorId drive pagination without a large-table COUNT.
        }

        var items = input.CompactSenders
            ? await MapCompactMessagesAsync(messageIdList)
            : await MapToMessageFasterAsync(messageIdList);

        object extra = input.CompactSenders
            ? new
            {
                HasMore = hasMore,
                NextCursorId = nextCursorId,
                Senders = ExtractCompactSenders(items)
            }
            : new
            {
                HasMore = hasMore,
                NextCursorId = nextCursorId,
            };

        return new ExtraPagedResultDto<MessageFastDto>(totalCount, items, extra);

    }

    private static Dictionary<string, IczpNet.Chat.SessionUnits.Dtos.SessionUnitSenderDto> ExtractCompactOwnerSenders(IEnumerable<MessageOwnerDto> items)
    {
        var senders = new Dictionary<string, IczpNet.Chat.SessionUnits.Dtos.SessionUnitSenderDto>();
        foreach (var item in items)
        {
            if (item.SenderSessionUnit != null)
            {
                var key = item.SenderSessionUnit.Id.ToString();
                senders.TryAdd(key, item.SenderSessionUnit);
                item.SenderSessionUnit = null;
            }
            if (item.QuoteMessage?.SenderSessionUnit != null)
            {
                var quoteKey = item.QuoteMessage.SenderSessionUnit.Id.ToString();
                senders.TryAdd(quoteKey, item.QuoteMessage.SenderSessionUnit);
                item.QuoteMessage.SenderSessionUnit = null;
            }
        }
        return senders;
    }

    private static Dictionary<string, IczpNet.Chat.SessionUnits.Dtos.SessionUnitMemberSenderDto> ExtractCompactSenders(IEnumerable<MessageFastDto> items)
    {
        var senders = new Dictionary<string, IczpNet.Chat.SessionUnits.Dtos.SessionUnitMemberSenderDto>();
        foreach (var item in items)
        {
            if (item.SenderSessionUnit != null)
            {
                var key = item.SenderSessionUnit.Id.ToString();
                senders.TryAdd(key, item.SenderSessionUnit);
                item.SenderSessionUnit = null;
            }
            if (item.QuoteMessage?.SenderSessionUnit != null)
            {
                var quoteKey = item.QuoteMessage.SenderSessionUnit.Id.ToString();
                senders.TryAdd(quoteKey, item.QuoteMessage.SenderSessionUnit);
                item.QuoteMessage.SenderSessionUnit = null;
            }
        }
        return senders;
    }

    // Keep one snapshot per unit before Mapperly expands nested owner/role data.
    // Prefer message rows over quotes so FillFriendshipAsync sees each main sender.
    private static List<MessageCacheItem> CompactSenderSources(List<MessageCacheItem> rows)
    {
        var seen = new HashSet<Guid>();
        var result = new List<MessageCacheItem>(rows.Count);
        foreach (var row in rows)
        {
            var sender = row.SenderSessionUnit;
            if (sender == null || seen.Add(sender.Id))
            {
                result.Add(row);
                continue;
            }
            result.Add((MessageCacheItem)row.CloneWithoutSender());
        }
        for (var i = 0; i < result.Count; i++)
        {
            var row = result[i];
            var quoted = row.QuoteMessage?.SenderSessionUnit;
            if (quoted == null || (!(row.IsRollbacked || row.RollbackTime.HasValue) && seen.Add(quoted.Id)))
                continue;

            var copy = row.ToSlimRedisCopy();
            copy.SenderSessionUnit = row.SenderSessionUnit;
            result[i] = copy;
        }
        return result;
    }

    private async Task<List<MessageFastDto>> MapCompactMessagesAsync(List<long> ids)
    {
        var messages = await MessageManager.GetOrAddManyCacheAsync(ids);
        return CompactSenderSources(messages.Select(x => x.Value).ToList()).Select(MapToMessage).ToList();
    }

    protected virtual async Task<List<MessageFastDto>> MapToMessageFasterAsync(List<long> messageIdList)
    {
        var messages = await MessageManager.GetOrAddManyCacheAsync(messageIdList);

        var result = messages.Select(x => MapToMessage(x.Value)).ToList();

        //// 引用的消息Id
        //var quoteIdList = messages.Where(x => x.Value.QuoteMessageId.HasValue).Select(x => x.Value.QuoteMessageId.Value).ToList();

        //var quoteMessageIdList = quoteIdList.Distinct().Except(messageIdList);

        //var quoteMessages = await MessageManager.GetOrAddManyCacheAsync(quoteMessageIdList);

        //var allMessages = messages.Concat(quoteMessages).DistinctBy(x => x.Value.Id);

        //var messageMap = allMessages.ToDictionary(x => x.Key.MessageId, x => x.Value);

        //var senderSessionUnitIdList = allMessages.Select(x => x.Value.SenderSessionUnitId).Where(x => x.HasValue).ToList();

        return result;
    }

    protected virtual MessageFastDto MapToMessage(MessageCacheItem cacheItem)
    {
        return ObjectMapper.Map<MessageCacheItem, MessageFastDto>(cacheItem);
    }

    /// <summary>
    /// 获取消息列表
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [HttpGet]
    [UnitOfWork(true, IsolationLevel.ReadUncommitted)]
    public async Task<PagedResultDto<MessageByDateDto>> GetListByDateAsync(MessageGetListByDateInput input)
    {
        var sessionUnitId = input.SessionUnitId;

        var entity = await GetAndCheckPolicyAsync(GetListPolicyName, sessionUnitId);

        //Assert.NotNull(entity.Session, "session is null");

        var query = await CreateQueryableAsync(entity, input);

        var q = query.GroupBy(x => x.CreationTime.Date).Select(x => new MessageByDateDto
        {
            Date = x.Key,
            Count = x.Count(),
            MessageIdList = input.TakeCount.HasValue ? x.Select(d => d.Id).Take(input.TakeCount.Value).ToList() : null,
        }).ToList().AsQueryable();

        var result = await GetPagedListAsync(q, input, q => q.OrderByDescending(x => x.Date));

        return result;
    }


    /// <summary>
    /// 获取一条消息
    /// </summary>
    /// <returns></returns>
    [HttpGet]
    public async Task<MessageOwnerDto> GetItemAsync(MessageGetItemInput input)
    {
        var message = await GetMessageAsync(input);

        return await MapToMessageAsync(message);
    }
    /// <summary>
    /// 
    /// </summary>
    /// <param name="message"></param>
    /// <returns></returns>
    protected virtual async Task<MessageOwnerDto> MapToMessageAsync(Message message)
    {
        await Task.Yield();
        return ObjectMapper.Map<Message, MessageOwnerDto>(message);
    }

    protected virtual async Task<MessageOwnerDto> MapToMessageAsync(MessageCacheItem message)
    {
        await Task.Yield();
        return ObjectMapper.Map<MessageCacheItem, MessageOwnerDto>(message);
    }

    protected virtual async Task<List<MessageOwnerDto>> MapToMessagesAsync(List<MessageCacheItem> messages)
    {
        await Task.Yield();
        // 要改为从缓存取
        return ObjectMapper.Map<List<MessageCacheItem>, List<MessageOwnerDto>>(messages);
    }


    /// <summary>
    /// 获取一条消息
    /// </summary>
    /// <returns></returns>
    protected virtual async Task<Message> GetMessageAsync(MessageGetItemInput input)
    {
        var sessionUnitId = input.SessionUnitId;

        var messageId = input.MessageId;

        var entity = await GetAndCheckPolicyAsync(GetListPolicyName, sessionUnitId);

        //var message = entity.Session.MessageList.FirstOrDefault(x => x.Id == messageId);

        var message = await Repository.FindAsync(input.MessageId);

        Assert.NotNull(message, "消息不存在!");

        Assert.If(message.IsRollbacked, "消息已撤回!");

        Assert.If(!await Repository.CanReadAsync(entity.Id, messageId, includeReferences: true), "Message is not visible.");

        return message;
    }

    protected virtual Task<bool> IsInSameSessionAsync(List<Guid> sessionIdList, long ownerId)
    {
        return SessionUnitRepository.AnyAsync(x => sessionIdList.Contains(x.SessionId.Value) && x.OwnerId == ownerId);
    }

    protected virtual Task<bool> IsInSameSessionAsync(Guid sessionId, long ownerId)
    {
        return SessionUnitRepository.AnyAsync(x => x.SessionId == sessionId && x.OwnerId == ownerId);
    }

    /// <summary>
    /// 获取一条消息(File)
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [HttpGet]
    public async Task<MessageOwnerDto> GetFileAsync(MessageGetItemInput input)
    {
        var message = await GetMessageAsync(input);

        throw new NotImplementedException();

    }
}
