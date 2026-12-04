using System;

namespace IczpNet.Chat.SessionUnits;

public class SessionUnitCounterInfo
{
    public Guid Id { get; set; }

    public long OwnerId { get; set; }

    public long? ReadMessageId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public long? CounterVersion { get; set; }

    public int PublicBadge { get; set; }

    public int PrivateBadge { get; set; }

    public int FollowingCount { get; set; }

    public int RemindAllCount { get; set; }

    public int RemindMeCount { get; set; }

    public override string ToString()
    {
        return $"{nameof(SessionUnitCounterInfo)}: {nameof(OwnerId)}={OwnerId},{nameof(Id)}={Id}, {nameof(ReadMessageId)}={ReadMessageId}, {nameof(PublicBadge)}={PublicBadge}, {nameof(PrivateBadge)}={PrivateBadge}, {nameof(FollowingCount)}={FollowingCount}, {nameof(RemindAllCount)}={RemindAllCount}, {nameof(RemindMeCount)}={RemindMeCount}";
    }

}
