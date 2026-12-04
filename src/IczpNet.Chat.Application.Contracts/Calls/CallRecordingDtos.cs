using System;
using System.ComponentModel.DataAnnotations;

namespace IczpNet.Chat.Calls;

public record CallRecordingShareAccessDto(int Mode);

public class CallRecordingShareAccessInput
{
    public Guid ShareId { get; set; }
    public Guid SessionUnitId { get; set; }
}

public class CallRecordingConsentInput
{
    public Guid CallId { get; set; }
    public Guid SessionUnitId { get; set; }
    [Range(1, int.MaxValue)] public int RoomEpoch { get; set; }
    [Required, StringLength(128)] public string RequestId { get; set; }
    [Required, StringLength(64)] public string NoticeVersion { get; set; }
    public CallRecordingConsentDecision Decision { get; set; }
}

public record CallRecordingConsentDto(int Decision, int? Status);

public record CallRecordingDto(Guid Id, Guid CallId, int RoomEpoch, int Mode,
    int Status, long? DurationMilliseconds, DateTime? ExpiresAtUtc);

public record CallRecordingPlaybackDto(string Url, DateTime ExpiresAtUtc);
