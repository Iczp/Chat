using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;

namespace IczpNet.Chat.Calls;

public class CallRecording : Entity<Guid>
{
    public Guid CallId { get; set; }
    public int RoomEpoch { get; set; }
    public int RecordingSeq { get; set; } = 1;
    [Required, MaxLength(128)] public string RoomName { get; set; }
    [Required, MaxLength(64)] public string RoomSid { get; set; }
    public CallRecordingMode Mode { get; set; }
    public CallRecordingTrigger Trigger { get; set; }
    public CallRecordingStatus Status { get; set; }
    [MaxLength(64)] public string EgressId { get; set; }
    [Required, MaxLength(63)] public string Bucket { get; set; }
    [Required, MaxLength(256)] public string ObjectKey { get; set; }
    [MaxLength(128)] public string ContentType { get; set; }
    public long? FileSizeBytes { get; set; }
    public long? DurationMilliseconds { get; set; }
    public int MaxDurationSeconds { get; set; }
    public int RetentionDays { get; set; }
    public int RoomCloseGraceSeconds { get; set; }
    [Required, MaxLength(64)] public string NoticeVersion { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? StartDeadlineAtUtc { get; set; }
    public DateTime? StopRequestedAtUtc { get; set; }
    public DateTime? DispatchedAtUtc { get; set; }
    public DateTime? NextAttemptAtUtc { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public Guid? LeaseToken { get; set; }
    public Guid? PublishingSuspendedParticipantId { get; set; }
    public int AttemptCount { get; set; }
    public long LastEgressUpdateNs { get; set; }
    [MaxLength(64)] public string FailureCode { get; set; }
    public byte[] RowVersion { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    protected CallRecording() { }
    public CallRecording(Guid id) : base(id) { }
}

public class CallRecordingConsent : Entity<Guid>
{
    public Guid CallId { get; set; }
    public int RoomEpoch { get; set; }
    public int RecordingSeq { get; set; } = 1;
    public Guid CallParticipantId { get; set; }
    public Guid SessionUnitId { get; set; }
    [Required, MaxLength(128)] public string RequestId { get; set; }
    public CallRecordingConsentDecision Decision { get; set; }
    [Required, MaxLength(64)] public string NoticeVersion { get; set; }
    public DateTime DecidedAtUtc { get; set; }

    protected CallRecordingConsent() { }
    public CallRecordingConsent(Guid id) : base(id) { }
}

public class CallRecordingPlaybackGrant : Entity<Guid>
{
    public Guid CallRecordingId { get; private set; }
    public Guid SessionUnitId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTime IssuedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }

    protected CallRecordingPlaybackGrant() { }

    public CallRecordingPlaybackGrant(Guid id, Guid callRecordingId, Guid sessionUnitId, Guid userId,
        DateTime issuedAtUtc, DateTime expiresAtUtc) : base(id)
    {
        CallRecordingId = callRecordingId;
        SessionUnitId = sessionUnitId;
        UserId = userId;
        IssuedAtUtc = issuedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }
}

public class CallRecordingShare : Entity<Guid>
{
    public Guid CallRecordingId { get; set; }
    public Guid SenderUserId { get; set; }
    public Guid SenderSessionUnitId { get; set; }
    public Guid RecipientSessionUnitId { get; set; }
    public Guid RecipientUserId { get; set; }
    [Required, MaxLength(64)] public string RequestId { get; set; }
    public long? MessageId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public DateTime? NextAttemptAtUtc { get; set; }
    public int DeliveryAttempts { get; set; }
    [MaxLength(64)] public string DeliveryError { get; set; }
    public byte[] RowVersion { get; set; }

    protected CallRecordingShare() { }
    public CallRecordingShare(Guid id) : base(id) { }
}

public sealed record CallRecordingObject(long Size, string ContentType);

public interface ICallRecordingStorage
{
    Task<CallRecordingObject> StatAsync(string bucket, string objectKey, CancellationToken cancellationToken);
    Task<string> SignAsync(string bucket, string objectKey, int expiresSeconds, CancellationToken cancellationToken);
    Task DeleteAsync(string bucket, string objectKey, CancellationToken cancellationToken);
}
