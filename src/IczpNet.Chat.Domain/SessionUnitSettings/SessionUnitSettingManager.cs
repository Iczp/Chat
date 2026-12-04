using IczpNet.AbpCommons;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.TextTemplates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Services;
using Volo.Abp.ObjectMapping;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using IczpNet.Chat.Commands;
using IczpNet.Chat.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Uow;
using Volo.Abp.Threading;
using Volo.Abp.EventBus.Distributed;
using IczpNet.Chat.SessionRoles;
using IczpNet.Chat.SessionUnitRoles;
using Volo.Abp.Domain.Repositories;


namespace IczpNet.Chat.SessionUnitSettings;

public class SessionUnitSettingManager(
    IDistributedCache<SessionUnitSettingCacheItem, Guid> sessionUnitSettingCache,
    IObjectMapper objectMapper,
    IMessageSender messageSender,
    ISessionUnitManager sessionUnitManager,
    ISessionUnitCacheManager sessionUnitCacheManager,
    ISessionUnitSettingRepository sessionUnitSettingRepository,
    ISessionUnitRepository sessionUnitRepository,
    IRepository<SessionRole, Guid> sessionRoleRepository,
    IDistributedEventBus distributedEventBus) : DomainService, ISessionUnitSettingManager
{
    public IDistributedCache<SessionUnitSettingCacheItem, Guid> SessionUnitSettingCache { get; } = sessionUnitSettingCache;
    public IObjectMapper ObjectMapper { get; } = objectMapper;
    public IMessageSender MessageSender { get; } = messageSender;
    public ISessionUnitManager SessionUnitManager { get; } = sessionUnitManager;
    public ISessionUnitCacheManager SessionUnitCacheManager { get; } = sessionUnitCacheManager;
    public ISessionUnitSettingRepository SessionUnitSettingRepository { get; } = sessionUnitSettingRepository;
    public ISessionUnitRepository SessionUnitRepository { get; } = sessionUnitRepository;
    public IRepository<SessionRole, Guid> SessionRoleRepository { get; } = sessionRoleRepository;
    public IDistributedEventBus DistributedEventBus { get; } = distributedEventBus;

    protected Task<SessionUnitSetting> GetAsync(Guid sessionUnitId)
    {
        return SessionUnitSettingRepository.GetAsync(x => x.SessionUnitId == sessionUnitId);

    }

    public async IAsyncEnumerable<Guid> BatchSearchAsync(
        string keyword,
        int batchSize = 1000,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var totalStopwatch = Stopwatch.StartNew();
        var totalCount = 0;
        var batchIndex = 0;

        Logger.LogInformation(
            "[BatchSearch] Start | Keyword={Keyword}, BatchSize={BatchSize}",
            keyword, batchSize);

        var baseQuery = (await SessionUnitSettingRepository.GetQueryableAsync())
            .Where(x =>
                x.Rename.Contains(keyword) ||
                x.RenameSpellingAbbreviation.Contains(keyword) ||
                x.RenameSpelling.Contains(keyword))
            .Select(x => new
            {
                x.SessionUnitId,
                x.CreationTime
            });

        DateTime? lastCreationTime = null;
        Guid? lastSessionUnitId = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batchStopwatch = Stopwatch.StartNew();

            var query = baseQuery;

            if (lastCreationTime.HasValue)
            {
                query = query.Where(x =>
                    x.CreationTime > lastCreationTime.Value ||
                    (x.CreationTime == lastCreationTime.Value &&
                     x.SessionUnitId.CompareTo(lastSessionUnitId!.Value) > 0));
            }

            var batch = await query
                .OrderBy(x => x.CreationTime)
                .ThenBy(x => x.SessionUnitId)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            batchStopwatch.Stop();

            if (batch.Count == 0)
            {
                Logger.LogInformation(
                    "[BatchSearch] Completed | Total={Total}, Batches={Batches}, Elapsed={Elapsed}ms",
                    totalCount,
                    batchIndex,
                    totalStopwatch.ElapsedMilliseconds);

                yield break;
            }

            batchIndex++;
            totalCount += batch.Count;

            var last = batch[^1];
            lastCreationTime = last.CreationTime;
            lastSessionUnitId = last.SessionUnitId;

            Logger.LogDebug(
                "[BatchSearch] Batch#{BatchIndex} | Count={Count}, LastTime={LastTime}, Elapsed={Elapsed}ms",
                batchIndex,
                batch.Count,
                lastCreationTime,
                batchStopwatch.ElapsedMilliseconds);

            foreach (var item in batch)
            {
                yield return item.SessionUnitId;
            }

        }
    }

    protected async Task<SessionUnitSetting> SetEntityAsync(Guid sessionUnitId, Action<SessionUnitSetting> action, bool autoSave = true)
    {
        var sessionUnitSetting = await GetAsync(sessionUnitId);

        action?.Invoke(sessionUnitSetting);

        // Update Cache
        var entity = await SessionUnitSettingRepository.UpdateAsync(sessionUnitSetting, autoSave);

        var sessionUnitSettingCacheItem = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingCacheItem>(entity);

        await SessionUnitSettingCache.SetAsync(sessionUnitId, sessionUnitSettingCacheItem);

        return entity;
    }

    public async Task<List<Guid>> SearchRenameIdsAsync(string keyword)
    {
        var searchIds = new List<Guid>();
        await foreach (var id in BatchSearchAsync(keyword, 1000))
        {
            searchIds.Add(id);
        }
        return searchIds;
    }

    /// <inheritdoc />
    [UnitOfWork(isTransactional: true)]
    public virtual async Task<SessionUnitSetting> ClearMessageAsync(Guid sessionUnitId)
    {
        if (!LazyServiceProvider.LazyGetRequiredService<IOptions<MessageOptions>>().Value.ChangeSyncEnabled)
        {
            await SessionUnitManager.SetReadMessageIdAsync(sessionUnitId, false);
            return await SetEntityAsync(sessionUnitId, x => x.ClearMessage(Clock.Now));
        }

        var uow = LazyServiceProvider.LazyGetRequiredService<IUnitOfWorkManager>().Current
            ?? throw new InvalidOperationException("Clearing messages requires a unit of work.");
        var change = await LazyServiceProvider.LazyGetRequiredService<IMessageChangeRepository>()
            .AllocateClearVersionAsync(sessionUnitId, Clock.Now,
                LazyServiceProvider.LazyGetRequiredService<ICancellationTokenProvider>().Token);
        if (change.AlreadyApplied)
            return await GetAsync(sessionUnitId);

        await SessionUnitManager.SetReadMessageIdAsync(sessionUnitId, false);
        var setting = await GetAsync(sessionUnitId);
        setting.ClearMessage(change.ChangedAt, change.Version);
        await uow.SaveChangesAsync();

        NotifyMessageChangeOnCommit(uow, change, sessionUnitId, CommandConsts.MessageCleared, "Clear");

        var unitRepo = LazyServiceProvider.LazyGetRequiredService<ISessionUnitRepository>();
        var unit = await unitRepo.FindAsync(sessionUnitId);
        if (unit != null)
        {
            var disposalManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitDisposalManager>();
            await disposalManager.RecordDisposalAsync(
                ownerId: unit.OwnerId,
                sessionUnitId: unit.Id,
                sessionId: unit.SessionId,
                destinationId: unit.DestinationId,
                disposalType: SessionUnitDisposalType.ClearMessage,
                reason: SessionUnitDisposalReason.UserClearedMessages);
        }

        return setting;
    }

    /// <inheritdoc />
    [UnitOfWork(isTransactional: true)]
    public virtual Task<SessionUnitSetting> DeleteMessageAsync(Guid sessionUnitId, long messageId)
        => DeleteMessageAsync(sessionUnitId, messageId, null);

    /// <inheritdoc />
    [UnitOfWork(isTransactional: true)]
    public virtual async Task<SessionUnitSetting> DeleteMessageAsync(Guid sessionUnitId, long messageId, string deviceId)
    {
        if (!LazyServiceProvider.LazyGetRequiredService<IOptions<MessageOptions>>().Value.ChangeSyncEnabled)
            throw new BusinessException("Chat:MessageChangeSyncDisabled");
        if (messageId <= 0) throw new BusinessException("Chat:MessageUnavailable");
        var repository = LazyServiceProvider.LazyGetRequiredService<IMessageChangeRepository>();
        var token = LazyServiceProvider.LazyGetRequiredService<ICancellationTokenProvider>().Token;
        var change = deviceId == null
            ? await repository.AppendDeleteAsync(sessionUnitId, messageId, Clock.Now, token)
            : await repository.AppendDeleteAsync(sessionUnitId, messageId, Clock.Now, deviceId, token);
        var uow = LazyServiceProvider.LazyGetRequiredService<IUnitOfWorkManager>().Current
            ?? throw new InvalidOperationException("Message deletion requires a unit of work.");
        if (!change.AlreadyApplied)
        {
            var setting = await GetAsync(sessionUnitId);
            setting.InvalidateBadgeProjection();
            NotifyMessageChangeOnCommit(uow, change, sessionUnitId, CommandConsts.MessageDeleted, "Private");
        }
        await uow.SaveChangesAsync();
        return await GetAsync(sessionUnitId);
    }

    private void NotifyMessageChangeOnCommit(IUnitOfWork uow, MessageChangeEntry change, Guid sessionUnitId,
        string command, string changeScope)
    {
        var factory = LazyServiceProvider.LazyGetRequiredService<IServiceScopeFactory>();
        var notification = new SendMessageToClientDistributedEto
        {
            Command = command,
            TargetSessionUnitId = sessionUnitId,
            SessionId = change.SessionId,
            LatestChangeSeq = change.Version.ToString(CultureInfo.InvariantCulture),
            ChangeScope = changeScope,
            HostName = LazyServiceProvider.LazyGetRequiredService<ICurrentHosted>().Name,
            MessageId = change.MessageId,
            Message = new MessageInfo<object>
            {
                Id = change.MessageId, SessionId = change.SessionId,
                SessionSeq = change.SessionSeq, SyncVersion = change.Version
            },
        };
        uow.OnCompleted(async () =>
        {
            using var scope = factory.CreateScope();
            if (command == CommandConsts.MessageCleared)
            {
                await scope.ServiceProvider.GetRequiredService<IDistributedCache<SessionUnitSettingCacheItem, Guid>>()
                    .RemoveAsync(sessionUnitId, considerUow: false);
            }
            await scope.ServiceProvider.GetRequiredService<IDistributedEventBus>()
                .PublishAsync(notification, onUnitOfWorkComplete: false, useOutbox: false);
        });
    }

    /// <inheritdoc />
    public virtual async Task<SessionUnitSetting> KillAsync(Guid sessionUnitId, KillTypes? killType = null, Guid? killerId = null)
    {
        var unitRepo = LazyServiceProvider.LazyGetRequiredService<ISessionUnitRepository>();
        var unitQuery = (await unitRepo.GetQueryableAsync())
            .Include(x => x.Setting)
            .Include(x => x.SessionUnitRoleList).ThenInclude(r => r.SessionRole);
        var targetUnit = await AsyncExecuter.FirstOrDefaultAsync(unitQuery, x => x.Id == sessionUnitId);

        if (killType != KillTypes.OwnerQuit && killType != KillTypes.SystemKill)
        {
            Assert.If(!killerId.HasValue, "缺少操作人身份，禁止移除群成员。");
            var killer = await AsyncExecuter.FirstOrDefaultAsync(unitQuery, x => x.Id == killerId.Value);
            Assert.If(killer == null || killer.Setting == null || !killer.Setting.IsEnabled || killer.Setting.IsKilled, "操作人身份无效。");
            Assert.If(killer.OwnerId == killer.DestinationId, "系统单元无权移除群成员。");
            if (targetUnit != null)
            {
                Assert.If(killer.SessionId != targetUnit.SessionId, "非同一群聊无权操作。");
                Assert.If(targetUnit.Setting?.IsCreator == true, "不能移除群主。");
                if (!killer.Setting.IsCreator)
                {
                    Assert.If(targetUnit.IsAdmin, "管理员不能移除其他管理员。");
                }
            }
        }

        var setting = await SetEntityAsync(sessionUnitId, x => x.Kill(Clock.Now, killType, killerId));
        var unit = targetUnit ?? await unitRepo.FindAsync(sessionUnitId);
        if (unit != null)
        {
            var disposalReason = killType switch
            {
                KillTypes.OwnerQuit => SessionUnitDisposalReason.MemberQuit,
                KillTypes.SystemKill => SessionUnitDisposalReason.RoomDisbanded,
                _ => SessionUnitDisposalReason.ManagerKicked
            };
            var disposalManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitDisposalManager>();
            await disposalManager.RecordDisposalAsync(
                ownerId: unit.OwnerId,
                sessionUnitId: unit.Id,
                sessionId: unit.SessionId,
                destinationId: unit.DestinationId,
                disposalType: SessionUnitDisposalType.Remove,
                reason: disposalReason);

            if (unit.SessionId.HasValue)
            {
                var cacheManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitCacheManager>();
                var cacheItem = ObjectMapper.Map<SessionUnit, SessionUnitCacheItem>(unit);
                await cacheManager.RemoveNewUnitsAsync([cacheItem]);
            }
        }
        return setting;
    }

    /// <inheritdoc />
    public virtual async Task<SessionUnitSetting> RemoveAsync(Guid sessionUnitId)
    {
        var setting = await SetEntityAsync(sessionUnitId, x => x.Remove(Clock.Now));
        var unitRepo = LazyServiceProvider.LazyGetRequiredService<ISessionUnitRepository>();
        var unit = await unitRepo.FindAsync(sessionUnitId);
        if (unit != null)
        {
            var disposalManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitDisposalManager>();
            await disposalManager.RecordDisposalAsync(
                ownerId: unit.OwnerId,
                sessionUnitId: unit.Id,
                sessionId: unit.SessionId,
                destinationId: unit.DestinationId,
                disposalType: SessionUnitDisposalType.Hide,
                reason: SessionUnitDisposalReason.UserHiddenSession);
        }
        return setting;
    }

    /// <inheritdoc />
    public virtual async Task<SessionUnitSetting> SetImmersedAsync(Guid sessionUnitId, bool isImmersed)
    {
        var setting = await SetEntityAsync(sessionUnitId, x =>
        {
            Assert.If(x.Session?.IsEnableSetImmersed == false, "Session is disable to set immersed.");
            x.SetImmersed(isImmersed);
        });
        // change total stat for Immersed
        await SessionUnitCacheManager.ChangeImmersedAsync(sessionUnitId, isImmersed);
        return setting;
    }

    /// <inheritdoc />
    public virtual Task<SessionUnitSetting> SetIsContactsAsync(Guid sessionUnitId, bool isContacts)
    {
        return SetEntityAsync(sessionUnitId, x => x.SetIsContacts(isContacts));
    }

    /// <inheritdoc />
    public virtual Task<SessionUnitSetting> SetIsShowMemberNameAsync(Guid sessionUnitId, bool isShowMemberName)
    {
        return SetEntityAsync(sessionUnitId, x => x.SetIsShowMemberName(isShowMemberName));
    }

    /// <inheritdoc />
    public virtual Task<SessionUnitSetting> SetBackgroundImageAsync(Guid sessionUnitId, string backgroundImage)
    {
        return SetEntityAsync(sessionUnitId, x => x.SetBackgroundImage(backgroundImage));
    }

    /// <inheritdoc />
    public virtual Task<SessionUnitSetting> SetMemberNameAsync(Guid sessionUnitId, string memberName)
    {
        return SetEntityAsync(sessionUnitId, x => x.SetMemberName(memberName));
    }

    /// <inheritdoc />
    public virtual Task<SessionUnitSetting> SetRenameAsync(Guid sessionUnitId, string rename)
    {
        return SetEntityAsync(sessionUnitId, x => x.SetRename(rename));
    }

    /// <inheritdoc />
    public virtual async Task<DateTime?> SetMuteExpireTimeAsync(Guid muterSessionUnitId, DateTime? muteExpireTime, SessionUnit setterSessionUnit, bool isSendMessage)
    {
        var unitQuery = (await SessionUnitRepository.GetQueryableAsync())
            .Include(x => x.Setting)
            .Include(x => x.SessionUnitRoleList).ThenInclude(r => r.SessionRole);
        var muterSessionUnit = await AsyncExecuter.FirstOrDefaultAsync(unitQuery, x => x.Id == muterSessionUnitId);
        var setting = muterSessionUnit?.Setting ?? await GetAsync(muterSessionUnitId);
        muterSessionUnit ??= setting.SessionUnit;

        Assert.If(setting.IsCreator, $"Creator can't be mute.");
        Assert.If((muterSessionUnit?.IsAdmin == true) && (setterSessionUnit == null || !setterSessionUnit.Setting.IsCreator), "管理员不能禁言其他管理员。");

        var allowList = new List<ChatObjectTypeEnums?> { ChatObjectTypeEnums.Room, ChatObjectTypeEnums.Square, ChatObjectTypeEnums.Official, ChatObjectTypeEnums.Subscription, };

        Assert.If(!allowList.Contains(muterSessionUnit.DestinationObjectType), $"DestinationObjectType '{muterSessionUnit.DestinationObjectType}' can't be mute.");

        await SetEntityAsync(muterSessionUnitId, x => x.SetMuteExpireTime(muteExpireTime));

        if (!isSendMessage)
        {
            return muteExpireTime;
        }

        if (setterSessionUnit == null)
        {
            Logger.LogWarning($"SetMuteExpireTime send message fial,SessionUnitId={muterSessionUnit.Id}");
            return muteExpireTime;
        }

        var timeSpan = muteExpireTime - Clock.Now;

        var isMuted = timeSpan.HasValue && timeSpan.Value.Milliseconds > 0;

        //sendMessage
        var unit = await SessionUnitManager.MapToCacheAsync(setterSessionUnit);
        await MessageSender.SendCmdAsync(unit, new MessageInput<CmdContentInfo>()
        {
            Content = new CmdContentInfo()
            {
                Text = new TextTemplate(isMuted ? "'{muteObject}' 被禁言 {Minutes} 分钟" : "'{muteObject}' 被取消禁言")
                        .WithData("muteObject", new SessionUnitTextTemplate(muterSessionUnit))
                        .WithData("minutes", timeSpan?.Minutes)
                        .ToString(),
            }
        });

        return muteExpireTime;
    }

    [UnitOfWork(isTransactional: true)]
    public virtual async Task<SessionUnitSetting> SetAdminAsync(Guid sessionUnitId, bool isAdmin, SessionUnit setterSessionUnit, bool isSendMessage = true)
    {
        var setting = await GetAsync(sessionUnitId);
        var targetSessionUnit = setting.SessionUnit ?? await SessionUnitRepository.GetAsync(sessionUnitId);

        Assert.If(setting.IsCreator, "群主不能被设为管理员。");
        Assert.If(setting.IsKilled, "已退出群聊的成员不能被设为管理员。");

        if (setterSessionUnit != null)
        {
            Assert.If(!setterSessionUnit.Setting.IsCreator, "仅群主有权设置或取消管理员。");
            Assert.If(setterSessionUnit.SessionId != targetSessionUnit.SessionId, "非本群群主无权操作。");
        }

        var sessionId = targetSessionUnit.SessionId.Value;

        // 1. 管理 SessionRole 与 SessionUnitRole
        var roles = await SessionRoleRepository.GetListAsync(x => x.SessionId == sessionId);
        var adminRole = roles.FirstOrDefault(x => x.Name == "管理员" || x.Name == "Admin");
        if (adminRole == null && isAdmin)
        {
            adminRole = new SessionRole(GuidGenerator.Create(), sessionId, "管理员");
            await SessionRoleRepository.InsertAsync(adminRole, autoSave: true);
        }

        if (adminRole != null)
        {
            if (isAdmin)
            {
                if (!targetSessionUnit.SessionUnitRoleList.Any(x => x.SessionRoleId == adminRole.Id))
                {
                    targetSessionUnit.SessionUnitRoleList.Add(new SessionUnitRole(adminRole, targetSessionUnit));
                }
            }
            else
            {
                var roleItem = targetSessionUnit.SessionUnitRoleList.FirstOrDefault(x => x.SessionRoleId == adminRole.Id);
                if (roleItem != null)
                {
                    targetSessionUnit.SessionUnitRoleList.Remove(roleItem);
                }
            }
        }

        // 2. 更新 SessionUnit.Ticks (使当事人重连后增量补全自身数据)
        targetSessionUnit.SetTicks(Clock.Now.Ticks);
        await SessionUnitRepository.UpdateAsync(targetSessionUnit, autoSave: true);

        // 3. 更新 Setting 实体与缓存
        setting.SetIsAdmin(isAdmin);
        var entity = await SessionUnitSettingRepository.UpdateAsync(setting, autoSave: true);
        var settingCacheItem = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingCacheItem>(entity);
        settingCacheItem.IsAdmin = isAdmin;
        await SessionUnitSettingCache.SetAsync(sessionUnitId, settingCacheItem);

        // 4. 更新 Redis 缓存快照与 ZSet 排序分值
        await SessionUnitCacheManager.UpdateUnitAdminAsync(sessionUnitId, isAdmin);

        // 5. 广播 SignalR 事件向群在线成员同步
        var newScore = MemberScore.Create(setting.IsCreator, isAdmin, targetSessionUnit.CreationTime);
        await DistributedEventBus.PublishAsync(new SessionUnitMemberUpdatedDistributedEto
        {
            SessionId = sessionId,
            SessionUnitId = sessionUnitId,
            MemberChatObjectId = targetSessionUnit.OwnerId,
            IsAdmin = isAdmin,
            IsCreator = setting.IsCreator,
            Score = newScore.Value,
            MemberName = setting.MemberName ?? targetSessionUnit.Owner?.Name,
            CreationTime = targetSessionUnit.CreationTime,
        });

        // 6. 发送群内审计系统消息 (离线成员拉取消息流时补偿)
        if (isSendMessage && setterSessionUnit != null)
        {
            var unit = await SessionUnitManager.MapToCacheAsync(setterSessionUnit);
            await MessageSender.SendCmdAsync(unit, new MessageInput<CmdContentInfo>()
            {
                Content = new CmdContentInfo()
                {
                    Text = new TextTemplate(isAdmin ? "'{targetObject}' 被设为管理员" : "'{targetObject}' 被取消管理员")
                            .WithData("targetObject", new SessionUnitTextTemplate(targetSessionUnit))
                            .ToString(),
                }
            });
        }

        return entity;
    }

    public virtual async Task<List<SessionUnitSetting>> GetManyAsync(List<Guid> unitIdList)
    {
        return await SessionUnitSettingRepository.GetListAsync(x => unitIdList.Contains(x.SessionUnitId));
    }

    public virtual async Task<SessionUnitSettingCacheItem> GetOrAddCacheAsync(Guid unitId)
    {
        return await SessionUnitSettingCache.GetOrAddAsync(
            unitId,
            async () =>
            {
                var entity = await GetAsync(unitId);
                var result = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingCacheItem>(entity);
                return result;
            });
    }

    public virtual async Task<KeyValuePair<Guid, SessionUnitSettingCacheItem>[]> GetOrAddManyCacheAsync(List<Guid> unitIdList)
    {
        return await SessionUnitSettingCache.GetOrAddManyAsync(
            unitIdList,
            async (keys) =>
            {
                // 查询所有存在的数据
                var entities = await GetManyAsync(keys.ToList());

                // 生成字典方便查找
                var dict = entities.ToDictionary(
                    x => x.SessionUnitId,
                    x => ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingCacheItem>(x)
                );

                // ⚠️ 必须给每一个 key 返回一个 KeyValuePair
                // ⚠️ 顺序必须与 keys 完全一致
                var result = new List<KeyValuePair<Guid, SessionUnitSettingCacheItem>>();

                foreach (var id in keys)
                {
                    dict.TryGetValue(id, out var cacheItem);
                    result.Add(new KeyValuePair<Guid, SessionUnitSettingCacheItem>(id, cacheItem));
                }

                return result;
            });
    }
}
