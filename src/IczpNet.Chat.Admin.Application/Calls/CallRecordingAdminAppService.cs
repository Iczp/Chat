using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Admin.Permissions;
using IczpNet.Chat.Calls;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;

namespace IczpNet.Chat.Admin.Calls;

[Authorize(ChatAdminPermissions.CallRecording.Read)]
public class CallRecordingAdminAppService(CallRecordingManager recordings) : ApplicationService, ICallRecordingAdminAppService
{
    public async Task<PagedResultDto<CallRecordingAdminDto>> GetListAsync(CallRecordingListInput input, CancellationToken cancellationToken = default)
    {
        var (totalCount, items) = await recordings.GetAdminListAsync(
            input?.CallId,
            input?.Trigger,
            input?.Status,
            input?.Mode,
            input?.SkipCount ?? 0,
            input?.MaxResultCount ?? 20,
            cancellationToken);
        return new PagedResultDto<CallRecordingAdminDto>(totalCount, items.Select(Map).ToList());
    }

    public async Task<CallRecordingAdminPageDto> GetByCallAsync(Guid callId, int? afterEpoch, CancellationToken cancellationToken = default)
    {
        var rows = await recordings.GetAdminForCallAsync(callId, afterEpoch, cancellationToken);
        return new(rows.Take(50).Select(Map).ToList(), rows.Count > 50);
    }

    public async Task<CallRecordingAdminPageDto> GetPendingAsync(CallRecordingPendingInput input, CancellationToken cancellationToken = default)
    {
        var rows = await recordings.GetAdminPendingAsync(input?.AfterTime, input?.AfterId, cancellationToken);
        return new(rows.Take(50).Select(Map).ToList(), rows.Count > 50);
    }

    public async Task<CallRecordingAdminDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
        => Map(await recordings.GetAdminAsync(id, cancellationToken));

    [Authorize(ChatAdminPermissions.CallRecording.Playback)]
    [Audited]
    public async Task<CallRecordingAdminPlaybackDto> GetPlaybackAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var playback = await recordings.GetAdminPlaybackAsync(id, CurrentUser.Id, cancellationToken);
        return new(playback.Url, playback.ExpiresAtUtc);
    }

    [Authorize(ChatAdminPermissions.CallRecording.Share)]
    [Audited]
    public async Task<CallRecordingShareDto> SendAsync(Guid id, CallRecordingShareInput input, CancellationToken cancellationToken = default)
    {
        if (input == null) throw new Volo.Abp.BusinessException("Chat:CallRecordingShareInvalid");
        var share = await recordings.SendShareAsync(id, input.SenderSessionUnitId, input.RecipientSessionUnitId, input.RecipientUserId,
            input.RequestId, CurrentUser.Id, cancellationToken);
        return new(share.Id, share.CallRecordingId, share.RecipientSessionUnitId, share.RecipientUserId, share.CreatedAtUtc, share.MessageId, share.RevokedAtUtc,
            share.DeliveryAttempts, share.DeliveryError, share.NextAttemptAtUtc);
    }

    [Authorize(ChatAdminPermissions.CallRecording.Share)]
    [Audited]
    public Task RevokeShareAsync(Guid id, CancellationToken cancellationToken = default)
        => recordings.RevokeShareAsync(id, CurrentUser.Id, cancellationToken);

    [Authorize(ChatAdminPermissions.CallRecording.Share)]
    [Audited]
    public Task RetryShareAsync(Guid id, CancellationToken cancellationToken = default)
        => recordings.RetryShareAsync(id, CurrentUser.Id, cancellationToken);

    [Authorize(ChatAdminPermissions.CallRecording.Share)]
    public async Task<CallRecordingSharePageDto> GetSharesAsync(Guid id, CallRecordingShareListInput input, CancellationToken cancellationToken = default)
    {
        var rows = await recordings.GetAdminSharesAsync(id, input?.AfterTime, input?.AfterId, cancellationToken);
        return new(rows.Take(50).Select(share =>
            new CallRecordingShareDto(share.Id, share.CallRecordingId, share.RecipientSessionUnitId, share.RecipientUserId, share.CreatedAtUtc, share.MessageId, share.RevokedAtUtc,
                share.DeliveryAttempts, share.DeliveryError, share.NextAttemptAtUtc)).ToList(), rows.Count > 50);
    }

    [Authorize(ChatAdminPermissions.CallRecording.Manage)]
    [Audited]
    public Task ManageAsync(Guid id, CallRecordingAdminActionInput input, CancellationToken cancellationToken = default)
        => recordings.ManageAdminAsync(id, input?.Action, cancellationToken);

    private static CallRecordingAdminDto Map(CallRecording row) => new(row.Id, row.CallId, row.RoomEpoch,
        (int)row.Mode, (int)row.Status, row.EgressId, row.StartedAtUtc, row.EndedAtUtc, row.ExpiresAtUtc,
        row.DurationMilliseconds, row.FileSizeBytes, row.FailureCode, row.NextAttemptAtUtc,
        row.StopRequestedAtUtc, row.DeletedAtUtc, (int)row.Trigger);
}
