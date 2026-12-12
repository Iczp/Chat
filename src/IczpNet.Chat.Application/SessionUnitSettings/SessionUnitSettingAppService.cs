using IczpNet.AbpCommons;
using IczpNet.Chat.BaseAppServices;
using IczpNet.Chat.ContactTags;
using IczpNet.Chat.Permissions;
using IczpNet.Chat.SessionUnitContactTags;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.SessionUnits.Dtos;
using IczpNet.Chat.SessionUnitSettings.Dtos;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Uow;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.SessionUnitSettings;

/// <summary>
/// 聊天设置
/// </summary>
public class SessionUnitSettingAppService(
    ISessionUnitSettingManager sessionUnitSettingManager,
    ISessionUnitRepository repository,
    IRepository<ContactTag, Guid> contactTagRepository) : ChatAppService, ISessionUnitSettingAppService
{
    protected virtual string SetRenamePolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetRename;
    protected virtual string SetMemberNamePolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetMemberName;
    protected virtual string SetReadedPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetReaded;
    protected virtual string SetToppingPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetTopping;
    protected virtual string SetImmersedPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetImmersed;
    protected virtual string SetIsContactsPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetIsContacts;
    protected virtual string SetIsShowMemberNamePolicyName { get; set; } //= ChatPermissions.SessionUnitSettingPermissions.SetIsShowMemberName;
    protected virtual string SetBackgroundImagePolicyName { get; set; }


    protected virtual string RemoveSessionPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.RemoveSession;
    protected virtual string ClearMessagePolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.ClearMessage;
    protected virtual string DeleteMessagePolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.DeleteMessage;
    protected virtual string SetContactTagsPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetContactTags;
    protected virtual string KillPolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.Kill;
    protected virtual string SetMuteExpireTimePolicyName { get; set; } = ChatPermissions.SessionUnitSettingPermissions.SetMuteExpireTime;
    public ISessionUnitSettingManager SessionUnitSettingManager { get; } = sessionUnitSettingManager;
    protected ISessionUnitRepository Repository { get; } = repository;
    protected IRepository<ContactTag, Guid> ContactTagRepository { get; } = contactTagRepository;

    /// <inheritdoc/>
    protected virtual async Task<SessionUnit> GetEntityAsync([Required] Guid id, bool checkIsKilled = true)
    {
        var entity = await Repository.GetAsync(id);

        Assert.If(checkIsKilled && entity.Setting.IsKilled, "已经删除的会话单元!");

        return entity;
    }

    /// <inheritdoc/>
    protected virtual Task<SessionUnitOwnerDto> MapToDtoAsync(SessionUnit entity)
    {
        return Task.FromResult(ObjectMapper.Map<SessionUnit, SessionUnitOwnerDto>(entity));
    }

    /// <inheritdoc/>
    protected virtual Task<SessionUnitDestinationDto> MapToDestinationDtoAsync(SessionUnit entity)
    {
        return Task.FromResult(ObjectMapper.Map<SessionUnit, SessionUnitDestinationDto>(entity));
    }

    /// <summary>
    /// 设置成员（群内名称，会话内名称）
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="memberName">会话内名称</param>
    /// <returns></returns>
    [HttpPost]
    public async Task<SessionUnitOwnerDto> SetMemberNameAsync([Required] Guid sessionUnitId, string memberName)
    {
        var entity = await GetAndCheckPolicyAsync(SetMemberNamePolicyName, sessionUnitId);

        await SessionUnitSettingManager.SetMemberNameAsync(sessionUnitId, memberName);

        return await MapToDtoAsync(entity);
    }

    /// <summary>
    /// 备注名称
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="rename">名称</param>
    /// <returns></returns>
    [HttpPost]
    public async Task<SessionUnitOwnerDto> SetRenameAsync([Required] Guid sessionUnitId, string rename)
    {
        var entity = await GetAndCheckPolicyAsync(SetRenamePolicyName, sessionUnitId);

        await SessionUnitSettingManager.SetRenameAsync(sessionUnitId, rename);

        return await MapToDtoAsync(entity);
    }

    /// <summary>
    /// 设置置顶
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isTopping">是否置顶</param>
    /// <returns></returns>
    [HttpPost]
    public virtual async Task<SessionUnitOwnerDto> SetToppingAsync([Required] Guid sessionUnitId, bool isTopping)
    {
        var entity = await GetAndCheckPolicyAsync(SetToppingPolicyName, sessionUnitId);

        await SessionUnitManager.SetPinningAsync(entity, isTopping);

        return await MapToDtoAsync(entity);
    }

    /// <summary>
    /// 设置已读消息Id
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isForce">是否强制</param>
    /// <param name="messageId">消息Id</param>
    /// <returns></returns>
    [HttpPost]
    [Obsolete("Move to SetReadMessageIdAsync")]
    public virtual async Task<SessionUnitOwnerDto> SetReadedMessageIdAsync([Required] Guid sessionUnitId, bool isForce = false, long? messageId = null)
    {
        return await SetReadAsync(sessionUnitId, isForce, messageId);
    }

    /// <summary>
    /// 设置已读消息Id
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isForce">是否强制</param>
    /// <param name="messageId">消息Id</param>
    /// <returns></returns>
    [HttpPost]
    public virtual async Task<SessionUnitOwnerDto> SetReadAsync([Required] Guid sessionUnitId, bool isForce = false, long? messageId = null)
    {
        var token = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.Threading.ICancellationTokenProvider>().Token;
        // Dispose the failed transaction before backing off and reading a fresh version.
        for (var attempt = 1; ; attempt++)
        {
            if (attempt > 1)
                await Task.Delay(Random.Shared.Next(5, 20) * (attempt - 1), token);

            using var work = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            SessionUnitOwnerDto result;
            try
            {
                var entity = await GetAndCheckPolicyAsync(SetReadedPolicyName, sessionUnitId);
                await Repository.LockForReadReceiptAsync(sessionUnitId, token);
                var unit = await SessionUnitManager.SetReadMessageIdAsync(entity, isForce, messageId);
                result = await MapToDtoAsync(unit);
                await work.SaveChangesAsync(token);
            }
            catch (Exception ex) when (attempt < 4 && (ex is AbpDbConcurrencyException || Repository.IsDeadlock(ex)))
            {
                continue;
            }

            // A completed transaction or a failing post-commit callback must never be replayed.
            await work.CompleteAsync(token);
            return result;
        }
    }

    /// <summary>
    /// 设置为静默模式（免打扰）
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isImmersed">免打扰</param>
    /// <returns></returns>
    [HttpPost]
    public async Task<SessionUnitOwnerDto> SetImmersedAsync([Required] Guid sessionUnitId, bool isImmersed)
    {
        var entity = await GetAndCheckPolicyAsync(SetImmersedPolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.SetImmersedAsync(sessionUnitId, isImmersed);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 保存到通讯录
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isContacts">是否保存到通讯录</param>
    [HttpPost]
    public async Task<SessionUnitOwnerDto> SetIsContactsAsync([Required] Guid sessionUnitId, bool isContacts)
    {
        var entity = await GetAndCheckPolicyAsync(SetIsContactsPolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.SetIsContactsAsync(sessionUnitId, isContacts);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 是否显示成员名称
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="isShowMemberName">是否显示成员名称</param>
    [HttpPost]
    public async Task<SessionUnitOwnerDto> SetIsShowMemberNameAsync([Required] Guid sessionUnitId, bool isShowMemberName)
    {
        var entity = await GetAndCheckPolicyAsync(SetIsShowMemberNamePolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.SetIsShowMemberNameAsync(sessionUnitId, isShowMemberName);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 设置聊天背景图片
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="backgroundImage">背景图片地址，为 null 时清除背景图片</param>
    /// <returns></returns>
    [RemoteService(false)]
    public async Task<SessionUnitOwnerDto> SetBackgroundImageAsync(
        [Required] Guid sessionUnitId,
        [StringLength(500)] string backgroundImage)
    {
        var entity = await GetAndCheckPolicyAsync(SetBackgroundImagePolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.SetBackgroundImageAsync(sessionUnitId, backgroundImage);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <inheritdoc />
    [RemoteService(false)]
    public async Task<SessionUnitOwnerDto> ClearBackgroundImageAsync([Required] Guid sessionUnitId)
    {
        var entity = await GetAndCheckPolicyAsync(SetBackgroundImagePolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.SetBackgroundImageAsync(sessionUnitId, null);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <inheritdoc />
    [RemoteService(false)]
    public async Task CheckSetBackgroundImageAsync(Guid sessionUnitId)
    {
        await GetAndCheckPolicyAsync(SetBackgroundImagePolicyName, sessionUnitId);
    }

    /// <summary>
    /// 移除会话
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <returns></returns>
    [HttpPost]
    public virtual async Task<SessionUnitOwnerDto> RemoveAsync([Required] Guid sessionUnitId)
    {
        var entity = await GetAndCheckPolicyAsync(RemoveSessionPolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.RemoveAsync(sessionUnitId);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 退出会话
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <returns></returns>
    [HttpPost]
    public virtual async Task<SessionUnitOwnerDto> ExitAsync([Required] Guid sessionUnitId)
    {
        var entity = await GetAndCheckPolicyAsync(RemoveSessionPolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.RemoveAsync(sessionUnitId);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// <summary>
    /// <summary>
    /// 删除会话 / 踢出成员
    /// </summary>
    /// <param name="sessionUnitId">目标会话单元Id</param>
    /// <param name="killerSessionUnitId">操作人会话单元Id</param>
    /// <returns></returns>
    [HttpPost]
    public virtual async Task<SessionUnitOwnerDto> KillAsync([Required] Guid sessionUnitId, Guid? killerSessionUnitId = null)
    {
        SessionUnit entity;
        if (killerSessionUnitId.HasValue && killerSessionUnitId.Value != Guid.Empty)
        {
            var killer = await GetAndCheckPolicyAsync(KillPolicyName, killerSessionUnitId.Value);
            entity = await GetEntityAsync(sessionUnitId);
            Assert.If(killer.SessionId != entity.SessionId, "操作成员身份不属于目标群会话");
        }
        else
        {
            entity = await GetAndCheckPolicyAsync(KillPolicyName, sessionUnitId);
        }

        var sessionUnitSetting = await SessionUnitSettingManager.KillAsync(sessionUnitId, killerId: killerSessionUnitId);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 清空消息
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <returns></returns>
    [HttpPost]
    [Volo.Abp.Uow.UnitOfWork(isTransactional: true)]
    public virtual async Task<SessionUnitOwnerDto> ClearMessageAsync([Required] Guid sessionUnitId)
    {
        var entity = await GetAndCheckPolicyAsync(ClearMessagePolicyName, sessionUnitId);

        var sessionUnitSetting = await SessionUnitSettingManager.ClearMessageAsync(sessionUnitId);

        var result = await MapToDtoAsync(entity);

        result.Setting = ObjectMapper.Map<SessionUnitSetting, SessionUnitSettingDto>(sessionUnitSetting);

        return result;
    }

    /// <summary>
    /// 删除消息
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="messageId">消息Id</param>
    /// <returns></returns>
    [HttpPost]
    [Volo.Abp.Uow.UnitOfWork(isTransactional: true)]
    public virtual async Task DeleteMessageAsync([Required] Guid sessionUnitId, long messageId)
    {
        var entity = await GetAndCheckPolicyAsync(DeleteMessagePolicyName, sessionUnitId);

        var deviceId = await LazyServiceProvider.LazyGetRequiredService<IDeviceContext>().GetDeviceIdAsync();
        await SessionUnitSettingManager.DeleteMessageAsync(entity.Id, messageId, deviceId);
    }

    /// <summary>
    /// 设置联系人标签
    /// </summary>
    /// <param name="sessionUnitId">会话单元Id</param>
    /// <param name="contactTagIdList">联系人标签Id</param>
    /// <returns></returns>
    [HttpPost]
    public async Task SetContactTagsAsync([Required] Guid sessionUnitId, List<Guid> contactTagIdList)
    {
        var entity = await GetAndCheckPolicyAsync(SetContactTagsPolicyName, sessionUnitId);

        var contactTags = (await ContactTagRepository.GetQueryableAsync())
            .Where(x => x.OwnerId == entity.OwnerId)
            .Where(x => contactTagIdList.Contains(x.Id))
            .ToList();

        entity.SessionUnitContactTagList?.Clear();

        entity.SessionUnitContactTagList = contactTags.Select(x => new SessionUnitContactTag(entity, x)).ToList();
    }

    /// <summary>
    /// 禁言过期时间，为空则不禁言
    /// </summary>
    /// <param name="muterSessionUnitId">被设置的会话单元Id</param>
    /// <param name="setterSessionUnitId">设置者会话单元Id</param>
    /// <param name="seconds">禁言(秒)，为0则取消禁言</param>
    /// <returns>禁言过期时间</returns>
    public async Task<DateTime?> SetMuteExpireTimeAsync([Required] Guid muterSessionUnitId, [Required] Guid setterSessionUnitId, int seconds)
    {
        var setterSessionUnit = await GetEntityAsync(setterSessionUnitId);

        await CheckPolicyAsync(SetMuteExpireTimePolicyName, setterSessionUnit);

        //var muterSessionUnit = await GetEntityAsync(muterSessionUnitId);

        DateTime? muteExpireTime = seconds == 0 ? null : Clock.Now.AddSeconds(seconds);

        return await SessionUnitSettingManager.SetMuteExpireTimeAsync(muterSessionUnitId, muteExpireTime, setterSessionUnit, true);
    }
    /// <summary>
    /// 设置或取消管理员
    /// </summary>
    /// <param name="sessionUnitId">目标会话单元Id</param>
    /// <param name="isAdmin">是否管理员</param>
    /// <param name="setterSessionUnitId">操作人会话单元Id（可选）</param>
    /// <returns>更新后的成员设置</returns>
    [HttpPost("/api/chat/session-unit-setting/set-admin/{sessionUnitId}")]
    public virtual async Task<SessionUnitMemberSettingDto> SetAdminAsync([Required] Guid sessionUnitId, bool isAdmin, Guid? setterSessionUnitId = null)
    {
        var target = await GetEntityAsync(sessionUnitId);
        SessionUnit setter = null;
        if (setterSessionUnitId.HasValue)
        {
            setter = await GetEntityAsync(setterSessionUnitId.Value);
            if (CurrentUser.Id.HasValue)
            {
                var ownedIds = await ChatObjectManager.GetIdListByUserIdAsync(CurrentUser.Id.Value);
                Assert.If(!ownedIds.Contains(setter.OwnerId), "无权使用此身份操作。");
            }
        }
        else if (CurrentUser.Id.HasValue)
        {
            var ownedIds = await ChatObjectManager.GetIdListByUserIdAsync(CurrentUser.Id.Value);
            var candidates = await Repository.GetListAsync(x => x.SessionId == target.SessionId && ownedIds.Contains(x.OwnerId) && x.Setting.IsEnabled && !x.Setting.IsKilled);
            setter = candidates.FirstOrDefault(x => x.Setting.IsCreator) ?? candidates.FirstOrDefault();
        }

        if (setter == null || !setter.Setting.IsCreator)
        {
            throw new UserFriendlyException("仅群主有权设置或取消管理员。");
        }

        var setting = await SessionUnitSettingManager.SetAdminAsync(sessionUnitId, isAdmin, setter, isSendMessage: true);
        var dto = ObjectMapper.Map<SessionUnitSettingCacheItem, SessionUnitMemberSettingDto>(
            await SessionUnitSettingManager.GetOrAddCacheAsync(sessionUnitId));
        dto.IsAdmin = isAdmin;
        return dto;
    }
}