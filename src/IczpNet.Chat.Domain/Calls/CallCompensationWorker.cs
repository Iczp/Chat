using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Calls;

public class CallCompensationWorker : AsyncPeriodicBackgroundWorkerBase
{
    public CallCompensationWorker(
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory) : base(timer, serviceScopeFactory)
    {
        Timer.Period = 5000; // 5s 周期
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var callRecordRepo = workerContext.ServiceProvider.GetRequiredService<IRepository<CallRecord, Guid>>();
        var participantRepo = workerContext.ServiceProvider.GetRequiredService<IRepository<CallParticipant, Guid>>();
        var lifecycleRepo = workerContext.ServiceProvider.GetRequiredService<IRepository<CallRoomLifecycle, Guid>>();
        var liveKitClient = workerContext.ServiceProvider.GetRequiredService<ILiveKitClient>();
        var callManager = workerContext.ServiceProvider.GetRequiredService<CallSessionManager>();
        var uowManager = workerContext.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();

        var utcNow = DateTime.UtcNow;

        // 0. 自动清理超时僵尸占线记录
        await callManager.CleanupStaleBusyAsync(workerContext.CancellationToken);

        // 1. 关房重试 (ActionState == Closing)
        var closingRooms = await lifecycleRepo.GetListAsync(x => x.ActionState == 3 && (x.NextRetryAt == null || x.NextRetryAt <= utcNow));
        foreach (var lc in closingRooms.Take(20))
        {
            try
            {
                await liveKitClient.DeleteRoomAsync(lc.RoomName);
                using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
                var target = await lifecycleRepo.GetAsync(lc.Id);
                target.ActionState = 4; // Closed
                target.ClosedAt = DateTime.UtcNow;
                await uow.CompleteAsync();
            }
            catch (Exception ex)
            {
                Logger.LogWarning("CallCompensationWorker DeleteRoom retry failed for {RoomName}: {Message}", lc.RoomName, ex.Message);
                using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
                var target = await lifecycleRepo.FindAsync(lc.Id);
                if (target != null && target.ActionState == 3)
                {
                    target.NextRetryAt = DateTime.UtcNow.AddMinutes(1);
                }
                await uow.CompleteAsync();
            }
        }

        // 2. 建连/断线宽限超时检查 (仅当 ParticipantInfo.State == 2 [ACTIVE] 时才补记 Connected)
        var activeCalls = await callRecordRepo.GetListAsync(x => x.State != Enums.CallSessionState.Ended && x.NextCheckAt != null && x.NextCheckAt <= utcNow);
        foreach (var call in activeCalls.Take(20))
        {
            var participants = await participantRepo.GetListAsync(x => x.CallId == call.Id && x.IsActiveBusy);
            if (call.CallMode == Enums.CallMode.Direct && call.State == Enums.CallSessionState.Ringing
                && call.RingExpireAt <= utcNow)
            {
                await callManager.SettleCallEndedInTransactionAsync(call.Id, Enums.CallEndReason.Timeout,
                    workerContext.CancellationToken, requireExpiredDirectRinging: true);
                continue;
            }

            if (call.CallMode == Enums.CallMode.Group)
            {
                var expiredInvites = participants.Where(
                    p => p.Status == Enums.CallParticipantStatus.Invited && p.RingExpireAt <= utcNow).ToList();
                foreach (var p in expiredInvites)
                    await callManager.ExpireGroupInvitationAsync(call.Id, p.Id, utcNow);
                if (expiredInvites.Count > 0) continue;
            }

            List<LiveKitParticipantInfo> lkParticipants;
            try
            {
                lkParticipants = await liveKitClient.ListParticipantsAsync(call.RoomName);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Unable to verify LiveKit participants for CallId={CallId}", call.Id);
                continue;
            }

            foreach (var p in participants)
            {
                if (call.CallMode == Enums.CallMode.Direct && p.Status == Enums.CallParticipantStatus.Connected
                    && !lkParticipants.Any(lp => lp.Identity == $"{p.OwnerId}:{p.DeviceId}"))
                {
                    await callManager.MarkParticipantMissingAsync(call.Id, call.RoomEpoch, p.Id, utcNow);
                    continue;
                }

                if (p.Status is Enums.CallParticipantStatus.Accepted or Enums.CallParticipantStatus.Connecting or Enums.CallParticipantStatus.Reconnecting)
                {
                    var matched = lkParticipants.FirstOrDefault(lp =>
                        !string.IsNullOrWhiteSpace(p.DeviceId)
                        && lp.Identity == $"{p.OwnerId}:{p.DeviceId}"
                        && lp.State == LiveKitParticipantState.Active); // 2 = ACTIVE（严格排除 JOINING=0 / JOINED=1）

                    if (matched != null)
                    {
                        await callManager.TryMarkParticipantConnectedAsync(
                            call.Id, call.RoomEpoch, call.LiveKitRoomSid, p.SessionUnitId, p.DeviceId, matched.Sid, utcNow);
                        continue;
                    }
                }

                if ((p.Status == Enums.CallParticipantStatus.Invited && p.RingExpireAt <= utcNow)
                    || (call.State != Enums.CallSessionState.Ringing
                        && p.Status is (Enums.CallParticipantStatus.Accepted or Enums.CallParticipantStatus.Connecting)
                        && p.ConnectExpireAt <= utcNow)
                    || (p.Status == Enums.CallParticipantStatus.Reconnecting && p.DisconnectDeadlineAt <= utcNow
                        && !lkParticipants.Any(lp => lp.Identity == $"{p.OwnerId}:{p.DeviceId}")))
                {
                    if (call.CallMode == Enums.CallMode.Direct)
                    {
                        var reason = p.Status == Enums.CallParticipantStatus.Invited
                            ? Enums.CallEndReason.Timeout
                            : Enums.CallEndReason.NetworkError;
                        await callManager.SettleCallEndedInTransactionAsync(call.Id, reason);
                        break;
                    }
                }
            }
        }

        // 3. 通话摘要消息派发 (SummaryDispatchStatus == 1 [Pending])
        var pendingSummaries = await callRecordRepo.GetListAsync(
            x => x.State == Enums.CallSessionState.Ended && x.SummaryDispatchStatus == 1);
        if (pendingSummaries.Count > 0)
        {
            var sessionUnitManager = workerContext.ServiceProvider.GetRequiredService<IczpNet.Chat.SessionUnits.ISessionUnitManager>();
            var messageManager = workerContext.ServiceProvider.GetRequiredService<IczpNet.Chat.MessageSections.Messages.IMessageManager>();
            var existingMsgRepo = workerContext.ServiceProvider.GetRequiredService<IRepository<IczpNet.Chat.MessageSections.Messages.Message, long>>();

            foreach (var call in pendingSummaries.Take(20))
            {
                try
                {
                    var existingMsg = await existingMsgRepo.FindAsync(
                        x => x.SenderSessionUnitId == call.InitiatorUnitId && x.ClientMessageId == call.SummaryClientMessageId);
                    long summaryMessageId;
                    if (existingMsg != null)
                    {
                        summaryMessageId = existingMsg.Id;
                    }
                    else
                    {
                        var senderUnit = await sessionUnitManager.GetCacheAsync(call.InitiatorUnitId);
                        if (senderUnit == null) continue;

                        var origin = await participantRepo.FindAsync(
                            x => x.CallId == call.Id && x.SessionUnitId == call.InitiatorUnitId);
                        var contentObj = new CallContentInfo
                        {
                            CallId = call.Id.ToString("D"),
                            CallMode = (int)call.CallMode,
                            MediaType = (int)call.MediaType,
                            EndReason = (int)(call.EndReason ?? Enums.CallEndReason.Normal),
                            DurationSeconds = call.DurationSeconds,
                            InitiatorUnitId = call.InitiatorUnitId,
                            InitiatorName = senderUnit.OwnerName,
                            StartedAt = origin?.AcceptedAt is DateTime startedAt
                                ? new DateTimeOffset(DateTime.SpecifyKind(startedAt, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                                : 0,
                            ConnectedAt = call.ConnectedAt.HasValue
                                ? new DateTimeOffset(DateTime.SpecifyKind(call.ConnectedAt.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                                : null,
                            EndedAt = call.EndedAt.HasValue
                                ? new DateTimeOffset(DateTime.SpecifyKind(call.EndedAt.Value, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
                                : 0,
                            MaxParticipants = call.MaxParticipants,
                            HadScreenShare = call.HadScreenShare
                        };
                        var msg = await messageManager.CreateCallSummaryAsync(senderUnit, contentObj,
                            call.SummaryClientMessageId);
                        summaryMessageId = msg.Id;
                    }

                    using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
                    var target = await callRecordRepo.GetAsync(call.Id);
                    target.SummaryMessageId = summaryMessageId;
                    target.SummaryDispatchStatus = 2; // Completed
                    await uow.CompleteAsync();
                }
                catch (Exception ex)
                {
                    Logger.LogWarning(ex, "CallCompensationWorker summary dispatch failed for CallId={CallId}", call.Id);
                }
            }
        }
    }
}
