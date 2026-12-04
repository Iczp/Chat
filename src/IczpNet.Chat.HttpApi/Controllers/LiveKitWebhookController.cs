using IczpNet.Chat.Calls;
using IczpNet.Chat.Blobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Controllers;

[Area(ChatRemoteServiceConsts.ModuleName)]
[Route("api/chat/call/livekit-webhook")]
[AllowAnonymous]
public class LiveKitWebhookController(
    ILiveKitClient liveKitClient,
    CallSessionManager callSessionManager,
    CallRecordingManager recordings,
    IRepository<CallWebhookEvent, string> webhookEventRepository,
    IUnitOfWorkManager units) : AbpControllerBase
{
    [HttpPost]
    [RequestSizeLimit(262144)]
    public async Task<IActionResult> HandleAsync()
    {
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(HttpContext.RequestAborted);

        var auth = Request.Headers.Authorization.ToString();
        if (!liveKitClient.ValidateWebhookSignature(auth, rawBody))
            return Unauthorized();

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var eventId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var eventType = root.TryGetProperty("event", out var evEl) ? evEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
            return Ok();

        if (eventType is "egress_started" or "egress_updated" or "egress_ended")
        {
            if (root.TryGetProperty("egressInfo", out var details) || root.TryGetProperty("egress_info", out details))
                await PersistEgressEventAsync(eventId, eventType, LiveKitEgressInfo.Read(details));
            return Ok();
        }

        if (await webhookEventRepository.FindAsync(eventId, includeDetails: false) != null)
            return Ok();

        var roomName = root.TryGetProperty("room", out var rEl) && rEl.TryGetProperty("name", out var rnEl) ? rnEl.GetString() : null;
        var roomSid = root.TryGetProperty("room", out rEl) && rEl.TryGetProperty("sid", out var rsEl) ? rsEl.GetString() : null;

        await webhookEventRepository.InsertAsync(new CallWebhookEvent(eventId)
        {
            RoomName = roomName,
            RoomSid = roomSid,
            EventType = eventType,
            ProcessedAt = DateTime.UtcNow
        }, autoSave: true);

        if (eventType == "track_published" && TryParseCallRoom(roomName, out var publishedCallId, out var publishedEpoch))
        {
            await recordings.NotifyTrackPublishedAsync(publishedCallId, publishedEpoch, roomSid, HttpContext.RequestAborted);
        }

        if (eventType == "participant_joined" && root.TryGetProperty("participant", out var pEl))
        {
            var metaStr = pEl.TryGetProperty("metadata", out var mEl) ? mEl.GetString() : null;
            var pSid = pEl.TryGetProperty("sid", out var psEl) ? psEl.GetString() : null;
            if (!string.IsNullOrWhiteSpace(metaStr) && TryParseCallRoom(roomName, out var callId, out var epoch))
            {
                using var metaDoc = JsonDocument.Parse(metaStr);
                if (metaDoc.RootElement.TryGetProperty("sessionUnitId", out var suEl)
                    && metaDoc.RootElement.TryGetProperty("deviceId", out var dEl)
                    && Guid.TryParse(suEl.GetString(), out var sessionUnitId))
                {
                    await callSessionManager.TryMarkParticipantConnectedAsync(
                        callId, epoch, roomSid, sessionUnitId, dEl.GetString(), pSid, DateTime.UtcNow, HttpContext.RequestAborted);
                }
            }
        }

        return Ok();
    }

    private static bool TryParseCallRoom(string roomName, out Guid callId, out int epoch)
    {
        const string prefix = "gotoim_call_";
        callId = default;
        epoch = default;
        if (roomName?.StartsWith(prefix, StringComparison.Ordinal) != true) return false;
        var parts = roomName[prefix.Length..].Split("_v");
        return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out callId) && int.TryParse(parts[1], out epoch);
    }

    private async Task PersistEgressEventAsync(string id, string eventType, LiveKitEgressInfo info)
    {
        if (id.Length > 128 || string.IsNullOrEmpty(info.EgressId) || info.EgressId.Length > 64
            || info.RoomName?.StartsWith("gotoim_call_", StringComparison.Ordinal) != true
            || info.RoomName.Length > 128 || info.RoomSid?.Length is not (>= 1 and <= 64)
            || info.ObjectKey?.Length > 256)
            return;

        var cancellationToken = HttpContext.RequestAborted;
        try
        {
            using var unit = units.Begin(requiresNew: true, isTransactional: true);
            if (await webhookEventRepository.FindAsync(id, includeDetails: false, cancellationToken: cancellationToken) == null)
            {
                var now = DateTime.UtcNow;
                await webhookEventRepository.InsertAsync(new CallWebhookEvent(id)
                {
                    EventType = eventType,
                    RoomName = info.RoomName,
                    RoomSid = info.RoomSid,
                    ProcessedAt = now,
                    RecordingPayload = JsonSerializer.Serialize(info),
                    RecordingNextAttemptAtUtc = now
                }, autoSave: true, cancellationToken: cancellationToken);
            }
            await unit.CompleteAsync(cancellationToken);
        }
        catch (Exception ex) when (BlobDbExceptionHelper.IsUniqueConstraintViolation(ex))
        {
            // Another API replica persisted the signed event first.
        }
    }
}
