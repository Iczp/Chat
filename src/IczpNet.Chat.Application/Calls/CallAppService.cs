using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Blobs;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.SessionUnits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.Users;

namespace IczpNet.Chat.Calls;

[Authorize]
public class CallAppService(CallSessionManager callSessionManager, CallRecordingManager recordingManager) : ApplicationService, ICallAppService
{
    private CancellationToken RequestCancellationToken =>
        LazyServiceProvider.LazyGetService<IHttpContextAccessor>()?.HttpContext?.RequestAborted ?? default;

    public async Task<CallRecordingConsentDto> SetRecordingConsentAsync(CallRecordingConsentInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        var cancellationToken = RequestCancellationToken;
        var decision = await recordingManager.SetConsentAsync(input.CallId, input.RoomEpoch, input.SessionUnitId,
            deviceId, deviceSessionId, input.RequestId, input.NoticeVersion, input.Decision, cancellationToken);
        var recording = await recordingManager.FindAsync(input.CallId, input.RoomEpoch, cancellationToken);
        return new((int)decision, (int?)recording?.Status);
    }

    public async Task<List<CallRecordingDto>> GetRecordingsAsync(Guid sessionUnitId, Guid[] callIds)
    {
        var (userId, _, _) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(sessionUnitId, userId);
        var recordings = await recordingManager.GetForParticipantAsync(sessionUnitId, callIds, RequestCancellationToken);
        return recordings.Select(r => new CallRecordingDto(r.Id, r.CallId, r.RoomEpoch, (int)r.Mode,
            (int)r.Status, r.DurationMilliseconds, r.ExpiresAtUtc)).ToList();
    }

    public async Task<CallRecordingPlaybackDto> GetRecordingPlaybackAsync(Guid recordingId, Guid sessionUnitId)
    {
        var (userId, _, _) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(sessionUnitId, userId);
        var playback = await recordingManager.GetPlaybackAsync(recordingId, sessionUnitId, userId, RequestCancellationToken);
        var context = LazyServiceProvider.LazyGetService<IHttpContextAccessor>()?.HttpContext;
        if (context != null)
            context.Response.Headers.CacheControl = "private, no-store";
        return new(playback.Url, playback.ExpiresAtUtc);
    }

    public async Task<CallRecordingShareAccessDto> GetShareAccessAsync(CallRecordingShareAccessInput input)
    {
        var (userId, _, _) = ResolveAuthenticatedDevice();
        if (input == null) throw new AbpAuthorizationException();
        var row = await recordingManager.AuthorizeSharedContentAsync(input.ShareId, input.SessionUnitId, userId, RequestCancellationToken);
        return new((int)row.Mode);
    }
    private (Guid userId, string deviceId, string deviceSessionId) ResolveAuthenticatedDevice()
    {
        if (!CurrentUser.IsAuthenticated || !CurrentUser.Id.HasValue)
            throw new AbpAuthorizationException("User is not authenticated.");

        var deviceId = CurrentUser.FindClaimValue("device_id");
        var deviceSessionId = CurrentUser.FindClaimValue("device_session_id") ?? deviceId;
        if (string.IsNullOrWhiteSpace(deviceId))
            throw new BusinessException(CallErrorCodes.DeviceNotAuthorized);

        return (CurrentUser.Id.Value, deviceId, deviceSessionId);
    }

    private async Task<SessionUnitCacheItem> EnsureSessionUnitOwnershipAsync(Guid sessionUnitId, Guid userId)
    {
        var sessionUnitManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>();
        var unit = await sessionUnitManager.GetCacheAsync(sessionUnitId)
            ?? throw new BusinessException(CallErrorCodes.NotSessionMember);

        var chatObjectManager = LazyServiceProvider.LazyGetRequiredService<IChatObjectManager>();
        var ownerIds = await chatObjectManager.GetIdListByUserIdAsync(userId);
        if (!ownerIds.Contains(unit.OwnerId))
            throw new BusinessException(CallErrorCodes.NotSessionMember);

        return unit;
    }

    public Task<int> CleanupStaleBusyAsync()
    {
        return callSessionManager.CleanupStaleBusyAsync();
    }

    public async Task<CallJoinResultDto> InviteAsync(CallInviteInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        var unit = await EnsureSessionUnitOwnershipAsync(input.SenderSessionUnitId, userId);
        try
        {
            return await callSessionManager.InviteAsync(input, unit.OwnerId, deviceId, deviceSessionId);
        }
        catch (Exception exception) when (
            BlobDbExceptionHelper.IsUniqueConstraintViolation(exception) &&
            exception.GetBaseException().Message.Contains("UX_Chat_CallParticipant_ActiveOwner", StringComparison.Ordinal))
        {
            throw new BusinessException(CallErrorCodes.AlreadyBusy, innerException: exception);
        }
    }

    public async Task<CallJoinResultDto> AcceptAsync(CallAcceptInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        return await callSessionManager.AcceptAsync(input, deviceId, deviceSessionId);
    }

    public async Task<CallJoinResultDto> JoinAsync(CallActionInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        return await callSessionManager.JoinAsync(input, deviceId, deviceSessionId);
    }

    public async Task RejectAsync(CallRejectInput input)
    {
        var (userId, deviceId, _) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        await callSessionManager.RejectAsync(input, deviceId);
    }

    public async Task CancelAsync(CallActionInput input)
    {
        var (userId, deviceId, _) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        await callSessionManager.CancelAsync(input, deviceId);
    }

    public async Task HangupAsync(CallActionInput input)
    {
        var (userId, deviceId, _) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        await callSessionManager.HangupAsync(input, deviceId);
    }

    public async Task<CallHeartbeatResultDto> HeartbeatAsync(CallHeartbeatInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        return await callSessionManager.HeartbeatAsync(input, deviceId, deviceSessionId);
    }

    public async Task<CallJoinResultDto> RefreshTokenAsync(CallHeartbeatInput input)
    {
        var (userId, deviceId, deviceSessionId) = ResolveAuthenticatedDevice();
        await EnsureSessionUnitOwnershipAsync(input.SessionUnitId, userId);
        return await callSessionManager.ReissueJoinResultAsync(input.CallId, input.SessionUnitId, deviceId, deviceSessionId);
    }

    public async Task<ActiveCallSnapshotDto> GetActiveAsync(Guid? sessionId = null)
    {
        var (userId, _, _) = ResolveAuthenticatedDevice();
        return await callSessionManager.GetActiveAsync(userId, sessionId);
    }
}
