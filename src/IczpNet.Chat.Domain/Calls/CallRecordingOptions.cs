namespace IczpNet.Chat.Calls;

public sealed class CallRecordingOptions
{
    public const string SectionName = "LiveKit:Recording";

    public string Enabled { get; set; } = "false";
    public string Mode { get; set; } = nameof(CallRecordingMode.CompositeVideo);
    public string Trigger { get; set; } = nameof(CallRecordingTrigger.Consent);
    public string MaxDurationSeconds { get; set; } = "3600";
    public string RetentionDays { get; set; } = "30";
    public string HealthUrl { get; set; }
    public int ProbeTimeoutSeconds { get; set; } = 2;
    public int ProbeCacheSeconds { get; set; } = 10;
    public int StartWindowSeconds { get; set; } = 60;
    public int RoomCloseGraceSeconds { get; set; } = 10;
    public string Bucket { get; set; } = "chat-call-recordings";
    public int PlaybackUrlTtlSeconds { get; set; } = 180;
    public string StorageEndpoint { get; set; }
    public string StorageRegion { get; set; } = "us-east-1";
    public string PlaybackEndpoint { get; set; }
    public string StorageAccessKey { get; set; }
    public string StorageSecretKey { get; set; }
}
