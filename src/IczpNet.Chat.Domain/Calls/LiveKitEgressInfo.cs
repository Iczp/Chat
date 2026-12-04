using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace IczpNet.Chat.Calls;

public enum LiveKitEgressStatus
{
    Unknown = -1, Starting, Active, Ending, Complete, Failed, Aborted, LimitReached
}

public sealed record LiveKitEgressInfo(string EgressId, string RoomName, string RoomSid, LiveKitEgressStatus Status,
    string ObjectKey, long UpdatedAtNs, long StartedAtNs, long EndedAtNs, long Size, long DurationNs)
{
    public static LiveKitEgressInfo Read(JsonElement value)
    {
        var file = Property(value, "fileResults", "file_results");
        var fileResult = file.ValueKind == JsonValueKind.Array ? file.EnumerateArray().FirstOrDefault() : default;
        var request = Property(value, "egress", "request");
        var outputs = Property(request, "outputs", "outputs");
        var output = outputs.ValueKind == JsonValueKind.Array ? outputs.EnumerateArray().FirstOrDefault() : default;
        var requestedFile = Text(Property(output, "file", "file"), "filepath", "filepath");
        return new(
            Text(value, "egressId", "egress_id"), Text(value, "roomName", "room_name"), Text(value, "roomId", "room_id"),
            ReadStatus(Property(value, "status", "status")), requestedFile ?? Text(fileResult, "filename", "filename"),
            Number(value, "updatedAt", "updated_at"), Number(value, "startedAt", "started_at"),
            Number(value, "endedAt", "ended_at"), Number(fileResult, "size", "size"), Number(fileResult, "duration", "duration"));
    }

    private static LiveKitEgressStatus ReadStatus(JsonElement status)
    {
        if (status.ValueKind == JsonValueKind.Undefined)
            return LiveKitEgressStatus.Starting;
        if (status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var number)
            && Enum.IsDefined((LiveKitEgressStatus)number))
            return (LiveKitEgressStatus)number;

        return status.ValueKind == JsonValueKind.String ? status.GetString() switch
        {
            "EGRESS_STARTING" => LiveKitEgressStatus.Starting,
            "EGRESS_ACTIVE" => LiveKitEgressStatus.Active,
            "EGRESS_ENDING" => LiveKitEgressStatus.Ending,
            "EGRESS_COMPLETE" => LiveKitEgressStatus.Complete,
            "EGRESS_FAILED" => LiveKitEgressStatus.Failed,
            "EGRESS_ABORTED" => LiveKitEgressStatus.Aborted,
            "EGRESS_LIMIT_REACHED" => LiveKitEgressStatus.LimitReached,
            _ => LiveKitEgressStatus.Unknown
        } : LiveKitEgressStatus.Unknown;
    }

    private static JsonElement Property(JsonElement value, string camelCase, string snakeCase)
        => value.ValueKind == JsonValueKind.Object && (value.TryGetProperty(camelCase, out var property)
            || value.TryGetProperty(snakeCase, out property)) ? property : default;

    private static string Text(JsonElement value, string camelCase, string snakeCase)
    {
        var property = Property(value, camelCase, snakeCase);
        return property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }

    private static long Number(JsonElement value, string camelCase, string snakeCase)
    {
        var property = Property(value, camelCase, snakeCase);
        if (property.ValueKind == JsonValueKind.Number && property.TryGetInt64(out var number))
            return number;
        return property.ValueKind == JsonValueKind.String
            && long.TryParse(property.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out number) ? number : 0;
    }
}

public sealed class LiveKitEgressStartRejectedException(string code) : Exception("LiveKit rejected the recording start request")
{
    public string Code { get; } = code;
}
