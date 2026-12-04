using IczpNet.Chat.Enums;
using IczpNet.Chat.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Calls;

public class CallRecordingWorker : AsyncPeriodicBackgroundWorkerBase
{
    public CallRecordingWorker(AbpAsyncTimer timer, IServiceScopeFactory scopes) : base(timer, scopes)
    {
        Timer.Period = 5000;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var executor = workerContext.ServiceProvider.GetRequiredService<CallRecordingExecutor>();
        await executor.ProcessBatchAsync(workerContext.CancellationToken);
    }
}

public class CallRecordingExecutor(
    IRepository<CallRecording, Guid> recordings,
    IRepository<CallRecordingShare, Guid> shares,
    IRepository<CallWebhookEvent, string> events,
    IRepository<CallRecord, Guid> calls,
    IRepository<CallParticipant, Guid> participants,
    CallRecordingManager manager,
    CallRecordingPolicyProvider policies,
    EgressHealthProbe health,
    ILiveKitClient liveKit,
    ICallRecordingStorage storage,
    IDistributedEventBus eventBus,
    IUnitOfWorkManager units) : DomainService
{
    private const int BatchSize = 20;

    public async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        List<Guid> ids;
        List<string> eventIds;
        List<Guid> shareIds;
        using (var read = units.Begin(requiresNew: true, isTransactional: false))
        {
            var now = DateTime.UtcNow;
            var work = await recordings.GetQueryableAsync();
            ids = await AsyncExecuter.ToListAsync(work.Where(r => r.NextAttemptAtUtc <= now
                && (r.LeaseUntilUtc == null || r.LeaseUntilUtc <= now))
                .OrderBy(r => r.NextAttemptAtUtc).ThenBy(r => r.Id).Select(r => r.Id).Take(BatchSize), cancellationToken);
            var inbox = await events.GetQueryableAsync();
            eventIds = await AsyncExecuter.ToListAsync(inbox.Where(e => e.RecordingNextAttemptAtUtc <= now)
                .OrderBy(e => e.RecordingNextAttemptAtUtc).ThenBy(e => e.Id).Select(e => e.Id).Take(BatchSize), cancellationToken);
            var deliveries = await shares.GetQueryableAsync();
            shareIds = await AsyncExecuter.ToListAsync(deliveries.Where(s => s.NextAttemptAtUtc <= now)
                .OrderBy(s => s.NextAttemptAtUtc).ThenBy(s => s.Id).Select(s => s.Id).Take(BatchSize), cancellationToken);
            await read.CompleteAsync(cancellationToken);
        }

        foreach (var id in eventIds)
            await HandleSafelyAsync(() => ProcessEventAsync(id, cancellationToken), id, cancellationToken);

        foreach (var id in ids)
            await HandleSafelyAsync(() => ProcessRecordingAsync(id, cancellationToken), id, cancellationToken);

        foreach (var id in shareIds)
            await HandleSafelyAsync(() => ProcessShareAsync(id, cancellationToken), id, cancellationToken);
    }

    private async Task ProcessShareAsync(Guid id, CancellationToken cancellationToken)
    {
        CallRecordingShare share;
        using (var read = units.Begin(requiresNew: true, isTransactional: false))
        {
            share = await shares.FindAsync(id, cancellationToken: cancellationToken);
            await read.CompleteAsync(cancellationToken);
        }
        if (share == null || share.MessageId.HasValue || share.RevokedAtUtc.HasValue || !share.NextAttemptAtUtc.HasValue
            || share.NextAttemptAtUtc > DateTime.UtcNow)
            return;
        try
        {
            await manager.SendShareAsync(share.CallRecordingId, share.SenderSessionUnitId, share.RecipientSessionUnitId, share.RecipientUserId,
                share.RequestId, share.SenderUserId, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            using var write = units.Begin(requiresNew: true, isTransactional: true);
            var current = await shares.GetAsync(id, cancellationToken: cancellationToken);
            if (!current.MessageId.HasValue && !current.RevokedAtUtc.HasValue)
            {
                current.DeliveryAttempts++;
                current.DeliveryError = "DeliveryFailed";
                current.NextAttemptAtUtc = current.DeliveryAttempts >= 10 ? null
                    : DateTime.UtcNow.AddSeconds(Math.Min(300, 10 * Math.Pow(2, Math.Min(current.DeliveryAttempts, 5))));
            }
            await write.CompleteAsync(cancellationToken);
        }
    }

    private async Task HandleSafelyAsync(Func<Task> action, object id, CancellationToken cancellationToken)
    {
        try { await action(); }
        catch (AbpDbConcurrencyException) { }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogWarning("Call recording work will retry for {WorkId} ({ErrorType}) {StackTrace}",
                id, ex.GetType().Name, ex.StackTrace);
        }
    }

    private async Task ProcessRecordingAsync(Guid id, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var lease = GuidGenerator.Create();
        CallRecording recording;
        using (var claim = units.Begin(requiresNew: true, isTransactional: true))
        {
            recording = await recordings.GetAsync(id, cancellationToken: cancellationToken);
            if (recording.NextAttemptAtUtc == null || recording.NextAttemptAtUtc > now || recording.LeaseUntilUtc > now)
                return;
            recording.LeaseToken = lease;
            recording.LeaseUntilUtc = now.AddSeconds(40);
            await claim.CompleteAsync(cancellationToken);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            if (recording.Status == CallRecordingStatus.Pending)
                await TryStartAsync(recording, lease, deadline.Token);
            else if (recording.Status is CallRecordingStatus.Completed or CallRecordingStatus.Expired
                || recording.Status == CallRecordingStatus.Failed && recording.FailureCode != "EgressReconciliationExpired")
                await CleanAsync(recording, lease, deadline.Token);
            else
                await ReconcileAsync(recording, lease, deadline.Token);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                await UpdateAsync(id, row =>
                {
                    if (row.LeaseToken != lease) return;
                    row.LeaseToken = null;
                    row.LeaseUntilUtc = null;
                    if (row.NextAttemptAtUtc <= now)
                        row.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(5);
                }, cancellationToken);
            }
        }
    }

    private async Task TryStartAsync(CallRecording recording, Guid lease, CancellationToken cancellationToken)
    {
        var resolution = await policies.GetAsync(cancellationToken);
        if (resolution.Policy?.Enabled == false)
        {
            await UpdateAsync(recording.Id, row =>
            {
                if (row.LeaseToken == lease && row.Status == CallRecordingStatus.Pending)
                    CallRecordingManager.RequestStop(row, DateTime.UtcNow);
            }, cancellationToken);
            return;
        }

        List<CallParticipant> members;
        var now = DateTime.UtcNow;
        using (var eligibility = units.Begin(requiresNew: true, isTransactional: true))
        {
            var row = await recordings.GetAsync(recording.Id, cancellationToken: cancellationToken);
            var call = await calls.FindAsync(row.CallId, cancellationToken: cancellationToken);
            if (row.LeaseToken != lease || row.Status != CallRecordingStatus.Pending) return;
            if (call == null || call.State == CallSessionState.Ended || call.RoomEpoch != row.RoomEpoch || call.LiveKitRoomSid != row.RoomSid)
            {
                CallRecordingManager.RequestStop(row, now);
                await eligibility.CompleteAsync(cancellationToken);
                return;
            }
            if (call.State != CallSessionState.Connected) return;

            row.StartDeadlineAtUtc ??= now.AddSeconds(Math.Clamp(resolution.Options?.StartWindowSeconds ?? 60, 5, 120));
            if (row.StartDeadlineAtUtc <= now)
            {
                row.Status = CallRecordingStatus.Failed;
                row.FailureCode = "StartDeadlineElapsed";
                row.NextAttemptAtUtc = null;
                await eligibility.CompleteAsync(cancellationToken);
                return;
            }

            members = await participants.GetListAsync(p => p.CallId == call.Id && p.Status == CallParticipantStatus.Connected,
                cancellationToken: cancellationToken);
            await eligibility.CompleteAsync(cancellationToken);
        }

        if (resolution.Policy?.Enabled != true || members.Count != 2
            || await health.GetStatusAsync(resolution.Options, cancellationToken) != "EgressReachable")
            return;

        var current = await liveKit.ListParticipantsAsync(recording.RoomName, cancellationToken);
        var actual = current.Where(p => p.State == LiveKitParticipantState.Active && members.Any(m => p.Sid == m.LiveKitParticipantSid
            && p.Identity == $"{m.OwnerId}:{m.DeviceId}")).ToList();
        var trackType = recording.Mode == CallRecordingMode.AudioOnly ? LiveKitTrackType.Audio : LiveKitTrackType.Video;
        if (actual.Count != 2 || !actual.Any(p => p.Tracks?.Any(t => t.Type == trackType && !t.Muted) == true))
            return;

        if ((await policies.GetAsync(cancellationToken)).Policy?.Enabled != true)
            return;

        using (var dispatch = units.Begin(requiresNew: true, isTransactional: true, isolationLevel: System.Data.IsolationLevel.Serializable))
        {
            var row = await recordings.GetAsync(recording.Id, cancellationToken: cancellationToken);
            var call = await calls.GetAsync(row.CallId, cancellationToken: cancellationToken);
            if (row.Status != CallRecordingStatus.Pending || row.LeaseToken != lease || row.StartDeadlineAtUtc <= DateTime.UtcNow
                || call.State != CallSessionState.Connected || call.RoomEpoch != row.RoomEpoch || call.LiveKitRoomSid != row.RoomSid
                || row.Trigger == CallRecordingTrigger.Consent && !await manager.HaveBothConsentedAsync(row.CallId, row.RoomEpoch, cancellationToken)) return;

            // Commit the ambiguous-start state before the external request can run.
            row.Status = CallRecordingStatus.Starting;
            row.DispatchedAtUtc = DateTime.UtcNow;
            row.AttemptCount++;
            await dispatch.CompleteAsync(cancellationToken);
        }

        try
        {
            var info = await liveKit.StartEgressAsync(recording.RoomName, recording.Mode, recording.ObjectKey, cancellationToken);
            await ApplyAsync(recording.Id, info with { ObjectKey = info.ObjectKey ?? recording.ObjectKey }, cancellationToken);
        }
        catch (LiveKitEgressStartRejectedException ex)
        {
            await UpdateAsync(recording.Id, row =>
            {
                if (row.LeaseToken != lease || row.Status != CallRecordingStatus.Starting || row.EgressId != null) return;
                row.FailureCode = ex.Code;
                row.DispatchedAtUtc = null;
                if (row.StopRequestedAtUtc.HasValue)
                {
                    row.Status = CallRecordingStatus.Cancelled;
                    row.NextAttemptAtUtc = null;
                }
                else if (ex.Code == "resource_exhausted" && row.StartDeadlineAtUtc > DateTime.UtcNow)
                {
                    row.Status = CallRecordingStatus.Pending;
                    row.NextAttemptAtUtc = DateTime.UtcNow.AddSeconds(Math.Min(20, 5 * Math.Pow(2, row.AttemptCount - 1)));
                }
                else
                {
                    row.Status = CallRecordingStatus.Failed;
                    row.NextAttemptAtUtc = null;
                }
            }, cancellationToken);
        }
    }

    private async Task ReconcileAsync(CallRecording recording, Guid lease, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        CallRecord call;
        List<CallParticipant> suspended;
        using (var read = units.Begin(requiresNew: true, isTransactional: false))
        {
            call = await calls.FindAsync(recording.CallId, cancellationToken: cancellationToken);
            suspended = await manager.GetPublishingSuspensionsAsync(recording, cancellationToken);
            await read.CompleteAsync(cancellationToken);
        }
        var stillInRoom = call?.State == CallSessionState.Connected && call.RoomEpoch == recording.RoomEpoch && call.LiveKitRoomSid == recording.RoomSid;
        var mustStop = recording.StopRequestedAtUtc.HasValue || !stillInRoom || recording.StartedAtUtc?.AddSeconds(recording.MaxDurationSeconds) <= now
            || (recording.EgressId == null && recording.StartDeadlineAtUtc <= now);
        if (mustStop && stillInRoom && suspended.Count > 0)
        {
            using var suspensionTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            suspensionTimeout.CancelAfter(TimeSpan.FromSeconds(3));
            try
            {
                await Task.WhenAll(suspended.Where(member => member.DeviceId != null).Select(member =>
                    liveKit.SetParticipantCanPublishAsync(recording.RoomName, $"{member.OwnerId}:{member.DeviceId}", false, suspensionTimeout.Token)));
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Logger.LogWarning("Call recording publication suspension will retry for {RecordingId} ({ErrorType})", recording.Id, ex.GetType().Name);
            }
        }

        var found = (await liveKit.ListEgressAsync(recording.RoomName, recording.EgressId, cancellationToken))
            .FirstOrDefault(info => Matches(recording, info));
        if (found != null)
        {
            if (mustStop && found.Status is LiveKitEgressStatus.Starting or LiveKitEgressStatus.Active)
            {
                // Persist the identifier before asking the provider to stop it.
                await UpdateAsync(recording.Id, row =>
                {
                    if (row.LeaseToken != lease) return;
                    row.EgressId ??= found.EgressId;
                    row.StopRequestedAtUtc ??= now;
                    row.Status = CallRecordingStatus.Stopping;
                }, cancellationToken);
                found = await liveKit.StopEgressAsync(found.EgressId, cancellationToken);
            }
            var completed = await ApplyAsync(recording.Id, found, cancellationToken);
            if (!completed && found.Status == LiveKitEgressStatus.Complete)
            {
                await UpdateAsync(recording.Id, row =>
                {
                    if (row.LeaseToken != lease) return;
                    row.EgressId ??= found.EgressId;
                    row.Status = CallRecordingStatus.Stopping;
                    row.NextAttemptAtUtc = now.AddSeconds(20);
                    if (row.DispatchedAtUtc?.AddHours(2) <= now)
                    {
                        row.Status = CallRecordingStatus.Failed;
                        row.FailureCode = "StorageConfirmationExpired";
                        row.EndedAtUtc = Timestamp(found.EndedAtNs) ?? now;
                        row.NextAttemptAtUtc = now.AddMinutes(10);
                    }
                }, cancellationToken);
            }
            return;
        }

        await UpdateAsync(recording.Id, row =>
        {
            if (row.LeaseToken != lease) return;
            if (mustStop) row.StopRequestedAtUtc ??= now;
            if (row.DispatchedAtUtc?.AddHours(2) <= now)
            {
                row.Status = CallRecordingStatus.Failed;
                row.FailureCode = "EgressReconciliationExpired";
                row.NextAttemptAtUtc = now.AddDays(1);
            }
        }, cancellationToken);
    }

    private async Task ProcessEventAsync(string id, CancellationToken cancellationToken)
    {
        LiveKitEgressInfo info;
        Guid? recordingId;
        using (var read = units.Begin(requiresNew: true, isTransactional: false))
        {
            var item = await events.GetAsync(id, cancellationToken: cancellationToken);
            if (item.RecordingNextAttemptAtUtc == null) return;
            info = JsonSerializer.Deserialize<LiveKitEgressInfo>(item.RecordingPayload);
            var recording = await recordings.FindAsync(r => r.EgressId == info.EgressId
                || (r.RoomName == info.RoomName && r.RoomSid == info.RoomSid && r.ObjectKey == info.ObjectKey),
                cancellationToken: cancellationToken);
            recordingId = recording?.Id;
            await read.CompleteAsync(cancellationToken);
        }

        var applied = recordingId.HasValue && await ApplyAsync(recordingId.Value, info, cancellationToken);
        using var update = units.Begin(requiresNew: true, isTransactional: true);
        var persisted = await events.GetAsync(id, cancellationToken: cancellationToken);
        persisted.RecordingNextAttemptAtUtc = applied || persisted.ProcessedAt.AddHours(2) <= DateTime.UtcNow
            ? null : DateTime.UtcNow.AddSeconds(20);
        await update.CompleteAsync(cancellationToken);
    }

    private async Task<bool> ApplyAsync(Guid recordingId, LiveKitEgressInfo info, CancellationToken cancellationToken)
    {
        CallRecordingObject file = null;
        if (info.Status == LiveKitEgressStatus.Complete && info.Size > 0)
        {
            CallRecording expected;
            using (var read = units.Begin(requiresNew: true, isTransactional: false))
            {
                expected = await recordings.GetAsync(recordingId, cancellationToken: cancellationToken);
                await read.CompleteAsync(cancellationToken);
            }
            if (!Matches(expected, info)) return false;
            file = await storage.StatAsync(expected.Bucket, expected.ObjectKey, cancellationToken);
            if (file?.Size != info.Size) return false;
        }

        var applied = false;
        await UpdateAsync(recordingId, row =>
        {
            if (!Matches(row, info)) return;
            applied = true;
            if (row.Status is CallRecordingStatus.Completed or CallRecordingStatus.Expired or CallRecordingStatus.Cancelled) return;
            if (info.UpdatedAtNs > 0 && row.LastEgressUpdateNs > info.UpdatedAtNs) return;
            if (row.Status == CallRecordingStatus.Failed)
            {
                if (row.FailureCode != "EgressReconciliationExpired" || row.StopRequestedAtUtc == null) return;
                if (info.Status is LiveKitEgressStatus.Starting or LiveKitEgressStatus.Active)
                    row.Status = CallRecordingStatus.Stopping;
            }

            row.EgressId ??= info.EgressId;
            row.LastEgressUpdateNs = Math.Max(row.LastEgressUpdateNs, info.UpdatedAtNs);
            var now = DateTime.UtcNow;
            row.StartedAtUtc ??= Timestamp(info.StartedAtNs);
            row.NextAttemptAtUtc = now.AddSeconds(5);
            switch (info.Status)
            {
                case LiveKitEgressStatus.Active when !row.StopRequestedAtUtc.HasValue && row.Status == CallRecordingStatus.Starting:
                    row.Status = CallRecordingStatus.Recording;
                    row.StartedAtUtc ??= now;
                    break;
                case LiveKitEgressStatus.Ending:
                    row.Status = CallRecordingStatus.Stopping;
                    break;
                case LiveKitEgressStatus.Complete when file != null:
                    row.Status = CallRecordingStatus.Completed;
                    row.EndedAtUtc = Timestamp(info.EndedAtNs) ?? now;
                    row.ExpiresAtUtc = row.EndedAtUtc.Value.AddDays(row.RetentionDays);
                    row.FileSizeBytes = file.Size;
                    row.ContentType = file.ContentType;
                    row.DurationMilliseconds = info.DurationNs / 1_000_000;
                    row.FailureCode = null;
                    row.NextAttemptAtUtc = row.PublishingSuspendedParticipantId.HasValue ? now : row.ExpiresAtUtc;
                    break;
                case LiveKitEgressStatus.Complete:
                case LiveKitEgressStatus.Failed:
                case LiveKitEgressStatus.Aborted:
                case LiveKitEgressStatus.LimitReached:
                    row.Status = CallRecordingStatus.Failed;
                    row.EndedAtUtc = Timestamp(info.EndedAtNs) ?? now;
                    row.FailureCode = info.Status == LiveKitEgressStatus.Complete ? "EgressOutputMissingResult" : info.Status.ToString();
                    row.NextAttemptAtUtc = row.PublishingSuspendedParticipantId.HasValue ? now : now.AddMinutes(10);
                    break;
            }
        }, cancellationToken);
        return applied;
    }

    private async Task CleanAsync(CallRecording recording, Guid lease, CancellationToken cancellationToken)
    {
        if (recording.PublishingSuspendedParticipantId.HasValue && recording.EndedAtUtc != null)
        {
            List<CallParticipant> suspended;
            CallRecord call;
            using (var read = units.Begin(requiresNew: true, isTransactional: false))
            {
                suspended = await manager.GetPublishingSuspensionsAsync(recording, cancellationToken);
                call = await calls.FindAsync(recording.CallId, cancellationToken: cancellationToken);
                await read.CompleteAsync(cancellationToken);
            }
            if (call?.RoomEpoch == recording.RoomEpoch && call.LiveKitRoomSid == recording.RoomSid && call.State == CallSessionState.Connected)
            {
                await Task.WhenAll(suspended.Where(member => member.DeviceId != null).Select(member =>
                    liveKit.SetParticipantCanPublishAsync(recording.RoomName, $"{member.OwnerId}:{member.DeviceId}", true, cancellationToken)));
            }
            await UpdateAsync(recording.Id, row =>
            {
                if (row.LeaseToken == lease) row.PublishingSuspendedParticipantId = null;
            }, cancellationToken);
        }

        if (recording.Status == CallRecordingStatus.Completed)
        {
            var expires = recording.ExpiresAtUtc.GetValueOrDefault();
            await UpdateAsync(recording.Id, row =>
            {
                if (row.LeaseToken != lease) return;
                if (expires <= DateTime.UtcNow) row.Status = CallRecordingStatus.Expired;
                row.NextAttemptAtUtc = expires;
            }, cancellationToken);
            return;
        }

        await storage.DeleteAsync(recording.Bucket, recording.ObjectKey, cancellationToken);
        await UpdateAsync(recording.Id, row =>
        {
            if (row.LeaseToken != lease) return;
            row.DeletedAtUtc = DateTime.UtcNow;
            row.NextAttemptAtUtc = null;
        }, cancellationToken);
    }

    private async Task UpdateAsync(Guid id, Action<CallRecording> update, CancellationToken cancellationToken)
    {
        CallRecording row;
        CallRecordingStatus oldStatus;
        using (var unit = units.Begin(requiresNew: true, isTransactional: true))
        {
            row = await recordings.GetAsync(id, cancellationToken: cancellationToken);
            oldStatus = row.Status;
            update(row);
            await unit.CompleteAsync(cancellationToken);
        }
        if (oldStatus != row.Status)
            await NotifyStatusAsync(row, cancellationToken);
    }

    private async Task NotifyStatusAsync(CallRecording row, CancellationToken cancellationToken)
    {
        try
        {
            using var read = units.Begin(requiresNew: true, isTransactional: false);
            var call = await calls.GetAsync(row.CallId, cancellationToken: cancellationToken);
            var members = await participants.GetListAsync(p => p.CallId == row.CallId && p.ConnectedAt != null,
                cancellationToken: cancellationToken);
            if (members.Count == 0) return;
            await eventBus.PublishAsync(new SendCallSignalToClientDistributedEto
            {
                Command = CommandConsts.CallRecordingChanged,
                SessionId = call.SessionId,
                TargetSessionUnitIds = members.Select(p => p.SessionUnitId).ToList(),
                Payload = new CallSignalPayload
                {
                    CallId = call.Id.ToString("D"), SessionId = call.SessionId, RoomEpoch = row.RoomEpoch,
                    StateVersion = call.StateVersion.ToString(), State = (int)call.State,
                    CallMode = (int)call.CallMode, MediaType = (int)call.MediaType, InitiatorUnitId = call.InitiatorUnitId,
                    RecordingId = row.Id, RecordingStatus = (int)row.Status, RecordingStateVersion = Convert.ToHexString(row.RowVersion),
                    RecordingTrigger = row.Trigger.ToString(),
                    Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                }
            });
            await read.CompleteAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            Logger.LogWarning("Could not send call recording update {RecordingId} ({ErrorType})", row.Id, ex.GetType().Name);
        }
    }

    private static bool Matches(CallRecording row, LiveKitEgressInfo info)
        => !string.IsNullOrWhiteSpace(info.EgressId) && info.EgressId.Length <= 64 && row.RoomName == info.RoomName
            && row.RoomSid == info.RoomSid && (row.EgressId != null ? row.EgressId == info.EgressId : row.ObjectKey == info.ObjectKey);

    private static DateTime? Timestamp(long nanoseconds)
        => nanoseconds > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(nanoseconds / 1_000_000).UtcDateTime : null;
}
