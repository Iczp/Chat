using IczpNet.Chat.Enums;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Templates;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Calls;

public class CallRecordingManager(
    IRepository<CallRecording, Guid> recordings,
    IRepository<CallRecordingConsent, Guid> consents,
    IRepository<CallRecordingPlaybackGrant, Guid> playbackGrants,
    IRepository<CallRecord, Guid> calls,
    IRepository<CallParticipant, Guid> participants,
    CallRecordingPolicyProvider policyProvider,
    IOptionsMonitor<CallRecordingOptions> options,
    ICallRecordingStorage storage,
    IUnitOfWorkManager unitOfWorkManager) : DomainService
{
    public const string NoticeVersion = "1";

    public async Task<CallRecordingConsentDecision> SetConsentAsync(Guid callId, int roomEpoch, Guid sessionUnitId,
        string deviceId, string deviceSessionId, string requestId, string noticeVersion, CallRecordingConsentDecision decision,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(decision) || string.IsNullOrWhiteSpace(requestId) || requestId.Length > 128 || noticeVersion != NoticeVersion)
            throw new BusinessException("Chat:CallRecordingConsentInvalid");

        var resolution = await policyProvider.GetAsync(cancellationToken);
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable);
        var call = await calls.FindAsync(callId, cancellationToken: cancellationToken);
        var participant = await participants.FindAsync(x => x.CallId == callId && x.SessionUnitId == sessionUnitId,
            cancellationToken: cancellationToken);
        if (call == null || participant == null || participant.DeviceId != deviceId || participant.DeviceSessionId != deviceSessionId)
            throw new AbpAuthorizationException();
        var replay = await consents.FindAsync(x => x.CallId == callId && x.RoomEpoch == roomEpoch && x.CallParticipantId == participant.Id
            && x.RequestId == requestId, cancellationToken: cancellationToken);
        if (replay != null)
        {
            if (replay.Decision != decision)
                throw new BusinessException("Chat:CallRecordingConsentConflict");
            await uow.CompleteAsync(cancellationToken);
            return replay.Decision;
        }

        if (call.RoomEpoch != roomEpoch || call.State == CallSessionState.Ended
            || participant.Status is not (CallParticipantStatus.Accepted or CallParticipantStatus.Connecting
                or CallParticipantStatus.Connected or CallParticipantStatus.Reconnecting))
            throw new BusinessException("Chat:CallRecordingRoomUnavailable");

        var existingRecording = await FindAsync(callId, roomEpoch, cancellationToken);
        if (existingRecording?.Trigger == CallRecordingTrigger.Automatic ||
            existingRecording == null && resolution.Policy?.Trigger == CallRecordingTrigger.Automatic)
            throw new BusinessException("Chat:CallRecordingConsentNotApplicable");

        var now = DateTime.UtcNow;
        var last = await GetLatestDecisionAsync(callId, roomEpoch, participant.Id, cancellationToken);
        await consents.InsertAsync(new CallRecordingConsent(GuidGenerator.Create())
        {
            CallId = callId,
            RoomEpoch = roomEpoch,
            CallParticipantId = participant.Id,
            SessionUnitId = sessionUnitId,
            RequestId = requestId,
            NoticeVersion = noticeVersion,
            Decision = decision,
            DecidedAtUtc = last != null && last.DecidedAtUtc >= now ? last.DecidedAtUtc.AddTicks(1) : now
        }, autoSave: true, cancellationToken: cancellationToken);

        if (decision != CallRecordingConsentDecision.Accept)
        {
            var recording = await FindAsync(callId, roomEpoch, cancellationToken);
            if (recording != null)
            {
                if (recording.Status is CallRecordingStatus.Starting or CallRecordingStatus.Recording or CallRecordingStatus.Stopping)
                    recording.PublishingSuspendedParticipantId ??= participant.Id;
                if (call.CallMode == CallMode.Direct)
                {
                    RequestStop(recording, now);
                }
            }
        }
        else if (resolution.Policy?.Enabled == true && call.LiveKitRoomSid != null
            && IsBucketName(resolution.Options.Bucket)
            && await FindActiveAsync(callId, roomEpoch, cancellationToken) == null
            && await HaveBothConsentedAsync(callId, roomEpoch, cancellationToken))
        {
            await CreateRecordingAsync(call, resolution, CallRecordingTrigger.Consent, now, cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);
        return decision;
    }

    // Called within the connection transaction so a connected call and its automatic task commit together.
    public async Task CreateAutomaticForConnectedCallAsync(CallRecord call, CancellationToken cancellationToken = default)
    {
        if (call.State != CallSessionState.Connected || call.LiveKitRoomSid == null)
            return;
        var resolution = await policyProvider.GetAsync(cancellationToken);
        if (resolution.Policy?.Enabled != true || resolution.Policy.Trigger != CallRecordingTrigger.Automatic
            || !IsBucketName(resolution.Options.Bucket) || await FindAsync(call.Id, call.RoomEpoch, cancellationToken) != null)
            return;
        await CreateRecordingAsync(call, resolution, CallRecordingTrigger.Automatic, DateTime.UtcNow, cancellationToken);
    }

    private async Task CreateRecordingAsync(CallRecord call, CallRecordingPolicyResult resolution,
        CallRecordingTrigger trigger, DateTime now, CancellationToken cancellationToken)
    {
        var id = GuidGenerator.Create();
        var latest = await FindAsync(call.Id, call.RoomEpoch, cancellationToken);
        var seq = (latest?.RecordingSeq ?? 0) + 1;
        var mode = call.MediaType == CallMediaType.Audio ? CallRecordingMode.AudioOnly : resolution.Policy.Mode;
        var extension = mode == CallRecordingMode.AudioOnly ? "mp3" : "mp4";
        await recordings.InsertAsync(new CallRecording(id)
        {
            CallId = call.Id, RoomEpoch = call.RoomEpoch, RecordingSeq = seq, RoomName = call.RoomName, RoomSid = call.LiveKitRoomSid,
            Status = CallRecordingStatus.Pending, Mode = mode, Trigger = trigger,
            MaxDurationSeconds = resolution.Policy.MaxDurationSeconds, RetentionDays = resolution.Policy.RetentionDays,
            RoomCloseGraceSeconds = Math.Clamp(resolution.Options.RoomCloseGraceSeconds, 1, 30),
            NoticeVersion = NoticeVersion, Bucket = resolution.Options.Bucket,
            ObjectKey = $"calls/{call.Id:N}/v{call.RoomEpoch}_{seq}/{id:N}.{extension}", NextAttemptAtUtc = now
        }, autoSave: true, cancellationToken: cancellationToken);
    }

    public async Task<CallRecording> FindAsync(Guid callId, int roomEpoch, CancellationToken cancellationToken)
    {
        var query = await recordings.GetQueryableAsync();
        return await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.CallId == callId && x.RoomEpoch == roomEpoch).OrderByDescending(x => x.RecordingSeq),
            cancellationToken);
    }

    public async Task<CallRecording> FindActiveAsync(Guid callId, int roomEpoch, CancellationToken cancellationToken)
    {
        var query = await recordings.GetQueryableAsync();
        return await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.CallId == callId && x.RoomEpoch == roomEpoch
                && x.Status != CallRecordingStatus.Cancelled
                && x.Status != CallRecordingStatus.Completed
                && x.Status != CallRecordingStatus.Failed
                && x.Status != CallRecordingStatus.Expired)
                .OrderByDescending(x => x.RecordingSeq),
            cancellationToken);
    }

    public async Task<(long TotalCount, List<CallRecording> Items)> GetAdminListAsync(
        Guid? callId,
        int? trigger,
        int? status,
        int? mode,
        int skipCount,
        int maxResultCount,
        CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        var query = await recordings.GetQueryableAsync();
        if (callId.HasValue && callId.Value != Guid.Empty)
            query = query.Where(x => x.CallId == callId.Value);
        if (trigger.HasValue)
            query = query.Where(x => (int)x.Trigger == trigger.Value);
        if (status.HasValue)
            query = query.Where(x => (int)x.Status == status.Value);
        if (mode.HasValue)
            query = query.Where(x => (int)x.Mode == mode.Value);

        var totalCount = await AsyncExecuter.LongCountAsync(query, cancellationToken);
        var items = await AsyncExecuter.ToListAsync(
            query.OrderByDescending(x => x.StartedAtUtc ?? x.NextAttemptAtUtc)
                 .ThenByDescending(x => x.Id)
                 .Skip(Math.Max(0, skipCount))
                 .Take(Math.Clamp(maxResultCount, 1, 100)),
            cancellationToken);
        return (totalCount, items);
    }

    public async Task<List<CallRecording>> GetAdminForCallAsync(Guid callId, int? afterEpoch, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (callId == Guid.Empty || afterEpoch < 1)
            throw new BusinessException("Chat:CallRecordingListInvalid");
        var query = await recordings.GetQueryableAsync();
        return await AsyncExecuter.ToListAsync(query.Where(recording => recording.CallId == callId
                && (!afterEpoch.HasValue || recording.RoomEpoch > afterEpoch))
            .OrderBy(recording => recording.RoomEpoch).Take(51), cancellationToken);
    }

    public async Task<List<CallRecording>> GetAdminPendingAsync(DateTime? afterTime, Guid? afterId,
        CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (afterTime.HasValue != afterId.HasValue || afterId == Guid.Empty)
            throw new BusinessException("Chat:CallRecordingListInvalid");
        var query = (await recordings.GetQueryableAsync()).Where(recording => recording.NextAttemptAtUtc != null);
        if (afterTime.HasValue)
        {
            query = query.Where(recording => recording.NextAttemptAtUtc > afterTime
                || recording.NextAttemptAtUtc == afterTime && recording.Id.CompareTo(afterId.Value) > 0);
        }
        return await AsyncExecuter.ToListAsync(query.OrderBy(recording => recording.NextAttemptAtUtc)
            .ThenBy(recording => recording.Id).Take(51), cancellationToken);
    }

    public async Task<CallRecording> GetAdminAsync(Guid id, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        return await recordings.GetAsync(id, cancellationToken: cancellationToken);
    }

    public async Task ManageAdminAsync(Guid id, string action, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        var recording = await recordings.GetAsync(id, cancellationToken: cancellationToken);
        var now = DateTime.UtcNow;
        switch (action)
        {
            case "stop" when recording.Status is CallRecordingStatus.Pending or CallRecordingStatus.Starting
                or CallRecordingStatus.Recording or CallRecordingStatus.Stopping:
                RequestStop(recording, now);
                break;
            case "reconcile" when recording.Status is CallRecordingStatus.Starting or CallRecordingStatus.Recording
                or CallRecordingStatus.Stopping or CallRecordingStatus.Expired:
                recording.NextAttemptAtUtc = now;
                break;
            case "reconcile" when recording.Status == CallRecordingStatus.Failed
                && recording.FailureCode == "EgressReconciliationExpired":
                recording.StopRequestedAtUtc ??= now;
                recording.NextAttemptAtUtc = now;
                break;
            case "delete" when recording.Status is CallRecordingStatus.Completed or CallRecordingStatus.Expired:
                if (recording.DeletedAtUtc == null)
                {
                    recording.Status = CallRecordingStatus.Expired;
                    recording.ExpiresAtUtc = now;
                    recording.NextAttemptAtUtc = now;
                }
                break;
            default:
                throw new BusinessException("Chat:CallRecordingOperationInvalid");
        }
    }

    public async Task<List<CallParticipant>> GetPublishingSuspensionsAsync(CallRecording recording, CancellationToken cancellationToken)
    {
        if (recording.PublishingSuspendedParticipantId is not Guid firstParticipantId)
            return [];

        var withdrawals = await consents.GetQueryableAsync();
        return await participants.GetListAsync(member => member.CallId == recording.CallId &&
            (member.Id == firstParticipantId || withdrawals.Any(decision => decision.CallId == recording.CallId
                && decision.RoomEpoch == recording.RoomEpoch && decision.CallParticipantId == member.Id
                && decision.DecidedAtUtc >= recording.DispatchedAtUtc && decision.Decision != CallRecordingConsentDecision.Accept)),
            cancellationToken: cancellationToken);
    }

    public async Task NotifyTrackPublishedAsync(Guid callId, int roomEpoch, string roomSid, CancellationToken cancellationToken)
    {
        var row = await FindAsync(callId, roomEpoch, cancellationToken);
        if (row?.Status == CallRecordingStatus.Pending && row.RoomSid == roomSid)
            row.NextAttemptAtUtc = DateTime.UtcNow;
    }

    public async Task<bool> HaveBothConsentedAsync(Guid callId, int roomEpoch, CancellationToken cancellationToken)
    {
        var call = await calls.FindAsync(callId, cancellationToken: cancellationToken);
        if (call == null)
            return false;

        var activeMembers = await participants.GetListAsync(x => x.CallId == callId
            && (x.Status == CallParticipantStatus.Accepted
                || x.Status == CallParticipantStatus.Connecting
                || x.Status == CallParticipantStatus.Connected
                || x.Status == CallParticipantStatus.Reconnecting),
            cancellationToken: cancellationToken);
        if (activeMembers.Count < 2)
            return false;

        if (call.CallMode == CallMode.Direct)
        {
            if (activeMembers.Count != 2)
                return false;
            foreach (var member in activeMembers)
            {
                var decision = await GetLatestDecisionAsync(callId, roomEpoch, member.Id, cancellationToken);
                if (decision?.Decision != CallRecordingConsentDecision.Accept || decision.NoticeVersion != NoticeVersion)
                    return false;
            }
            return true;
        }

        var hostUnitId = call.HostUnitId ?? call.InitiatorUnitId;
        var hostMember = activeMembers.FirstOrDefault(x => x.SessionUnitId == hostUnitId);
        if (hostMember == null)
            return false;

        var hostDecision = await GetLatestDecisionAsync(callId, roomEpoch, hostMember.Id, cancellationToken);
        if (hostDecision?.Decision != CallRecordingConsentDecision.Accept || hostDecision.NoticeVersion != NoticeVersion)
            return false;

        var consentedCount = 0;
        foreach (var member in activeMembers)
        {
            var decision = await GetLatestDecisionAsync(callId, roomEpoch, member.Id, cancellationToken);
            if (decision?.Decision == CallRecordingConsentDecision.Accept && decision.NoticeVersion == NoticeVersion)
                consentedCount++;
        }
        return consentedCount >= 2;
    }

    public async Task StopByHostAsync(Guid callId, int roomEpoch, Guid sessionUnitId, string deviceId,
        CancellationToken cancellationToken = default)
    {
        using var uow = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var call = await calls.FindAsync(callId, cancellationToken: cancellationToken);
        var participant = await participants.FindAsync(x => x.CallId == callId && x.SessionUnitId == sessionUnitId,
            cancellationToken: cancellationToken);
        if (call == null || participant == null || participant.DeviceId != deviceId)
            throw new AbpAuthorizationException();

        var hostUnitId = call.HostUnitId ?? call.InitiatorUnitId;
        if (hostUnitId != sessionUnitId)
            throw new AbpAuthorizationException();

        var recording = await FindActiveAsync(callId, roomEpoch, cancellationToken);
        if (recording == null)
            throw new BusinessException("Chat:CallRecordingOperationInvalid");

        RequestStop(recording, DateTime.UtcNow);
        await uow.CompleteAsync(cancellationToken);
    }

    private async Task<CallRecordingConsent> GetLatestDecisionAsync(Guid callId, int roomEpoch, Guid participantId,
        CancellationToken cancellationToken)
    {
        var query = await consents.GetQueryableAsync();
        return await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.CallId == callId && x.RoomEpoch == roomEpoch
            && x.CallParticipantId == participantId).OrderByDescending(x => x.DecidedAtUtc), cancellationToken);
    }

    public static void RequestStop(CallRecording recording, DateTime now)
    {
        if (recording.Status == CallRecordingStatus.Pending)
        {
            recording.Status = CallRecordingStatus.Cancelled;
            recording.NextAttemptAtUtc = null;
        }
        else if (recording.Status is CallRecordingStatus.Starting or CallRecordingStatus.Recording or CallRecordingStatus.Stopping)
        {
            recording.StopRequestedAtUtc ??= now;
            recording.NextAttemptAtUtc = now;
        }
    }

    public async Task<List<CallRecording>> GetForParticipantAsync(Guid sessionUnitId, IReadOnlyCollection<Guid> callIds,
        CancellationToken cancellationToken = default)
    {
        if (callIds == null || callIds.Count == 0 || callIds.Count > 50)
            throw new BusinessException("Chat:CallRecordingListInvalid");
        var joined = await participants.GetListAsync(p => p.SessionUnitId == sessionUnitId && p.ConnectedAt != null
            && callIds.Contains(p.CallId), cancellationToken: cancellationToken);
        var authorized = joined.Select(p => p.CallId).Distinct().ToArray();
        var query = await recordings.GetQueryableAsync();
        return await AsyncExecuter.ToListAsync(query.Where(r => authorized.Contains(r.CallId) && r.Trigger == CallRecordingTrigger.Consent)
            .OrderBy(r => r.CallId).ThenBy(r => r.RoomEpoch).Take(200), cancellationToken);
    }

    public async Task<(string Url, DateTime ExpiresAtUtc)> GetPlaybackAsync(Guid recordingId, Guid sessionUnitId, Guid userId,
        CancellationToken cancellationToken = default)
    {
        var recording = await recordings.FindAsync(recordingId, cancellationToken: cancellationToken);
        var now = DateTime.UtcNow;
        if (recording == null || recording.Trigger != CallRecordingTrigger.Consent
            || recording.Status != CallRecordingStatus.Completed || recording.ExpiresAtUtc <= now
            || !recording.ExpiresAtUtc.HasValue || !await participants.AnyAsync(p => p.CallId == recording.CallId
                && p.SessionUnitId == sessionUnitId && p.ConnectedAt != null, cancellationToken))
            throw new AbpAuthorizationException();

        var seconds = Math.Min(Math.Clamp(options.CurrentValue.PlaybackUrlTtlSeconds, 1, 300),
            (int)Math.Floor((recording.ExpiresAtUtc.Value - now).TotalSeconds));
        if (seconds < 1)
            throw new AbpAuthorizationException();
        var url = await storage.SignAsync(recording.Bucket, recording.ObjectKey, seconds, cancellationToken);
        var expiresAtUtc = now.AddSeconds(seconds);

        using var auditUnitOfWork = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        await playbackGrants.InsertAsync(new CallRecordingPlaybackGrant(GuidGenerator.Create(), recording.Id,
            sessionUnitId, userId, now, expiresAtUtc), cancellationToken: cancellationToken);
        await auditUnitOfWork.CompleteAsync(cancellationToken);
        return (url, expiresAtUtc);
    }

    public async Task<(string Url, DateTime ExpiresAtUtc)> GetAdminPlaybackAsync(Guid recordingId, Guid? userId,
        CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (!userId.HasValue) throw new AbpAuthorizationException();
        var recording = await recordings.FindAsync(recordingId, cancellationToken: cancellationToken);
        var now = DateTime.UtcNow;
        if (recording == null || recording.Trigger != CallRecordingTrigger.Automatic || recording.Status != CallRecordingStatus.Completed
            || !recording.ExpiresAtUtc.HasValue || recording.ExpiresAtUtc <= now)
            throw new BusinessException("Chat:CallRecordingOperationInvalid");

        var seconds = Math.Min(Math.Clamp(options.CurrentValue.PlaybackUrlTtlSeconds, 1, 300),
            (int)Math.Floor((recording.ExpiresAtUtc.Value - now).TotalSeconds));
        if (seconds < 1)
            throw new BusinessException("Chat:CallRecordingOperationInvalid");
        var url = await storage.SignAsync(recording.Bucket, recording.ObjectKey, seconds, cancellationToken);
        var expiresAtUtc = now.AddSeconds(seconds);

        if (userId.HasValue)
        {
            using var auditUnitOfWork = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            await playbackGrants.InsertAsync(new CallRecordingPlaybackGrant(GuidGenerator.Create(), recording.Id,
                Guid.Empty, userId.Value, now, expiresAtUtc), cancellationToken: cancellationToken);
            await auditUnitOfWork.CompleteAsync(cancellationToken);
        }
        return (url, expiresAtUtc);
    }

    public async Task<CallRecordingShare> SendShareAsync(Guid recordingId, Guid senderUnitId, Guid recipientUnitId, Guid recipientUserId,
        string requestId, Guid? userId, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (!userId.HasValue || senderUnitId == Guid.Empty || recipientUnitId == Guid.Empty || recipientUserId == Guid.Empty
            || senderUnitId == recipientUnitId || string.IsNullOrWhiteSpace(requestId) || requestId.Length > 64)
            throw new BusinessException("Chat:CallRecordingShareInvalid");
        var unitManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>();
        var sender = await unitManager.GetCacheAsync(senderUnitId);
        var recipient = await unitManager.GetCacheAsync(recipientUnitId);
        var owners = await LazyServiceProvider.LazyGetRequiredService<IChatObjectManager>().GetIdListByUserIdAsync(userId.Value);
        var recipientOwners = await LazyServiceProvider.LazyGetRequiredService<IChatObjectManager>().GetIdListByUserIdAsync(recipientUserId);
        if (sender == null || recipient == null || !sender.IsEnabled || !recipient.IsEnabled
            || !sender.SessionId.HasValue || sender.SessionId != recipient.SessionId || !owners.Contains(sender.OwnerId)
            || !recipientOwners.Contains(recipient.OwnerId))
            throw new AbpAuthorizationException();

        var shares = LazyServiceProvider.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>();
        CallRecordingShare share;
        using (var unit = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable))
        {
            var row = await recordings.FindAsync(recordingId, cancellationToken: cancellationToken);
            if (row == null || row.Trigger != CallRecordingTrigger.Automatic || row.Status != CallRecordingStatus.Completed
                || !row.ExpiresAtUtc.HasValue || row.ExpiresAtUtc <= DateTime.UtcNow)
                throw new BusinessException("Chat:CallRecordingOperationInvalid");
            share = await shares.FindAsync(x => x.SenderUserId == userId.Value && x.RequestId == requestId,
                cancellationToken: cancellationToken);
            if (share != null && (share.CallRecordingId != recordingId || share.SenderSessionUnitId != senderUnitId
                || share.RecipientSessionUnitId != recipientUnitId || share.RecipientUserId != recipientUserId || share.RevokedAtUtc.HasValue))
                throw new BusinessException("Chat:CallRecordingShareConflict");
            if (share == null)
            {
                share = new CallRecordingShare(GuidGenerator.Create())
                {
                    CallRecordingId = recordingId, SenderUserId = userId.Value, SenderSessionUnitId = senderUnitId,
                    RecipientSessionUnitId = recipientUnitId, RecipientUserId = recipientUserId, RequestId = requestId, CreatedAtUtc = DateTime.UtcNow,
                    NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(10)
                };
                await shares.InsertAsync(share, autoSave: true, cancellationToken: cancellationToken);
            }
            await unit.CompleteAsync(cancellationToken);
        }

        if (!share.MessageId.HasValue)
        {
            var message = await LazyServiceProvider.LazyGetRequiredService<IMessageSender>().SendTextAsync(sender,
                new MessageInput<TextContentInfo>
                {
                    ClientMessageId = "rs" + share.Id.ToString("N")[..24], IsPrivate = true,
                    ReceiverSessionUnitId = recipientUnitId,
                    Content = new TextContentInfo { Text = $"通话录制分享 gotoim://recording-share/{share.Id:D}" }
                });
            using var unit = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
            var current = await shares.GetAsync(share.Id, cancellationToken: cancellationToken);
            current.MessageId ??= message.Id;
            current.NextAttemptAtUtc = null;
            current.DeliveryError = null;
            await unit.CompleteAsync(cancellationToken);
            share = current;
        }
        return share;
    }

    public async Task RevokeShareAsync(Guid shareId, Guid? userId, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (!userId.HasValue) throw new AbpAuthorizationException();
        var shares = LazyServiceProvider.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>();
        var share = await shares.GetAsync(shareId, cancellationToken: cancellationToken);
        share.RevokedAtUtc ??= DateTime.UtcNow;
        share.RevokedByUserId ??= userId.Value;
        share.NextAttemptAtUtc = null;
    }

    public async Task RetryShareAsync(Guid shareId, Guid? userId, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        if (!userId.HasValue) throw new AbpAuthorizationException();
        var shares = LazyServiceProvider.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>();
        var share = await shares.GetAsync(shareId, cancellationToken: cancellationToken);
        if (share.RevokedAtUtc.HasValue || share.MessageId.HasValue)
            throw new BusinessException("Chat:CallRecordingOperationInvalid");
        share.DeliveryAttempts = 0;
        share.DeliveryError = null;
        share.NextAttemptAtUtc = DateTime.UtcNow;
    }

    public async Task<List<CallRecordingShare>> GetAdminSharesAsync(Guid recordingId, DateTime? afterTime, Guid? afterId, CancellationToken cancellationToken = default)
    {
        policyProvider.EnsureHostScope();
        var shares = LazyServiceProvider.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>();
        if (afterTime.HasValue != afterId.HasValue || afterId == Guid.Empty)
            throw new BusinessException("Chat:CallRecordingListInvalid");
        var query = (await shares.GetQueryableAsync()).Where(x => x.CallRecordingId == recordingId);
        if (afterTime.HasValue)
            query = query.Where(x => x.CreatedAtUtc < afterTime || x.CreatedAtUtc == afterTime && x.Id.CompareTo(afterId.Value) < 0);
        return await AsyncExecuter.ToListAsync(query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Take(51), cancellationToken);
    }

    public async Task<CallRecording> AuthorizeSharedContentAsync(Guid shareId, Guid sessionUnitId, Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (!userId.HasValue || sessionUnitId == Guid.Empty) throw new AbpAuthorizationException();
        var unit = await LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>().GetCacheAsync(sessionUnitId);
        var owners = await LazyServiceProvider.LazyGetRequiredService<IChatObjectManager>().GetIdListByUserIdAsync(userId.Value);
        if (unit == null || !unit.IsEnabled || !owners.Contains(unit.OwnerId)) throw new AbpAuthorizationException();
        var shares = LazyServiceProvider.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>();
        var share = await shares.FindAsync(shareId, cancellationToken: cancellationToken);
        if (share == null || share.RecipientSessionUnitId != sessionUnitId || share.RecipientUserId != userId.Value || share.RevokedAtUtc.HasValue
            || !share.MessageId.HasValue) throw new AbpAuthorizationException();
        var recording = await recordings.FindAsync(share.CallRecordingId, cancellationToken: cancellationToken);
        if (recording == null || recording.Trigger != CallRecordingTrigger.Automatic || recording.Status != CallRecordingStatus.Completed
            || !recording.ExpiresAtUtc.HasValue || recording.ExpiresAtUtc <= DateTime.UtcNow)
            throw new AbpAuthorizationException();
        var now = DateTime.UtcNow;
        using var audit = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        await playbackGrants.InsertAsync(new CallRecordingPlaybackGrant(GuidGenerator.Create(), recording.Id,
            sessionUnitId, userId.Value, now, now), cancellationToken: cancellationToken);
        await audit.CompleteAsync(cancellationToken);
        return recording;
    }

    private static bool IsBucketName(string name) => name?.Length is >= 3 and <= 63
        && name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-') && char.IsLetterOrDigit(name[0])
        && char.IsLetterOrDigit(name[^1]);
}
