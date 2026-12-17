namespace IczpNet.Chat.Commands;

public class CommandConsts
{

    public const string Chat = nameof(Chat);

    public const string Rollback = nameof(Rollback);

    public const string SessionRequest = nameof(SessionRequest);

    public const string IncrementCompleted = nameof(IncrementCompleted);

    public const string SettingChanged = nameof(SettingChanged);


    /// <summary>
    /// 欢迎 default：welcome
    /// </summary>
    public static string Welcome { get; set; } = nameof(Welcome).ToLower();

    /// <summary>
    /// 新消息 default: created@message
    /// </summary>
    public static string MessageCreated { get; set; } = "created@message";

    /// <summary>
    /// 大群突发消息合批帧 default: created@message.batch
    /// </summary>
    public const string MessageCreatedBatch = "created@message.batch";

    /// <summary>
    /// 消息变更 default: updated@message
    /// </summary>
    public static string MessageUpdated { get; set; } = "updated@message";

    public const string MessageRollbacked = "rollbacked@message";

    /// <summary>
    /// 转发消息 default: forwarded@message
    /// </summary>
    public static string MessageForwarded { get; set; } = "forwarded@message";

    /// <summary>
    /// 更新消息角标 default: updated-badge@message
    /// </summary>
    public static string MessageUpdatedBadge { get; set; } = "updated-badge@message";

    /// <summary>
    /// 删除消息 default: deleted@message
    /// </summary>
    public static string MessageDeleted { get; set; } = "deleted@message";
    public const string MessageCleared = "cleared@message";

    /// <summary>
    /// 会话处置（移出/删除/隐藏/清空） default: disposed@session-unit
    /// </summary>
    public const string SessionUnitDisposed = "disposed@session-unit";

    // Transient AI events are deliberately separate from persisted message
    // commands. Clients render them in memory and only sync the final reply.
    public const string AiStreamStarted = "started@ai";
    public const string AiStreamDelta = "delta@ai";
    public const string AiStreamCompleted = "completed@ai";
    public const string AiStreamFailed = "failed@ai";

    // Transient typing indicator event.
    public const string SessionTyping = "typing@session";

    /// <summary>
    /// 我上线了 default: online@me
    /// </summary>
    public static string MeOnline { get; set; } = "online@me";

    /// <summary>
    /// 我下线了 default: offline@me
    /// </summary>
    public static string MeOffline { get; set; } = "offline@me";

    /// <summary>
    /// 好友上线了 default: online@friend
    /// </summary>
    public static string FriendOnline { get; set; } = "online@friend";

    /// <summary>
    /// 好友下线了 default: offline@friend
    /// </summary>
    public static string FriendOffline { get; set; } = "offline@friend";

    /// <summary>
    /// 踢出 default: kicked
    /// </summary>
    public static string Kicked { get; set; } = nameof(Kicked).ToLower();

    // 音视频通话瞬态信令事件（不落库，通过专用分布式事件定向投递）
    public const string CallInvited = "call.invited@rtc";
    public const string CallAccepted = "call.accepted@rtc";
    public const string CallRejected = "call.rejected@rtc";
    public const string CallCanceled = "call.canceled@rtc";
    public const string CallHandledElsewhere = "call.handled@rtc";
    public const string CallRoomUpdated = "call.room_updated@rtc";
    public const string CallRoomRotated = "call.room_rotated@rtc";
    public const string CallRecordingChanged = "call.recording_changed@rtc";
    public const string CallEnded = "call.ended@rtc";
    public const string LicenseRejected = "rejected@license";
    public const string LicenseWarning = "warning@license";

}
