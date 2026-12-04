namespace IczpNet.Chat.Calls;

public enum CallRecordingMode { CompositeVideo = 1, AudioOnly = 2 }
public enum CallRecordingTrigger { Consent = 0, Automatic = 1 }

public enum CallRecordingStatus
{
    Pending = 1, Starting, Recording, Stopping, Completed, Cancelled, Failed, Expired
}

public enum CallRecordingConsentDecision { Accept = 1, Decline, Revoke }
