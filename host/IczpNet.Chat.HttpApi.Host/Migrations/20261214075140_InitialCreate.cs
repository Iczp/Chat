using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IczpNet.Chat.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Chat_AiRun",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceMessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequesterSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LeaseOwner = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LeaseUntilTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastHeartbeatTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeadlineTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OutputMessageId = table.Column<long>(type: "bigint", nullable: true),
                    LastErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    LastErrorMessage = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_AiRun", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Article",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleType = table.Column<int>(type: "int", nullable: false),
                    EditorType = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CoverImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    Author = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    VisitsCount = table.Column<long>(type: "bigint", nullable: false),
                    OriginalUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", maxLength: 36, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Article", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_AttachmentProcessingResult",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageScope = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Container = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SourceSha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SourceFileSize = table.Column<long>(type: "bigint", nullable: false),
                    MediaType = table.Column<int>(type: "int", nullable: false),
                    OutputRole = table.Column<int>(type: "int", nullable: false),
                    RecipeHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    OutputStorageObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutputMimeType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    OutputSuffix = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    OutputFileSize = table.Column<long>(type: "bigint", nullable: true),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    LeaseOwner = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LeaseExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    NextRetryTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    LastVerifiedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_AttachmentProcessingResult", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_AttachmentProcessingWaiter",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessingResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    PrimaryBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutputRole = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CompletedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_AttachmentProcessingWaiter", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_BlobObject",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageScope = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Container = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StorageName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    MimeType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    RefCount = table.Column<long>(type: "bigint", nullable: false),
                    DeletingSince = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastVerifiedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_BlobObject", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_BlobReuseRecord",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourcePrimaryBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientUploadId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FileNameDigest = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PrimaryBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_BlobReuseRecord", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallCenterAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShopKeeperId = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<long>(type: "bigint", nullable: false),
                    AgentId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    QueuedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastActivityAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastActivityMessageId = table.Column<long>(type: "bigint", nullable: false),
                    CancelledThroughSessionSeq = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallCenterAssignment", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallCenterConfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShopKeeperId = table.Column<long>(type: "bigint", nullable: false),
                    DistributionStrategy = table.Column<int>(type: "int", nullable: false),
                    OverflowStrategy = table.Column<int>(type: "int", nullable: false),
                    MaxActiveConversations = table.Column<int>(type: "int", nullable: false),
                    ActiveTimeoutMinutes = table.Column<int>(type: "int", nullable: false),
                    RequireOnline = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallCenterConfiguration", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallIdempotencyRecord",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResultCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallIdempotencyRecord", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallParticipant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    IsActiveBusy = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    InviteRound = table.Column<int>(type: "int", nullable: false),
                    InviteNotifyState = table.Column<byte>(type: "tinyint", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    DeviceSessionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LiveKitParticipantSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RingExpireAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConnectExpireAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisconnectDeadlineAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastHeartbeatAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConnectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeftAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallParticipant", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecord",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallMode = table.Column<int>(type: "int", nullable: false),
                    MediaType = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    StateVersion = table.Column<long>(type: "bigint", nullable: false),
                    InitiatorUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HostUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorOwnerId = table.Column<long>(type: "bigint", nullable: false),
                    InitiatorDeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LiveKitRoomSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    BannerNotifyState = table.Column<byte>(type: "tinyint", nullable: false),
                    RingExpireAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastActiveAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NextCheckAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConnectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndReason = table.Column<int>(type: "int", nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false),
                    HadScreenShare = table.Column<bool>(type: "bit", nullable: false),
                    MaxParticipants = table.Column<int>(type: "int", nullable: false),
                    SummaryClientMessageId = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: false),
                    SummaryMessageId = table.Column<long>(type: "bigint", nullable: true),
                    SummaryDispatchStatus = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecord", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRoomLifecycle",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LiveKitRoomSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ActionState = table.Column<byte>(type: "tinyint", nullable: false),
                    RotationNotifyState = table.Column<byte>(type: "tinyint", nullable: false),
                    CloseReason = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    CreateDeadlineAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextRetryAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRoomLifecycle", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallWebhookEvent",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RoomSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    EventType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ProcessedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecordingPayload = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    RecordingNextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallWebhookEvent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ChatObjectType",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ObjectType = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    MaxDepth = table.Column<int>(type: "int", nullable: false),
                    IsHasChild = table.Column<bool>(type: "bit", nullable: false),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ChatObjectType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_EntryName",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    InputType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Help = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DefaultValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Regex = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    MaxLenth = table.Column<int>(type: "int", nullable: true),
                    MinLenth = table.Column<int>(type: "int", nullable: true),
                    MaxCount = table.Column<int>(type: "int", nullable: true),
                    MinCount = table.Column<int>(type: "int", nullable: true),
                    IsChoice = table.Column<bool>(type: "bit", nullable: false),
                    IsUniqued = table.Column<bool>(type: "bit", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_EntryName", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_EntryName_Chat_EntryName_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_EntryName",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_EventInbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MessageId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    EventName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EventData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    HandledTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    NextRetryTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_EventInbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_EventOutbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EventName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EventData = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_EventOutbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_HttpRequest",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    HttpMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Host = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Scheme = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Port = table.Column<int>(type: "int", nullable: false),
                    IsDefaultPort = table.Column<bool>(type: "bit", nullable: false),
                    Query = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Fragment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AbsolutePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Parameters = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Timeout = table.Column<int>(type: "int", nullable: false),
                    UserAgent = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Cookies = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Referer = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Headers = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    Message = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<long>(type: "bigint", nullable: false),
                    EndTime = table.Column<long>(type: "bigint", nullable: false),
                    ContentLength = table.Column<int>(type: "int", nullable: false),
                    Duration = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_HttpRequest", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageChange",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ChangeType = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageChange", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageChangeCursor",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LastAppliedMessageChangeId = table.Column<long>(type: "bigint", nullable: false),
                    IsInitialized = table.Column<bool>(type: "bit", nullable: false),
                    LastSyncTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageChangeCursor", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageContent", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageReportFact",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ReportType = table.Column<int>(type: "int", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageType = table.Column<int>(type: "int", nullable: false),
                    DateBucket = table.Column<long>(type: "bigint", nullable: false),
                    Delta = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AppliedBatchId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReportFact", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_PaymentPlatform",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_PaymentPlatform", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ScanCode",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true, comment: "条码类型"),
                    Content = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true, comment: "条码内容"),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true, comment: "设备ID"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "用户Id"),
                    ClientId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true, comment: "ClientId"),
                    Execution = table.Column<double>(type: "float", nullable: false, comment: "执行时间（毫秒）"),
                    HandlerCount = table.Column<int>(type: "int", nullable: false, comment: "处理器个数"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ScanCode", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ScheduledArticleMessage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InputJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LeaseUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ScheduledArticleMessage", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SecurityReport",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterChatObjectId = table.Column<long>(type: "bigint", nullable: true, comment: "举报人 ChatObjectId"),
                    ReporterSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "举报人 SessionUnitId"),
                    TargetType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, comment: "投诉目标类型：url / message / user"),
                    TargetContent = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false, comment: "投诉目标内容"),
                    MessageId = table.Column<long>(type: "bigint", nullable: true, comment: "关联消息ID"),
                    Reason = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, comment: "投诉原因"),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true, comment: "详细描述"),
                    Status = table.Column<int>(type: "int", nullable: false, comment: "处理状态：0=待审核, 1=已确认并封禁, 2=驳回/忽略"),
                    AuditRemark = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true, comment: "审核意见"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SecurityReport", x => x.Id);
                },
                comment: "违规投诉举报记录表");

            migrationBuilder.CreateTable(
                name: "Chat_ServerHost",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ActiveTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ServerHost", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionPermissionGroup",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParentId = table.Column<long>(type: "bigint", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionPermissionGroup", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionGroup_Chat_SessionPermissionGroup_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_SessionPermissionGroup",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitDisposal",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false, comment: "所属聊天对象ID"),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "会话单元ID"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "所属会话ID"),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true, comment: "对方聊天对象ID"),
                    DisposalType = table.Column<byte>(type: "tinyint", nullable: false, comment: "处置动作类型: 1=Remove, 2=Delete, 3=Hide, 4=ClearMessage"),
                    Reason = table.Column<byte>(type: "tinyint", nullable: false, comment: "处置原因细分"),
                    OperatorId = table.Column<long>(type: "bigint", nullable: true, comment: "操作执行人ID"),
                    ClearBeforeTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "历史消息可见性时间截断边界"),
                    ClearMaxMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "历史消息可见性最大 ID 截断边界"),
                    Description = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, comment: "附加说明"),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitDisposal", x => x.Id);
                },
                comment: "会话单元处置与删除记录");

            migrationBuilder.CreateTable(
                name: "Chat_SnowflakeNodeLease",
                columns: table => new
                {
                    WorkerId = table.Column<int>(type: "int", nullable: false),
                    OwnerInstance = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    LeaseEpoch = table.Column<long>(type: "bigint", nullable: false),
                    ReservedUntilUtcMs = table.Column<long>(type: "bigint", nullable: false),
                    LastHeartbeatUtcMs = table.Column<long>(type: "bigint", nullable: false),
                    IsReleased = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SnowflakeNodeLease", x => x.WorkerId);
                });

            migrationBuilder.CreateTable(
                name: "Chat_UrlSecurityRule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Host = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, comment: "域名模式"),
                    Level = table.Column<int>(type: "int", nullable: false, comment: "安全级别"),
                    Category = table.Column<int>(type: "int", nullable: false, comment: "风险分类"),
                    Reason = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true, comment: "拦截或放行原因说明"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用"),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "规则有效期至"),
                    HitCount = table.Column<long>(type: "bigint", nullable: false, comment: "命中计数"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_UrlSecurityRule", x => x.Id);
                },
                comment: "URL 域名安全风控规则表");

            migrationBuilder.CreateTable(
                name: "Chat_VideoGifPropagationOutbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceMessageId = table.Column<long>(type: "bigint", nullable: false),
                    VideoContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GifBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GifUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    NextRetryTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProcessedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_VideoGifPropagationOutbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_WalletBusiness",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BusinessType = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_WalletBusiness", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_WebhookDeliveryLog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    TargetId = table.Column<long>(type: "bigint", nullable: false),
                    DeliveryKey = table.Column<string>(type: "nvarchar(96)", maxLength: 96, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LeaseUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastHttpStatus = table.Column<int>(type: "int", nullable: true),
                    LastErrorCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_WebhookDeliveryLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Word",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsDirty = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Word", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Blob",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Container = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    MimeType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    UploaderChatObjectId = table.Column<long>(type: "bigint", nullable: true),
                    UploadSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploadSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ParentBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Role = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefCount = table.Column<int>(type: "int", nullable: false),
                    StorageObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Blob", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Blob_Chat_BlobObject_StorageObjectId",
                        column: x => x.StorageObjectId,
                        principalTable: "Chat_BlobObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingConsent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    RecordingSeq = table.Column<int>(type: "int", nullable: false),
                    CallParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    NoticeVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingConsent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingConsent_Chat_CallParticipant_CallParticipantId",
                        column: x => x.CallParticipantId,
                        principalTable: "Chat_CallParticipant",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecording",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomEpoch = table.Column<int>(type: "int", nullable: false),
                    RecordingSeq = table.Column<int>(type: "int", nullable: false),
                    RoomName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    RoomSid = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Trigger = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    EgressId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Bucket = table.Column<string>(type: "nvarchar(63)", maxLength: 63, nullable: false),
                    ObjectKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    DurationMilliseconds = table.Column<long>(type: "bigint", nullable: true),
                    MaxDurationSeconds = table.Column<int>(type: "int", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false),
                    RoomCloseGraceSeconds = table.Column<int>(type: "int", nullable: false),
                    NoticeVersion = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartDeadlineAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StopRequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishingSuspendedParticipantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastEgressUpdateNs = table.Column<long>(type: "bigint", nullable: false),
                    FailureCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecording", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecording_Chat_CallRecord_CallId",
                        column: x => x.CallId,
                        principalTable: "Chat_CallRecord",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ChatObjectCategory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChatObjectTypeId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ChatObjectCategory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectCategory_Chat_ChatObjectCategory_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_ChatObjectCategory",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectCategory_Chat_ChatObjectType_ChatObjectTypeId",
                        column: x => x.ChatObjectTypeId,
                        principalTable: "Chat_ChatObjectType",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_EntryValue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryNameId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsOption = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_EntryValue", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_EntryValue_Chat_EntryName_EntryNameId",
                        column: x => x.EntryNameId,
                        principalTable: "Chat_EntryName",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_HttpResponse",
                columns: table => new
                {
                    HttpRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_HttpResponse", x => x.HttpRequestId);
                    table.ForeignKey(
                        name: "FK_Chat_HttpResponse_Chat_HttpRequest_HttpRequestId",
                        column: x => x.HttpRequestId,
                        principalTable: "Chat_HttpRequest",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_ScanHandler",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScanCodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, comment: "Action"),
                    Handler = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, comment: "条码类型"),
                    HandlerFullName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Execution = table.Column<double>(type: "float", nullable: false, comment: "执行时间（毫秒）"),
                    Message = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, comment: "消息"),
                    Result = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true, comment: "处理结果"),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ScanHandler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_ScanHandler_Chat_ScanCode_ScanCodeId",
                        column: x => x.ScanCodeId,
                        principalTable: "Chat_ScanCode",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Connection",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ServerHostId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChatObjects = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IpAddress = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    BrowserInfo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DeviceInfo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ActiveTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Connection", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Connection_Chat_ServerHost_ServerHostId",
                        column: x => x.ServerHostId,
                        principalTable: "Chat_ServerHost",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionPermissionDefinition",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    GroupId = table.Column<long>(type: "bigint", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DefaultValue = table.Column<long>(type: "bigint", nullable: false),
                    MaxValue = table.Column<long>(type: "bigint", nullable: false),
                    MinValue = table.Column<long>(type: "bigint", nullable: false),
                    Sorting = table.Column<long>(type: "bigint", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionPermissionDefinition", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionDefinition_Chat_SessionPermissionGroup_GroupId",
                        column: x => x.GroupId,
                        principalTable: "Chat_SessionPermissionGroup",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_BlobContent",
                columns: table => new
                {
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_BlobContent", x => x.BlobId);
                    table.ForeignKey(
                        name: "FK_Chat_BlobContent_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingPlaybackGrant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallRecordingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingPlaybackGrant", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingPlaybackGrant_Chat_CallRecording_CallRecordingId",
                        column: x => x.CallRecordingId,
                        principalTable: "Chat_CallRecording",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_CallRecordingShare",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CallRecordingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeliveryAttempts = table.Column<int>(type: "int", nullable: false),
                    DeliveryError = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_CallRecordingShare", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_CallRecordingShare_Chat_CallRecording_CallRecordingId",
                        column: x => x.CallRecordingId,
                        principalTable: "Chat_CallRecording",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ArticleMessage",
                columns: table => new
                {
                    ArticleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ArticleMessage", x => new { x.MessageId, x.ArticleId });
                    table.ForeignKey(
                        name: "FK_Chat_ArticleMessage_Chat_Article_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Chat_Article",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_BlobMessageRef",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_BlobMessageRef", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_BlobMessageRef_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Box",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true, comment: "名称"),
                    Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true, comment: "说明"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Box", x => x.Id);
                },
                comment: "会话盒子");

            migrationBuilder.CreateTable(
                name: "Chat_ChatObject",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaxMessageAutoId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NameSpelling = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    NameSpellingAbbreviation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Gender = table.Column<int>(type: "int", nullable: false),
                    Thumbnail = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Portrait = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ObjectType = table.Column<int>(type: "int", nullable: true),
                    VerificationMethod = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsDeveloper = table.Column<bool>(type: "bit", nullable: false),
                    ChatObjectTypeId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    MottoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ParentId = table.Column<long>(type: "bigint", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ChatObject", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_ChatObject_Chat_ChatObjectType_ChatObjectTypeId",
                        column: x => x.ChatObjectTypeId,
                        principalTable: "Chat_ChatObjectType",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ChatObject_Chat_ChatObject_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_ChatObjectCategoryUnit",
                columns: table => new
                {
                    ChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ChatObjectCategoryUnit", x => new { x.ChatObjectId, x.CategoryId });
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectCategoryUnit_Chat_ChatObjectCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Chat_ChatObjectCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectCategoryUnit_Chat_ChatObject_ChatObjectId",
                        column: x => x.ChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ChatObjectEntryValue",
                columns: table => new
                {
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    EntryValueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ChatObjectEntryValue", x => new { x.OwnerId, x.EntryValueId });
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectEntryValue_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ChatObjectEntryValue_Chat_EntryValue_EntryValueId",
                        column: x => x.EntryValueId,
                        principalTable: "Chat_EntryValue",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ClientConfig",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true, comment: "DeviceId"),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Platform = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true, comment: "Platform"),
                    Title = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    DataType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Value = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ClientConfig", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_ClientConfig_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_ConnectionChatObject",
                columns: table => new
                {
                    ConnectionId = table.Column<string>(type: "nvarchar(64)", nullable: false),
                    ChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ConnectionChatObject", x => new { x.ChatObjectId, x.ConnectionId });
                    table.ForeignKey(
                        name: "FK_Chat_ConnectionChatObject_Chat_ChatObject_ChatObjectId",
                        column: x => x.ChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ConnectionChatObject_Chat_Connection_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Chat_Connection",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_ContactTag",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Index = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ContactTag", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_ContactTag_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Developer",
                columns: table => new
                {
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    Token = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "Token"),
                    EncodingAesKey = table.Column<string>(type: "nvarchar(43)", maxLength: 43, nullable: true, comment: "EncodingAesKey"),
                    PostUrl = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, comment: "开发者设置的Url"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用开发者"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Developer", x => x.OwnerId);
                    table.ForeignKey(
                        name: "FK_Chat_Developer_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                },
                comment: "开发者");

            migrationBuilder.CreateTable(
                name: "Chat_InvitationCode",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, comment: "标题"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "邀请码"),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: false, comment: "过期时间"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true, comment: "所属聊天对象"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否可用"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_InvitationCode", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_InvitationCode_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Menu",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    Event = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Args = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ClickCount = table.Column<long>(type: "bigint", nullable: false),
                    ClickUsersCount = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Menu", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Menu_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Menu_Chat_Menu_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_Menu",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_ArticleContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArticleType = table.Column<int>(type: "int", nullable: false),
                    EditorType = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CoverImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    Author = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    VisitsCount = table.Column<long>(type: "bigint", nullable: false),
                    OriginalUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatorUserId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_ArticleContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_ArticleContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_CmdContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cmd = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_CmdContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_CmdContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_ContactsContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Portrait = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ObjectType = table.Column<int>(type: "int", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Remark = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_ContactsContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_ContactsContent_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_ContactsContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_FileContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Size = table.Column<long>(type: "bigint", nullable: true),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_FileContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_FileContent_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_FileContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_HistoryContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_HistoryContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_HistoryContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_HtmlContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditorType = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    OriginalUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_HtmlContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_HtmlContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_ImageContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ThumbnailBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OriginalBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OriginalUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ActionUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThumbnailUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThumbnailActionUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Orientation = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    Qrcode = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Profile = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Size = table.Column<long>(type: "bigint", nullable: true),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_ImageContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_ImageContent_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_ImageContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_LinkContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Image = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IssuerName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IssuerIcon = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_LinkContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_LinkContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_LocationContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Image = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Latitude = table.Column<float>(type: "real", nullable: false),
                    Longitude = table.Column<float>(type: "real", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_LocationContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_LocationContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_RedEnvelopeContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    GrantMode = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_RedEnvelopeContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_RedEnvelopeContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_SoundContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Path = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Time = table.Column<int>(type: "int", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_SoundContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_SoundContent_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_SoundContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_TemplateContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TemplateVersion = table.Column<int>(type: "int", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    FallbackText = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_TemplateContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_TemplateContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_TextContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_TextContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_TextContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_Template_VideoContent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SnapshotThumbnailBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GifBlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Width = table.Column<int>(type: "int", nullable: true),
                    Height = table.Column<int>(type: "int", nullable: true),
                    Size = table.Column<long>(type: "bigint", nullable: true),
                    SnapshotUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SnapshotThumbnailUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ImageWidth = table.Column<int>(type: "int", nullable: true),
                    ImageHeight = table.Column<int>(type: "int", nullable: true),
                    ImageSize = table.Column<int>(type: "int", nullable: true),
                    Duration = table.Column<int>(type: "int", nullable: true),
                    GifUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    BlobId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Suffix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_Template_VideoContent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_VideoContent_Chat_Blob_BlobId",
                        column: x => x.BlobId,
                        principalTable: "Chat_Blob",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Template_VideoContent_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Motto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Motto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Motto_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_QrCode",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, comment: "唯一短码"),
                    Scene = table.Column<int>(type: "int", nullable: false, comment: "二维码场景类型"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, comment: "标题"),
                    Content = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true, comment: "二维码内容"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true, comment: "所属聊天对象Id"),
                    OwnerObjectType = table.Column<int>(type: "int", nullable: true, comment: "所属聊天对象类型"),
                    InviterId = table.Column<long>(type: "bigint", nullable: true, comment: "邀请人聊天对象Id"),
                    IsPermanent = table.Column<bool>(type: "bit", nullable: false, comment: "是否永久有效"),
                    ExpireDays = table.Column<int>(type: "int", nullable: true, comment: "有效天数"),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "过期时间"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否可用"),
                    MaxUseCount = table.Column<int>(type: "int", nullable: true, comment: "最大使用次数"),
                    UsedCount = table.Column<int>(type: "int", nullable: false, comment: "已使用次数"),
                    PayloadJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true, comment: "扩展业务载荷JSON"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_QrCode", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_QrCode_Chat_ChatObject_InviterId",
                        column: x => x.InviterId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_QrCode_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Wallet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    AvailableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "可用金额"),
                    LockAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "冻结金额"),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "总金额=可用金额+冻结金额"),
                    Password = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "密码"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    IsLocked = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Wallet", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Wallet_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessageTemplateDefinition",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Visibility = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    PublishedVersion = table.Column<int>(type: "int", nullable: true),
                    DraftJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessageTemplateDefinition", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatMessageTemplateDefinition_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_RedEnvelopeUnit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RedEnvelopeContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsTop = table.Column<bool>(type: "bit", nullable: false),
                    IsOwned = table.Column<bool>(type: "bit", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    OwnedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RollbackTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_RedEnvelopeUnit", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_RedEnvelopeUnit_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_RedEnvelopeUnit_Chat_Message_Template_RedEnvelopeContent_RedEnvelopeContentId",
                        column: x => x.RedEnvelopeContentId,
                        principalTable: "Chat_Message_Template_RedEnvelopeContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_TextContentWord",
                columns: table => new
                {
                    TextContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_TextContentWord", x => new { x.TextContentId, x.WordId });
                    table.ForeignKey(
                        name: "FK_Chat_TextContentWord_Chat_Message_Template_TextContent_TextContentId",
                        column: x => x.TextContentId,
                        principalTable: "Chat_Message_Template_TextContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_TextContentWord_Chat_Word_WordId",
                        column: x => x.WordId,
                        principalTable: "Chat_Word",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_WalletRecorder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AutoId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "钱包Id"),
                    BusinessId = table.Column<string>(type: "nvarchar(450)", nullable: true, comment: "钱包业务Id"),
                    BusinessType = table.Column<int>(type: "int", nullable: false),
                    AvailableAmountBeforeChange = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "变化前-可用金额"),
                    TotalAmountBeforeChange = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "变化前-总金额"),
                    LockAmountBeforeChange = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "变化前-冻结金额"),
                    AvailableAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "可用金额"),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "总金额"),
                    LockAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "冻结金额"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "变更金额"),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "说明"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_WalletRecorder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_WalletRecorder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletRecorder_Chat_WalletBusiness_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Chat_WalletBusiness",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletRecorder_Chat_Wallet_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Chat_Wallet",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChatMessageTemplateRevision",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    DefinitionJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DefinitionHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessageTemplateRevision", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatMessageTemplateRevision_ChatMessageTemplateDefinition_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "ChatMessageTemplateDefinition",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_WalletOrder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderNo = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    WalletId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "钱包Id"),
                    BusinessId = table.Column<string>(type: "nvarchar(450)", nullable: false, comment: "钱包业务Id"),
                    BusinessType = table.Column<int>(type: "int", nullable: false),
                    RecorderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BusinessTypeName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "标题"),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "说明"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false, comment: "变更金额"),
                    Status = table.Column<int>(type: "int", nullable: false, comment: "订单状态"),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "到期时间"),
                    IsExpired = table.Column<bool>(type: "bit", nullable: false, comment: "是否到期"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否有效"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_WalletOrder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_WalletOrder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletOrder_Chat_WalletBusiness_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Chat_WalletBusiness",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_WalletOrder_Chat_WalletRecorder_RecorderId",
                        column: x => x.RecorderId,
                        principalTable: "Chat_WalletRecorder",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletOrder_Chat_Wallet_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Chat_Wallet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_WalletRequest",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", maxLength: 64, nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    WalletRecorderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletBusinessId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PaymentPlatformId = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    Descripton = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsPosting = table.Column<bool>(type: "bit", nullable: false),
                    PostDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_WalletRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_WalletRequest_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_WalletRequest_Chat_PaymentPlatform_PaymentPlatformId",
                        column: x => x.PaymentPlatformId,
                        principalTable: "Chat_PaymentPlatform",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletRequest_Chat_WalletBusiness_WalletBusinessId",
                        column: x => x.WalletBusinessId,
                        principalTable: "Chat_WalletBusiness",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_WalletRequest_Chat_WalletRecorder_WalletRecorderId",
                        column: x => x.WalletRecorderId,
                        principalTable: "Chat_WalletRecorder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_DeletedCounter",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_DeletedCounter", x => x.MessageId);
                });

            migrationBuilder.CreateTable(
                name: "Chat_DeletedRecorder",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_DeletedRecorder", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_DeletedRecorder_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_DeletedRecorder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_FavoritedCounter",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_FavoritedCounter", x => x.MessageId);
                });

            migrationBuilder.CreateTable(
                name: "Chat_FavoritedRecorder",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    MessageType = table.Column<int>(type: "int", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_FavoritedRecorder", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_FavoritedRecorder_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_FavoritedRecorder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Follow",
                columns: table => new
                {
                    OwnerSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    OwnerType = table.Column<int>(type: "int", nullable: true),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DestinationType = table.Column<int>(type: "int", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Follow", x => new { x.OwnerSessionUnitId, x.DestinationSessionUnitId });
                    table.ForeignKey(
                        name: "FK_Chat_Follow_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_Follow_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_HistoryMessage",
                columns: table => new
                {
                    HistoryContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_HistoryMessage", x => new { x.MessageId, x.HistoryContentId });
                    table.ForeignKey(
                        name: "FK_Chat_HistoryMessage_Chat_Message_Template_HistoryContent_HistoryContentId",
                        column: x => x.HistoryContentId,
                        principalTable: "Chat_Message_Template_HistoryContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    MessageChangeId = table.Column<long>(type: "bigint", nullable: true),
                    EntityVersion = table.Column<int>(type: "int", nullable: false, comment: "实体版本"),
                    ShortId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true, comment: "ShortId"),
                    ClientMessageId = table.Column<string>(type: "nvarchar(26)", maxLength: 26, nullable: true, comment: "ClientMessageId"),
                    SessionKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "SessionKey"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "会话Id"),
                    SessionSeq = table.Column<long>(type: "bigint", nullable: false, comment: "当前消息在会话内的序号"),
                    ReceiverSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "接收人会话单元Id(私有消息)"),
                    SessionUnitCount = table.Column<int>(type: "int", nullable: false, comment: "会话单元数量"),
                    Provider = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "提供者"),
                    SenderId = table.Column<long>(type: "bigint", nullable: true, comment: "发送者"),
                    SenderType = table.Column<int>(type: "int", nullable: true, comment: "发送者类型"),
                    ReceiverId = table.Column<long>(type: "bigint", nullable: true, comment: "接收者"),
                    ReceiverType = table.Column<int>(type: "int", nullable: true, comment: "接收者类型"),
                    Channel = table.Column<int>(type: "int", nullable: false, comment: "消息通道"),
                    MessageType = table.Column<int>(type: "int", nullable: false, comment: "消息类型"),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true, comment: "ContentJson"),
                    KeyName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "扩展（键名）根据业务自义"),
                    KeyValue = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true, comment: "扩展（键值）根据业务自义"),
                    IsRollbacked = table.Column<bool>(type: "bit", nullable: false, comment: "是否撤回"),
                    IsPrivate = table.Column<bool>(type: "bit", nullable: false, comment: "私有消息(只有发送人[senderId]和接收人[receiverId]才能看)"),
                    IsScoped = table.Column<bool>(type: "bit", nullable: false, comment: "指定范围"),
                    RollbackTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "撤回消息时间"),
                    Size = table.Column<long>(type: "bigint", nullable: false, comment: "消息大小kb"),
                    SenderSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "发送人会话单元Id"),
                    SenderFollowerIds = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: true, comment: "发送人的关注者(粉丝)"),
                    FollowerCount = table.Column<int>(type: "int", nullable: false, comment: "关注数量"),
                    ForwardMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "转发来源Id(转发才有)"),
                    ForwardCount = table.Column<long>(type: "bigint", nullable: false, comment: "被转发次数"),
                    ForwardDepth = table.Column<long>(type: "bigint", nullable: false, comment: "转发层级 0:不是转发"),
                    ForwardPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, comment: "转发层级"),
                    QuoteMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "引用来源Id(引用才有)"),
                    QuoteCount = table.Column<long>(type: "bigint", nullable: false, comment: "被引用次数"),
                    QuoteDepth = table.Column<long>(type: "bigint", nullable: false, comment: "引用层级 0:不是引用"),
                    QuotePath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, comment: "引用层级"),
                    IsRemindAll = table.Column<bool>(type: "bit", nullable: false, comment: "@所有人 Remind Everyone "),
                    ReminderType = table.Column<int>(type: "int", nullable: true, comment: "提醒器类型"),
                    MessageContentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_ChatObject_ReceiverId",
                        column: x => x.ReceiverId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_ChatObject_SenderId",
                        column: x => x.SenderId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_MessageChange_MessageChangeId",
                        column: x => x.MessageChangeId,
                        principalTable: "Chat_MessageChange",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_MessageContent_MessageContentId",
                        column: x => x.MessageContentId,
                        principalTable: "Chat_MessageContent",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_Message_ForwardMessageId",
                        column: x => x.ForwardMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Message_Chat_Message_QuoteMessageId",
                        column: x => x.QuoteMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_ArticleContent",
                columns: table => new
                {
                    ArticleContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_ArticleContent", x => new { x.ArticleContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ArticleContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ArticleContent_Chat_Message_Template_ArticleContent_ArticleContentListId",
                        column: x => x.ArticleContentListId,
                        principalTable: "Chat_Message_Template_ArticleContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_CmdContent",
                columns: table => new
                {
                    CmdContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_CmdContent", x => new { x.CmdContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_CmdContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_CmdContent_Chat_Message_Template_CmdContent_CmdContentListId",
                        column: x => x.CmdContentListId,
                        principalTable: "Chat_Message_Template_CmdContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_ContactsContent",
                columns: table => new
                {
                    ContactsContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_ContactsContent", x => new { x.ContactsContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ContactsContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ContactsContent_Chat_Message_Template_ContactsContent_ContactsContentListId",
                        column: x => x.ContactsContentListId,
                        principalTable: "Chat_Message_Template_ContactsContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_FileContent",
                columns: table => new
                {
                    FileContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_FileContent", x => new { x.FileContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_FileContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_FileContent_Chat_Message_Template_FileContent_FileContentListId",
                        column: x => x.FileContentListId,
                        principalTable: "Chat_Message_Template_FileContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_HistoryContent",
                columns: table => new
                {
                    HistoryContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_HistoryContent", x => new { x.HistoryContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_HistoryContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_HistoryContent_Chat_Message_Template_HistoryContent_HistoryContentListId",
                        column: x => x.HistoryContentListId,
                        principalTable: "Chat_Message_Template_HistoryContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_HtmlContent",
                columns: table => new
                {
                    HtmlContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_HtmlContent", x => new { x.HtmlContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_HtmlContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_HtmlContent_Chat_Message_Template_HtmlContent_HtmlContentListId",
                        column: x => x.HtmlContentListId,
                        principalTable: "Chat_Message_Template_HtmlContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_ImageContent",
                columns: table => new
                {
                    ImageContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_ImageContent", x => new { x.ImageContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ImageContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_ImageContent_Chat_Message_Template_ImageContent_ImageContentListId",
                        column: x => x.ImageContentListId,
                        principalTable: "Chat_Message_Template_ImageContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_LinkContent",
                columns: table => new
                {
                    LinkContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_LinkContent", x => new { x.LinkContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_LinkContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_LinkContent_Chat_Message_Template_LinkContent_LinkContentListId",
                        column: x => x.LinkContentListId,
                        principalTable: "Chat_Message_Template_LinkContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_LocationContent",
                columns: table => new
                {
                    LocationContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageListId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_LocationContent", x => new { x.LocationContentListId, x.MessageListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_LocationContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_LocationContent_Chat_Message_Template_LocationContent_LocationContentListId",
                        column: x => x.LocationContentListId,
                        principalTable: "Chat_Message_Template_LocationContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_RedEnvelopeContent",
                columns: table => new
                {
                    MessageListId = table.Column<long>(type: "bigint", nullable: false),
                    RedEnvelopeContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_RedEnvelopeContent", x => new { x.MessageListId, x.RedEnvelopeContentListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_RedEnvelopeContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_RedEnvelopeContent_Chat_Message_Template_RedEnvelopeContent_RedEnvelopeContentListId",
                        column: x => x.RedEnvelopeContentListId,
                        principalTable: "Chat_Message_Template_RedEnvelopeContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_SoundContent",
                columns: table => new
                {
                    MessageListId = table.Column<long>(type: "bigint", nullable: false),
                    SoundContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_SoundContent", x => new { x.MessageListId, x.SoundContentListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_SoundContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_SoundContent_Chat_Message_Template_SoundContent_SoundContentListId",
                        column: x => x.SoundContentListId,
                        principalTable: "Chat_Message_Template_SoundContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_TemplateContent",
                columns: table => new
                {
                    MessageListId = table.Column<long>(type: "bigint", nullable: false),
                    TemplateContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_TemplateContent", x => new { x.MessageListId, x.TemplateContentListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_TemplateContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_TemplateContent_Chat_Message_Template_TemplateContent_TemplateContentListId",
                        column: x => x.TemplateContentListId,
                        principalTable: "Chat_Message_Template_TemplateContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_TextContent",
                columns: table => new
                {
                    MessageListId = table.Column<long>(type: "bigint", nullable: false),
                    TextContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_TextContent", x => new { x.MessageListId, x.TextContentListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_TextContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_TextContent_Chat_Message_Template_TextContent_TextContentListId",
                        column: x => x.TextContentListId,
                        principalTable: "Chat_Message_Template_TextContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Message_MapTo_VideoContent",
                columns: table => new
                {
                    MessageListId = table.Column<long>(type: "bigint", nullable: false),
                    VideoContentListId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Message_MapTo_VideoContent", x => new { x.MessageListId, x.VideoContentListId });
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_VideoContent_Chat_Message_MessageListId",
                        column: x => x.MessageListId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_Message_MapTo_VideoContent_Chat_Message_Template_VideoContent_VideoContentListId",
                        column: x => x.VideoContentListId,
                        principalTable: "Chat_Message_Template_VideoContent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageWord",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    WordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageWord", x => new { x.MessageId, x.WordId });
                    table.ForeignKey(
                        name: "FK_Chat_MessageWord_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_MessageWord_Chat_Word_WordId",
                        column: x => x.WordId,
                        principalTable: "Chat_Word",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_OpenedCounter",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_OpenedCounter", x => x.MessageId);
                    table.ForeignKey(
                        name: "FK_Chat_OpenedCounter_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ReadedCounter",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ReadedCounter", x => x.MessageId);
                    table.ForeignKey(
                        name: "FK_Chat_ReadedCounter_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Session",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true, comment: "SessionKey"),
                    Channel = table.Column<int>(type: "int", nullable: false, comment: "Channel"),
                    Title = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, comment: "Description"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true, comment: "Owner"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    FirstMessageId = table.Column<long>(type: "bigint", nullable: true),
                    LastMessageId = table.Column<long>(type: "bigint", nullable: true),
                    LastMessageSeq = table.Column<long>(type: "bigint", nullable: false, comment: "当前会话最后分配的消息序号"),
                    IsEnableSetImmersed = table.Column<bool>(type: "bit", nullable: false, comment: "是否可以设置为'免打扰'"),
                    MessageTotalCount = table.Column<int>(type: "int", nullable: false, comment: "消息总数量"),
                    MessageTotalCountUpdateTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "更新消息总数量时间"),
                    IsAllMuted = table.Column<bool>(type: "bit", nullable: false, comment: "全员禁言"),
                    InvitePolicy = table.Column<int>(type: "int", nullable: false, comment: "群邀请策略"),
                    AllowJoinChannels = table.Column<int>(type: "int", nullable: false, comment: "允许的入群渠道"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Session", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_Session_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Session_Chat_Message_FirstMessageId",
                        column: x => x.FirstMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_Session_Chat_Message_LastMessageId",
                        column: x => x.LastMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageReportDay",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "会话Id"),
                    MessageType = table.Column<int>(type: "int", nullable: false, comment: "消息类型"),
                    DateBucket = table.Column<long>(type: "bigint", nullable: false, comment: "日期(数字)"),
                    Count = table.Column<long>(type: "bigint", nullable: false, comment: "数量"),
                    AppliedThroughBatchId = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReportDay", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_MessageReportDay_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageReportHour",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "会话Id"),
                    MessageType = table.Column<int>(type: "int", nullable: false, comment: "消息类型"),
                    DateBucket = table.Column<long>(type: "bigint", nullable: false, comment: "日期(数字)"),
                    Count = table.Column<long>(type: "bigint", nullable: false, comment: "数量"),
                    AppliedThroughBatchId = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReportHour", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_MessageReportHour_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageReportMonth",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "会话Id"),
                    MessageType = table.Column<int>(type: "int", nullable: false, comment: "消息类型"),
                    DateBucket = table.Column<long>(type: "bigint", nullable: false, comment: "日期(数字)"),
                    Count = table.Column<long>(type: "bigint", nullable: false, comment: "数量"),
                    AppliedThroughBatchId = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReportMonth", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_MessageReportMonth_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionOrganization",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParentId = table.Column<long>(type: "bigint", nullable: true),
                    FullPath = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FullPathName = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    ChildrenCount = table.Column<int>(type: "int", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionOrganization", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionOrganization_Chat_SessionOrganization_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Chat_SessionOrganization",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionOrganization_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionRole",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    PermissionCount = table.Column<int>(type: "int", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionRole", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionRole_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionTag",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionTag", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionTag_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "用户Id"),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, comment: "会话Id"),
                    BoxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "会话盒子Id"),
                    Key = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DestinationObjectType = table.Column<int>(type: "int", nullable: true),
                    OwnerObjectType = table.Column<int>(type: "int", nullable: true),
                    LastMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "最后一条消息Id"),
                    PublicBadge = table.Column<int>(type: "int", nullable: false, comment: "消息角标,包含了私有消息 PrivateBadge (未读消息数量)"),
                    PrivateBadge = table.Column<int>(type: "int", nullable: false, comment: "私有消息角标(未读消息数量)"),
                    RemindAllCount = table.Column<int>(type: "int", nullable: false, comment: "提醒器数量(@所有人)"),
                    RemindMeCount = table.Column<int>(type: "int", nullable: false, comment: "提醒器数量(@我)"),
                    FollowingCount = table.Column<int>(type: "int", nullable: false, comment: "特别关注数量"),
                    Sorting = table.Column<double>(type: "float", nullable: false, comment: "置顶(排序)"),
                    Ticks = table.Column<double>(type: "float", nullable: false, comment: "时间"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnit", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnit_Chat_Box_BoxId",
                        column: x => x.BoxId,
                        principalTable: "Chat_Box",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnit_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnit_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnit_Chat_Message_LastMessageId",
                        column: x => x.LastMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnit_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionOrganizationRole",
                columns: table => new
                {
                    SessionOrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    SessionRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionOrganizationRole", x => new { x.SessionOrganizationId, x.SessionRoleId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionOrganizationRole_Chat_SessionOrganization_SessionOrganizationId",
                        column: x => x.SessionOrganizationId,
                        principalTable: "Chat_SessionOrganization",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionOrganizationRole_Chat_SessionRole_SessionRoleId",
                        column: x => x.SessionRoleId,
                        principalTable: "Chat_SessionRole",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionPermissionRoleGrant",
                columns: table => new
                {
                    DefinitionId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionPermissionRoleGrant", x => new { x.DefinitionId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionRoleGrant_Chat_SessionPermissionDefinition_DefinitionId",
                        column: x => x.DefinitionId,
                        principalTable: "Chat_SessionPermissionDefinition",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionRoleGrant_Chat_SessionRole_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Chat_SessionRole",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_MessageFollower",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageFollower", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_MessageFollower_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_MessageFollower_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                },
                comment: "消息关注者");

            migrationBuilder.CreateTable(
                name: "Chat_MessageReminder",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ReminderType = table.Column<int>(type: "int", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_MessageReminder", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_MessageReminder_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_MessageReminder_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_OpenedRecorder",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_OpenedRecorder", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_OpenedRecorder_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_OpenedRecorder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_OpenedRecorder_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_OpenedRecorder_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_ReadedRecorder",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_ReadedRecorder", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_ReadedRecorder_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ReadedRecorder_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_ReadedRecorder_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_ReadedRecorder_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_Scoped",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_Scoped", x => new { x.SessionUnitId, x.MessageId });
                    table.ForeignKey(
                        name: "FK_Chat_Scoped_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Chat_Scoped_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionPermissionUnitGrant",
                columns: table => new
                {
                    DefinitionId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionPermissionUnitGrant", x => new { x.DefinitionId, x.SessionUnitId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionUnitGrant_Chat_SessionPermissionDefinition_DefinitionId",
                        column: x => x.DefinitionId,
                        principalTable: "Chat_SessionPermissionDefinition",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionPermissionUnitGrant_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionRequest",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    DestinationId = table.Column<long>(type: "bigint", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RequestMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsHandled = table.Column<bool>(type: "bit", nullable: false),
                    IsAgreed = table.Column<bool>(type: "bit", nullable: true),
                    HandleMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    HandleTime = table.Column<DateTime>(type: "datetime2", maxLength: 200, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    HandlerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsExpired = table.Column<bool>(type: "bit", nullable: false),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionRequest_Chat_ChatObject_DestinationId",
                        column: x => x.DestinationId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionRequest_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionRequest_Chat_SessionUnit_HandlerId",
                        column: x => x.HandlerId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitContactTag",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitContactTag", x => new { x.SessionUnitId, x.TagId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitContactTag_Chat_ContactTag_TagId",
                        column: x => x.TagId,
                        principalTable: "Chat_ContactTag",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitContactTag_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitCounter",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastMessageId = table.Column<long>(type: "bigint", nullable: true),
                    PublicBadge = table.Column<int>(type: "int", nullable: false),
                    PrivateBadge = table.Column<int>(type: "int", nullable: false),
                    RemindAllCount = table.Column<int>(type: "int", nullable: false),
                    RemindMeCount = table.Column<int>(type: "int", nullable: false),
                    FollowingCount = table.Column<int>(type: "int", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false, comment: "创建时间"),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "修改时间"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitCounter", x => x.SessionUnitId);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitCounter_Chat_Message_LastMessageId",
                        column: x => x.LastMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitCounter_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitEntryValue",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryValueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitEntryValue", x => new { x.SessionUnitId, x.EntryValueId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitEntryValue_Chat_EntryValue_EntryValueId",
                        column: x => x.EntryValueId,
                        principalTable: "Chat_EntryValue",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitEntryValue_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitMessage",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    IsOpened = table.Column<bool>(type: "bit", nullable: false),
                    IsFavorited = table.Column<bool>(type: "bit", nullable: false),
                    IsFollowing = table.Column<bool>(type: "bit", nullable: false),
                    IsRemindMe = table.Column<bool>(type: "bit", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitMessage", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitMessage_Chat_ChatObject_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitMessage_Chat_Message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitMessage_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitMessage_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitOrganization",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionOrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitOrganization", x => new { x.SessionUnitId, x.SessionOrganizationId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitOrganization_Chat_SessionOrganization_SessionOrganizationId",
                        column: x => x.SessionOrganizationId,
                        principalTable: "Chat_SessionOrganization",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitOrganization_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitRole",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitRole", x => new { x.SessionUnitId, x.SessionRoleId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitRole_Chat_SessionRole_SessionRoleId",
                        column: x => x.SessionRoleId,
                        principalTable: "Chat_SessionRole",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitRole_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitSetting",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReadMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "已读的消息"),
                    ClearBadgeSessionSeq = table.Column<long>(type: "bigint", nullable: true),
                    CounterVersion = table.Column<long>(type: "bigint", nullable: false),
                    BadgeAppliedSeq = table.Column<long>(type: "bigint", nullable: false),
                    PeerReadMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "对方已读的消息"),
                    LastSendMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "最后发言的消息"),
                    StartMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "显示开始消息Id"),
                    EndMessageId = table.Column<long>(type: "bigint", nullable: true, comment: "显示结束消息Id"),
                    LastSendTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "最后发言时间"),
                    HistoryFristTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "查看历史消息起始时间,为null时则不限"),
                    HistoryLastTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "查看历史消息截止时间,为null时则不限"),
                    ClearTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "清除历史消息最后时间,为null时则不限"),
                    RemoveTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "不显示消息会话(不退群,不删除消息)"),
                    MemberName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "会话内的名称"),
                    Rename = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "备注名称"),
                    MemberNameSpelling = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true, comment: "会话内的名称拼音"),
                    MemberNameSpellingAbbreviation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "会话内的名称拼音简写"),
                    RenameSpelling = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true, comment: "备注拼音简写"),
                    RenameSpellingAbbreviation = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true, comment: "备注拼音简写"),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, comment: "备注其他"),
                    IsContacts = table.Column<bool>(type: "bit", nullable: false, comment: "是否保存通讯录"),
                    IsImmersed = table.Column<bool>(type: "bit", nullable: false, comment: "消息免打扰，默认为 false"),
                    IsShowMemberName = table.Column<bool>(type: "bit", nullable: false, comment: "是否显示成员名称"),
                    IsShowReaded = table.Column<bool>(type: "bit", nullable: false, comment: "是否显示已读"),
                    IsStatic = table.Column<bool>(type: "bit", nullable: false, comment: "是否固定成员"),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false, comment: "是否公有成员"),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false, comment: "是否可见的"),
                    IsDisplay = table.Column<bool>(type: "bit", nullable: false, comment: "是否显示"),
                    IsInputEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否启用输入框"),
                    IsHideBadge = table.Column<bool>(type: "bit", nullable: false, comment: "是否隐藏角标"),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, comment: "是否可用"),
                    BackgroundImage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true, comment: "聊天背景，默认为 null"),
                    JoinWay = table.Column<int>(type: "int", nullable: true, comment: "加入方式"),
                    JoinTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "加入时间"),
                    IsCreator = table.Column<bool>(type: "bit", nullable: false, comment: "是否创建者（群主等）"),
                    InviterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "邀请人"),
                    IsKilled = table.Column<bool>(type: "bit", nullable: false, comment: "删除会话(退出群等)，但是不删除会话(用于查看历史消息)"),
                    KillType = table.Column<int>(type: "int", nullable: true, comment: "删除渠道"),
                    KillTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "删除会话时间"),
                    KillerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true, comment: "删除人Id"),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false, comment: "创建时间"),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "修改时间"),
                    MuteExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "禁言过期时间，为空则不禁言"),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitSetting", x => x.SessionUnitId);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Message_EndMessageId",
                        column: x => x.EndMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Message_LastSendMessageId",
                        column: x => x.LastSendMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Message_PeerReadMessageId",
                        column: x => x.PeerReadMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Message_ReadMessageId",
                        column: x => x.ReadMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Message_StartMessageId",
                        column: x => x.StartMessageId,
                        principalTable: "Chat_Message",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_SessionUnit_InviterId",
                        column: x => x.InviterId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_SessionUnit_KillerId",
                        column: x => x.KillerId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitSetting_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id");
                },
                comment: "会话设置");

            migrationBuilder.CreateTable(
                name: "Chat_SessionUnitTag",
                columns: table => new
                {
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionTagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chat_SessionUnitTag", x => new { x.SessionUnitId, x.SessionTagId });
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitTag_Chat_SessionTag_SessionTagId",
                        column: x => x.SessionTagId,
                        principalTable: "Chat_SessionTag",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Chat_SessionUnitTag_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChatSessionAnnouncement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    PublisherSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PublisherChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false),
                    EditorType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IsPinned = table.Column<bool>(type: "bit", nullable: false),
                    Sorting = table.Column<double>(type: "float", nullable: false, comment: "置顶排序权重（0=不置顶，数值越大越置顶）"),
                    PinnedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpireTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "公告有效期截止时间（null=长期有效）"),
                    PublishTime = table.Column<DateTime>(type: "datetime2", nullable: true, comment: "定时发布时间（null=立即发布）"),
                    ApplyToNewMembers = table.Column<bool>(type: "bit", nullable: false, comment: "是否对发布后新入群/重入群成员生效（弹窗/需确认）"),
                    IsPopup = table.Column<bool>(type: "bit", nullable: false),
                    RequireConfirm = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmedCount = table.Column<int>(type: "int", nullable: false),
                    ReadCount = table.Column<int>(type: "int", nullable: false),
                    LinkedMessageId = table.Column<long>(type: "bigint", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false, comment: "当前公告版本号（未发布=0，首次发布=1，升版递增）"),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false, comment: "是否已通过审核（具备直发权或审核通过为 true）"),
                    ReviewerSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewerChatObjectId = table.Column<long>(type: "bigint", nullable: true),
                    ReviewedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewRemark = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatSessionAnnouncement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_ChatObject_ChatObjectId",
                        column: x => x.ChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_ChatObject_PublisherChatObjectId",
                        column: x => x.PublisherChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_ChatObject_ReviewerChatObjectId",
                        column: x => x.ReviewerChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_SessionUnit_PublisherSessionUnitId",
                        column: x => x.PublisherSessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_SessionUnit_ReviewerSessionUnitId",
                        column: x => x.ReviewerSessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncement_Chat_Session_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Chat_Session",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatSessionAnnouncementReceipt",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnnouncementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    FirstReadTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmedTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeviceId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ReadVersion = table.Column<int>(type: "int", nullable: false),
                    ConfirmedVersion = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatSessionAnnouncementReceipt", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementReceipt_ChatSessionAnnouncement_AnnouncementId",
                        column: x => x.AnnouncementId,
                        principalTable: "ChatSessionAnnouncement",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementReceipt_Chat_ChatObject_ChatObjectId",
                        column: x => x.ChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementReceipt_Chat_SessionUnit_SessionUnitId",
                        column: x => x.SessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatSessionAnnouncementRevision",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnnouncementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false),
                    EditorType = table.Column<int>(type: "int", nullable: false),
                    EditorSessionUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditorChatObjectId = table.Column<long>(type: "bigint", nullable: false),
                    ChangeSummary = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatSessionAnnouncementRevision", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementRevision_ChatSessionAnnouncement_AnnouncementId",
                        column: x => x.AnnouncementId,
                        principalTable: "ChatSessionAnnouncement",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementRevision_Chat_ChatObject_EditorChatObjectId",
                        column: x => x.EditorChatObjectId,
                        principalTable: "Chat_ChatObject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatSessionAnnouncementRevision_Chat_SessionUnit_EditorSessionUnitId",
                        column: x => x.EditorSessionUnitId,
                        principalTable: "Chat_SessionUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AiRun_SessionId_Status_CreationTime",
                table: "Chat_AiRun",
                columns: new[] { "SessionId", "Status", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AiRun_SourceMessageId",
                table: "Chat_AiRun",
                column: "SourceMessageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AiRun_Status_LeaseUntilTime",
                table: "Chat_AiRun",
                columns: new[] { "Status", "LeaseUntilTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AiRun_Status_NextAttemptAt",
                table: "Chat_AiRun",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ArticleMessage_ArticleId",
                table: "Chat_ArticleMessage",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AttachmentProcessingResult_OutputStorageObjectId",
                table: "Chat_AttachmentProcessingResult",
                column: "OutputStorageObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AttachmentProcessingResult_Status_LeaseExpireTime",
                table: "Chat_AttachmentProcessingResult",
                columns: new[] { "Status", "LeaseExpireTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AttachmentProcessingResult_StorageScope_Container_SourceSha256_SourceFileSize_MediaType_OutputRole_RecipeHash",
                table: "Chat_AttachmentProcessingResult",
                columns: new[] { "StorageScope", "Container", "SourceSha256", "SourceFileSize", "MediaType", "OutputRole", "RecipeHash" },
                unique: true,
                filter: "IsDeleted = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AttachmentProcessingWaiter_MessageId_OutputRole",
                table: "Chat_AttachmentProcessingWaiter",
                columns: new[] { "MessageId", "OutputRole" },
                unique: true,
                filter: "IsDeleted = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_AttachmentProcessingWaiter_ProcessingResultId_Status",
                table: "Chat_AttachmentProcessingWaiter",
                columns: new[] { "ProcessingResultId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_Container",
                table: "Chat_Blob",
                column: "Container");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_MimeType",
                table: "Chat_Blob",
                column: "MimeType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_Name",
                table: "Chat_Blob",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_ParentBlobId",
                table: "Chat_Blob",
                column: "ParentBlobId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_Status_ExpireTime",
                table: "Chat_Blob",
                columns: new[] { "Status", "ExpireTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_StorageObjectId",
                table: "Chat_Blob",
                column: "StorageObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_Suffix",
                table: "Chat_Blob",
                column: "Suffix");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Blob_UploaderChatObjectId",
                table: "Chat_Blob",
                column: "UploaderChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobMessageRef_BlobId_MessageId",
                table: "Chat_BlobMessageRef",
                columns: new[] { "BlobId", "MessageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobMessageRef_MessageId",
                table: "Chat_BlobMessageRef",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobMessageRef_SessionId",
                table: "Chat_BlobMessageRef",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobObject_Status_CreationTime",
                table: "Chat_BlobObject",
                columns: new[] { "Status", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobObject_StorageScope_Container_Sha256_FileSize",
                table: "Chat_BlobObject",
                columns: new[] { "StorageScope", "Container", "Sha256", "FileSize" },
                unique: true,
                filter: "IsDeleted = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobReuseRecord_ExpireTime",
                table: "Chat_BlobReuseRecord",
                column: "ExpireTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_BlobReuseRecord_UserId_SessionUnitId_SourcePrimaryBlobId_ClientUploadId",
                table: "Chat_BlobReuseRecord",
                columns: new[] { "UserId", "SessionUnitId", "SourcePrimaryBlobId", "ClientUploadId" },
                unique: true,
                filter: "IsDeleted = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Box_Name",
                table: "Chat_Box",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Box_OwnerId",
                table: "Chat_Box",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallCenterAssignment_SessionId",
                table: "Chat_CallCenterAssignment",
                column: "SessionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallCenterAssignment_ShopKeeperId_AgentId_Status_LastActivityAt",
                table: "Chat_CallCenterAssignment",
                columns: new[] { "ShopKeeperId", "AgentId", "Status", "LastActivityAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallCenterAssignment_ShopKeeperId_Status_QueuedAt_Id",
                table: "Chat_CallCenterAssignment",
                columns: new[] { "ShopKeeperId", "Status", "QueuedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallCenterAssignment_Status_QueuedAt_Id_ShopKeeperId",
                table: "Chat_CallCenterAssignment",
                columns: new[] { "Status", "QueuedAt", "Id", "ShopKeeperId" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallCenterConfiguration_ShopKeeperId",
                table: "Chat_CallCenterConfiguration",
                column: "ShopKeeperId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_Bucket_ObjectKey",
                table: "Chat_CallRecording",
                columns: new[] { "Bucket", "ObjectKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_CallId_RoomEpoch_RecordingSeq",
                table: "Chat_CallRecording",
                columns: new[] { "CallId", "RoomEpoch", "RecordingSeq" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_EgressId",
                table: "Chat_CallRecording",
                column: "EgressId",
                unique: true,
                filter: "[EgressId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_NextAttemptAtUtc_Id",
                table: "Chat_CallRecording",
                columns: new[] { "NextAttemptAtUtc", "Id" },
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecording_Status_ExpiresAtUtc_Id",
                table: "Chat_CallRecording",
                columns: new[] { "Status", "ExpiresAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallId_RoomEpoch_CallParticipantId_DecidedAtUtc",
                table: "Chat_CallRecordingConsent",
                columns: new[] { "CallId", "RoomEpoch", "CallParticipantId", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallId_RoomEpoch_CallParticipantId_RequestId",
                table: "Chat_CallRecordingConsent",
                columns: new[] { "CallId", "RoomEpoch", "CallParticipantId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingConsent_CallParticipantId",
                table: "Chat_CallRecordingConsent",
                column: "CallParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingPlaybackGrant_CallRecordingId_IssuedAtUtc",
                table: "Chat_CallRecordingPlaybackGrant",
                columns: new[] { "CallRecordingId", "IssuedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_CallRecordingId_CreatedAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "CallRecordingId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_NextAttemptAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "NextAttemptAtUtc", "Id" },
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_RecipientSessionUnitId_RevokedAtUtc_Id",
                table: "Chat_CallRecordingShare",
                columns: new[] { "RecipientSessionUnitId", "RevokedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallRecordingShare_SenderUserId_RequestId",
                table: "Chat_CallRecordingShare",
                columns: new[] { "SenderUserId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_CallWebhookEvent_RecordingNextAttemptAtUtc_Id",
                table: "Chat_CallWebhookEvent",
                columns: new[] { "RecordingNextAttemptAtUtc", "Id" },
                filter: "[RecordingNextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_AppUserId",
                table: "Chat_ChatObject",
                column: "AppUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_ChatObjectTypeId",
                table: "Chat_ChatObject",
                column: "ChatObjectTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_Code",
                table: "Chat_ChatObject",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_CreationTime",
                table: "Chat_ChatObject",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_FullPath",
                table: "Chat_ChatObject",
                column: "FullPath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_Gender",
                table: "Chat_ChatObject",
                column: "Gender");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_IsDefault",
                table: "Chat_ChatObject",
                column: "IsDefault");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_IsDeveloper",
                table: "Chat_ChatObject",
                column: "IsDeveloper");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_IsEnabled",
                table: "Chat_ChatObject",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_IsPublic",
                table: "Chat_ChatObject",
                column: "IsPublic");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_IsStatic",
                table: "Chat_ChatObject",
                column: "IsStatic");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_MottoId",
                table: "Chat_ChatObject",
                column: "MottoId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_Name",
                table: "Chat_ChatObject",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_ObjectType",
                table: "Chat_ChatObject",
                column: "ObjectType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObject_ParentId",
                table: "Chat_ChatObject",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObjectCategory_ChatObjectTypeId",
                table: "Chat_ChatObjectCategory",
                column: "ChatObjectTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObjectCategory_ParentId",
                table: "Chat_ChatObjectCategory",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObjectCategoryUnit_CategoryId",
                table: "Chat_ChatObjectCategoryUnit",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObjectEntryValue_CreationTime",
                table: "Chat_ChatObjectEntryValue",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ChatObjectEntryValue_EntryValueId",
                table: "Chat_ChatObjectEntryValue",
                column: "EntryValueId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ClientConfig_Description",
                table: "Chat_ClientConfig",
                column: "Description");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ClientConfig_DeviceId_AppUserId_Key_Platform",
                table: "Chat_ClientConfig",
                columns: new[] { "DeviceId", "AppUserId", "Key", "Platform" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ClientConfig_OwnerId",
                table: "Chat_ClientConfig",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ClientConfig_Platform",
                table: "Chat_ClientConfig",
                column: "Platform");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ClientConfig_Title",
                table: "Chat_ClientConfig",
                column: "Title");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_ActiveTime",
                table: "Chat_Connection",
                column: "ActiveTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_ChatObjects",
                table: "Chat_Connection",
                column: "ChatObjects");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_CreationTime",
                table: "Chat_Connection",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_DeviceId",
                table: "Chat_Connection",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_IpAddress",
                table: "Chat_Connection",
                column: "IpAddress");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Connection_ServerHostId",
                table: "Chat_Connection",
                column: "ServerHostId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ConnectionChatObject_ConnectionId",
                table: "Chat_ConnectionChatObject",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ContactTag_OwnerId",
                table: "Chat_ContactTag",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_DeletedRecorder_DestinationId",
                table: "Chat_DeletedRecorder",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_DeletedRecorder_MessageId",
                table: "Chat_DeletedRecorder",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_DeletedRecorder_OwnerId",
                table: "Chat_DeletedRecorder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_Code",
                table: "Chat_EntryName",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_FullPath",
                table: "Chat_EntryName",
                column: "FullPath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_InputType",
                table: "Chat_EntryName",
                column: "InputType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_IsStatic",
                table: "Chat_EntryName",
                column: "IsStatic");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_Name",
                table: "Chat_EntryName",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryName_ParentId",
                table: "Chat_EntryName",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryValue_CreationTime",
                table: "Chat_EntryValue",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryValue_EntryNameId_Value",
                table: "Chat_EntryValue",
                columns: new[] { "EntryNameId", "Value" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EntryValue_Value",
                table: "Chat_EntryValue",
                column: "Value");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EventInbox_MessageId",
                table: "Chat_EventInbox",
                column: "MessageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EventInbox_Status_CreationTime",
                table: "Chat_EventInbox",
                columns: new[] { "Status", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EventInbox_Status_NextRetryTime_CreationTime",
                table: "Chat_EventInbox",
                columns: new[] { "Status", "NextRetryTime", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_EventOutbox_CreationTime",
                table: "Chat_EventOutbox",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_FavoritedRecorder_DestinationId",
                table: "Chat_FavoritedRecorder",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_FavoritedRecorder_MessageId",
                table: "Chat_FavoritedRecorder",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_FavoritedRecorder_OwnerId",
                table: "Chat_FavoritedRecorder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Follow_DestinationId",
                table: "Chat_Follow",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Follow_DestinationSessionUnitId",
                table: "Chat_Follow",
                column: "DestinationSessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Follow_OwnerId",
                table: "Chat_Follow",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HistoryMessage_HistoryContentId",
                table: "Chat_HistoryMessage",
                column: "HistoryContentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_AbsolutePath",
                table: "Chat_HttpRequest",
                column: "AbsolutePath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_Host",
                table: "Chat_HttpRequest",
                column: "Host");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_HttpMethod",
                table: "Chat_HttpRequest",
                column: "HttpMethod");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_IsSuccess",
                table: "Chat_HttpRequest",
                column: "IsSuccess");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_Port",
                table: "Chat_HttpRequest",
                column: "Port");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_Scheme",
                table: "Chat_HttpRequest",
                column: "Scheme");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_HttpRequest_StatusCode",
                table: "Chat_HttpRequest",
                column: "StatusCode");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_InvitationCode_Code",
                table: "Chat_InvitationCode",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_InvitationCode_OwnerId",
                table: "Chat_InvitationCode",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Menu_FullPath",
                table: "Chat_Menu",
                column: "FullPath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Menu_OwnerId",
                table: "Chat_Menu",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Menu_OwnerId_ParentId_Sorting",
                table: "Chat_Menu",
                columns: new[] { "OwnerId", "ParentId", "Sorting" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Menu_ParentId",
                table: "Chat_Menu",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Menu_Sorting",
                table: "Chat_Menu",
                column: "Sorting",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ClientMessageId",
                table: "Chat_Message",
                column: "ClientMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_CreationTime",
                table: "Chat_Message",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_CreationTime_Asc",
                table: "Chat_Message",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ForwardCount",
                table: "Chat_Message",
                column: "ForwardCount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ForwardDepth",
                table: "Chat_Message",
                column: "ForwardDepth");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ForwardMessageId",
                table: "Chat_Message",
                column: "ForwardMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ForwardPath",
                table: "Chat_Message",
                column: "ForwardPath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Id",
                table: "Chat_Message",
                column: "Id",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Id_Asc",
                table: "Chat_Message",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_IsDeleted",
                table: "Chat_Message",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_IsPrivate",
                table: "Chat_Message",
                column: "IsPrivate");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MessageChangeId",
                table: "Chat_Message",
                column: "MessageChangeId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MessageContentId",
                table: "Chat_Message",
                column: "MessageContentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MessageType",
                table: "Chat_Message",
                column: "MessageType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_QuoteCount",
                table: "Chat_Message",
                column: "QuoteCount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_QuoteDepth",
                table: "Chat_Message",
                column: "QuoteDepth");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_QuoteMessageId",
                table: "Chat_Message",
                column: "QuoteMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_QuotePath",
                table: "Chat_Message",
                column: "QuotePath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ReceiverId",
                table: "Chat_Message",
                column: "ReceiverId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ReceiverSessionUnitId",
                table: "Chat_Message",
                column: "ReceiverSessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SenderId",
                table: "Chat_Message",
                column: "SenderId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SenderSessionUnitId",
                table: "Chat_Message",
                column: "SenderSessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionId_Id",
                table: "Chat_Message",
                columns: new[] { "SessionId", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionId_IsDeleted",
                table: "Chat_Message",
                columns: new[] { "SessionId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionId_IsDeleted_IsPrivate_SenderId_ReceiverId_CreationTime_ForwardDepth_QuoteDepth",
                table: "Chat_Message",
                columns: new[] { "SessionId", "IsDeleted", "IsPrivate", "SenderId", "ReceiverId", "CreationTime", "ForwardDepth", "QuoteDepth" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionId_IsDeleted_IsPrivate_SenderSessionUnitId_ReceiverSessionUnitId_CreationTime_ForwardDepth_QuoteDepth",
                table: "Chat_Message",
                columns: new[] { "SessionId", "IsDeleted", "IsPrivate", "SenderSessionUnitId", "ReceiverSessionUnitId", "CreationTime", "ForwardDepth", "QuoteDepth" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionId_SessionSeq",
                table: "Chat_Message",
                columns: new[] { "SessionId", "SessionSeq" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_SessionUnitCount",
                table: "Chat_Message",
                column: "SessionUnitCount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_ShortId",
                table: "Chat_Message",
                column: "ShortId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessage_CountQuery",
                table: "Chat_Message",
                columns: new[] { "SessionId", "IsDeleted", "IsPrivate" })
                .Annotation("SqlServer:Include", new[] { "Id", "SenderSessionUnitId", "ReceiverSessionUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Message_Session_Count",
                table: "Chat_Message",
                columns: new[] { "SessionId", "IsDeleted", "IsPrivate", "SenderSessionUnitId", "ReceiverSessionUnitId" })
                .Annotation("SqlServer:Include", new[] { "Id" });

            migrationBuilder.CreateIndex(
                name: "UX_Chat_Message_SenderUnit_ClientMsgId",
                table: "Chat_Message",
                columns: new[] { "SenderSessionUnitId", "ClientMessageId" },
                unique: true,
                filter: "[SenderSessionUnitId] IS NOT NULL AND [ClientMessageId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_ArticleContent_MessageListId",
                table: "Chat_Message_MapTo_ArticleContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_CmdContent_MessageListId",
                table: "Chat_Message_MapTo_CmdContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_ContactsContent_MessageListId",
                table: "Chat_Message_MapTo_ContactsContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_FileContent_MessageListId",
                table: "Chat_Message_MapTo_FileContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_HistoryContent_MessageListId",
                table: "Chat_Message_MapTo_HistoryContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_HtmlContent_MessageListId",
                table: "Chat_Message_MapTo_HtmlContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_ImageContent_MessageListId",
                table: "Chat_Message_MapTo_ImageContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_LinkContent_MessageListId",
                table: "Chat_Message_MapTo_LinkContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_LocationContent_MessageListId",
                table: "Chat_Message_MapTo_LocationContent",
                column: "MessageListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_RedEnvelopeContent_RedEnvelopeContentListId",
                table: "Chat_Message_MapTo_RedEnvelopeContent",
                column: "RedEnvelopeContentListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_SoundContent_SoundContentListId",
                table: "Chat_Message_MapTo_SoundContent",
                column: "SoundContentListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_TemplateContent_TemplateContentListId",
                table: "Chat_Message_MapTo_TemplateContent",
                column: "TemplateContentListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_TextContent_TextContentListId",
                table: "Chat_Message_MapTo_TextContent",
                column: "TextContentListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_MapTo_VideoContent_VideoContentListId",
                table: "Chat_Message_MapTo_VideoContent",
                column: "VideoContentListId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_ArticleContent_OwnerId",
                table: "Chat_Message_Template_ArticleContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_CmdContent_OwnerId",
                table: "Chat_Message_Template_CmdContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_ContactsContent_DestinationId",
                table: "Chat_Message_Template_ContactsContent",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_ContactsContent_OwnerId",
                table: "Chat_Message_Template_ContactsContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_FileContent_BlobId",
                table: "Chat_Message_Template_FileContent",
                column: "BlobId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_FileContent_OwnerId",
                table: "Chat_Message_Template_FileContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_HistoryContent_OwnerId",
                table: "Chat_Message_Template_HistoryContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_HtmlContent_OwnerId",
                table: "Chat_Message_Template_HtmlContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_ImageContent_BlobId",
                table: "Chat_Message_Template_ImageContent",
                column: "BlobId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_ImageContent_OwnerId",
                table: "Chat_Message_Template_ImageContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_LinkContent_OwnerId",
                table: "Chat_Message_Template_LinkContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_LocationContent_OwnerId",
                table: "Chat_Message_Template_LocationContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_RedEnvelopeContent_OwnerId",
                table: "Chat_Message_Template_RedEnvelopeContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_SoundContent_BlobId",
                table: "Chat_Message_Template_SoundContent",
                column: "BlobId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_SoundContent_OwnerId",
                table: "Chat_Message_Template_SoundContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_TemplateContent_OwnerId",
                table: "Chat_Message_Template_TemplateContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_TemplateContent_TemplateId",
                table: "Chat_Message_Template_TemplateContent",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_TextContent_OwnerId",
                table: "Chat_Message_Template_TextContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_VideoContent_BlobId",
                table: "Chat_Message_Template_VideoContent",
                column: "BlobId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Message_Template_VideoContent_OwnerId",
                table: "Chat_Message_Template_VideoContent",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageChange_IsDeleted_DeletionTime",
                table: "Chat_MessageChange",
                columns: new[] { "IsDeleted", "DeletionTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageChange_MessageId",
                table: "Chat_MessageChange",
                column: "MessageId",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageChange_SessionId_Id",
                table: "Chat_MessageChange",
                columns: new[] { "SessionId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageChangeCursor_TenantId_UserId_ChatObjectId_DeviceId",
                table: "Chat_MessageChangeCursor",
                columns: new[] { "TenantId", "UserId", "ChatObjectId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageFollower_MessageId",
                table: "Chat_MessageFollower",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReminder_CreationTime",
                table: "Chat_MessageReminder",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReminder_MessageId",
                table: "Chat_MessageReminder",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_Count",
                table: "Chat_MessageReportDay",
                column: "Count",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_CreationTime",
                table: "Chat_MessageReportDay",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_DateBucket",
                table: "Chat_MessageReportDay",
                column: "DateBucket",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_MessageType",
                table: "Chat_MessageReportDay",
                column: "MessageType",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_SessionId",
                table: "Chat_MessageReportDay",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_SessionId_DateBucket_MessageType",
                table: "Chat_MessageReportDay",
                columns: new[] { "SessionId", "DateBucket", "MessageType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportDay_SessionId_MessageType",
                table: "Chat_MessageReportDay",
                columns: new[] { "SessionId", "MessageType" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_AppliedBatchId_Id",
                table: "Chat_MessageReportFact",
                columns: new[] { "AppliedBatchId", "Id" },
                filter: "[AppliedBatchId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_MessageId_ReportType",
                table: "Chat_MessageReportFact",
                columns: new[] { "MessageId", "ReportType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportFact_ReportType_AppliedBatchId_DateBucket_SessionId_MessageType",
                table: "Chat_MessageReportFact",
                columns: new[] { "ReportType", "AppliedBatchId", "DateBucket", "SessionId", "MessageType" },
                filter: "[AppliedBatchId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_Count",
                table: "Chat_MessageReportHour",
                column: "Count",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_CreationTime",
                table: "Chat_MessageReportHour",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_DateBucket",
                table: "Chat_MessageReportHour",
                column: "DateBucket",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_MessageType",
                table: "Chat_MessageReportHour",
                column: "MessageType",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_SessionId",
                table: "Chat_MessageReportHour",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_SessionId_DateBucket_MessageType",
                table: "Chat_MessageReportHour",
                columns: new[] { "SessionId", "DateBucket", "MessageType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportHour_SessionId_MessageType",
                table: "Chat_MessageReportHour",
                columns: new[] { "SessionId", "MessageType" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_Count",
                table: "Chat_MessageReportMonth",
                column: "Count",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_CreationTime",
                table: "Chat_MessageReportMonth",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_DateBucket",
                table: "Chat_MessageReportMonth",
                column: "DateBucket",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_MessageType",
                table: "Chat_MessageReportMonth",
                column: "MessageType",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_SessionId",
                table: "Chat_MessageReportMonth",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_SessionId_DateBucket_MessageType",
                table: "Chat_MessageReportMonth",
                columns: new[] { "SessionId", "DateBucket", "MessageType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageReportMonth_SessionId_MessageType",
                table: "Chat_MessageReportMonth",
                columns: new[] { "SessionId", "MessageType" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_MessageWord_WordId",
                table: "Chat_MessageWord",
                column: "WordId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Motto_OwnerId",
                table: "Chat_Motto",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_OpenedRecorder_DestinationId",
                table: "Chat_OpenedRecorder",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_OpenedRecorder_MessageId",
                table: "Chat_OpenedRecorder",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_OpenedRecorder_OwnerId",
                table: "Chat_OpenedRecorder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_QrCode_Code",
                table: "Chat_QrCode",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_QrCode_ExpirationTime",
                table: "Chat_QrCode",
                column: "ExpirationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_QrCode_InviterId",
                table: "Chat_QrCode",
                column: "InviterId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_QrCode_OwnerId_Scene_IsPermanent_IsEnabled",
                table: "Chat_QrCode",
                columns: new[] { "OwnerId", "Scene", "IsPermanent", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ReadedRecorder_DestinationId",
                table: "Chat_ReadedRecorder",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ReadedRecorder_MessageId",
                table: "Chat_ReadedRecorder",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ReadedRecorder_OwnerId",
                table: "Chat_ReadedRecorder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_RedEnvelopeUnit_OwnerId",
                table: "Chat_RedEnvelopeUnit",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_RedEnvelopeUnit_RedEnvelopeContentId",
                table: "Chat_RedEnvelopeUnit",
                column: "RedEnvelopeContentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ScanHandler_ScanCodeId",
                table: "Chat_ScanHandler",
                column: "ScanCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ScheduledArticleMessage_SenderSessionUnitId_CreationTime",
                table: "Chat_ScheduledArticleMessage",
                columns: new[] { "SenderSessionUnitId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ScheduledArticleMessage_Status_ScheduledAt_LeaseUntil",
                table: "Chat_ScheduledArticleMessage",
                columns: new[] { "Status", "ScheduledAt", "LeaseUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Scoped_MessageId",
                table: "Chat_Scoped",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SecurityReport_CreationTime",
                table: "Chat_SecurityReport",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SecurityReport_Status",
                table: "Chat_SecurityReport",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SecurityReport_TargetContent",
                table: "Chat_SecurityReport",
                column: "TargetContent");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SecurityReport_TargetType",
                table: "Chat_SecurityReport",
                column: "TargetType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ServerHost_ActiveTime",
                table: "Chat_ServerHost",
                column: "ActiveTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_ServerHost_CreationTime",
                table: "Chat_ServerHost",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_CreationTime",
                table: "Chat_Session",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_FirstMessageId",
                table: "Chat_Session",
                column: "FirstMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_LastMessageId",
                table: "Chat_Session",
                column: "LastMessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_MessageTotalCount",
                table: "Chat_Session",
                column: "MessageTotalCount",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_MessageTotalCountUpdateTime",
                table: "Chat_Session",
                column: "MessageTotalCountUpdateTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_OwnerId",
                table: "Chat_Session",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Session_SessionKey",
                table: "Chat_Session",
                column: "SessionKey");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionOrganization_ParentId",
                table: "Chat_SessionOrganization",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionOrganization_SessionId",
                table: "Chat_SessionOrganization",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionOrganizationRole_SessionRoleId",
                table: "Chat_SessionOrganizationRole",
                column: "SessionRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionDefinition_GroupId",
                table: "Chat_SessionPermissionDefinition",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionDefinition_Sorting",
                table: "Chat_SessionPermissionDefinition",
                column: "Sorting",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionGroup_FullPath",
                table: "Chat_SessionPermissionGroup",
                column: "FullPath");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionGroup_ParentId",
                table: "Chat_SessionPermissionGroup",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionGroup_Sorting",
                table: "Chat_SessionPermissionGroup",
                column: "Sorting",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionRoleGrant_RoleId",
                table: "Chat_SessionPermissionRoleGrant",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionPermissionUnitGrant_SessionUnitId",
                table: "Chat_SessionPermissionUnitGrant",
                column: "SessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_CreationTime",
                table: "Chat_SessionRequest",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_CreationTime_Desc",
                table: "Chat_SessionRequest",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_DestinationId",
                table: "Chat_SessionRequest",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_HandlerId",
                table: "Chat_SessionRequest",
                column: "HandlerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_HandleTime",
                table: "Chat_SessionRequest",
                column: "HandleTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_HandleTime_Desc",
                table: "Chat_SessionRequest",
                column: "HandleTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_IsAgreed",
                table: "Chat_SessionRequest",
                column: "IsAgreed");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_IsHandled",
                table: "Chat_SessionRequest",
                column: "IsHandled");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRequest_OwnerId",
                table: "Chat_SessionRequest",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRole_IsDefault",
                table: "Chat_SessionRole",
                column: "IsDefault",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRole_PermissionCount",
                table: "Chat_SessionRole",
                column: "PermissionCount",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionRole_SessionId",
                table: "Chat_SessionRole",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionTag_SessionId",
                table: "Chat_SessionTag",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_$OwnerId_$Sorting_Desc_$LastMessageId_Asc",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "Sorting", "LastMessageId", "IsDeleted" },
                descending: new[] { true, true, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_$OwnerId_$Sorting_Desc_Ticks_Asc",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "Sorting", "Ticks", "IsDeleted" },
                descending: new[] { true, true, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_BoxId",
                table: "Chat_SessionUnit",
                column: "BoxId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_CreationTime",
                table: "Chat_SessionUnit",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_DestinationId",
                table: "Chat_SessionUnit",
                column: "DestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_DestinationObjectType",
                table: "Chat_SessionUnit",
                column: "DestinationObjectType",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_IsDeleted",
                table: "Chat_SessionUnit",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_Key",
                table: "Chat_SessionUnit",
                column: "Key",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_LastMessageId",
                table: "Chat_SessionUnit",
                column: "LastMessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId",
                table: "Chat_SessionUnit",
                column: "OwnerId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_CreationTime_Id",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "CreationTime", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_DestinationId",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "DestinationId" },
                unique: true,
                filter: "[DestinationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_PublicBadge_PrivateBadge",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "PublicBadge", "PrivateBadge" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_SessionId",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "SessionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_Sorting_LastMessageId_IsDeleted",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "Sorting", "LastMessageId", "IsDeleted" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerId_Sorting_Ticks_IsDeleted",
                table: "Chat_SessionUnit",
                columns: new[] { "OwnerId", "Sorting", "Ticks", "IsDeleted" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_OwnerObjectType",
                table: "Chat_SessionUnit",
                column: "OwnerObjectType",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_SessionId_CreationTime_Id",
                table: "Chat_SessionUnit",
                columns: new[] { "SessionId", "CreationTime", "Id" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_Sorting",
                table: "Chat_SessionUnit",
                column: "Sorting",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_Sorting_Ticks",
                table: "Chat_SessionUnit",
                columns: new[] { "Sorting", "Ticks" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnit_Ticks",
                table: "Chat_SessionUnit",
                column: "Ticks",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitContactTag_TagId",
                table: "Chat_SessionUnitContactTag",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitCounter_LastMessageId",
                table: "Chat_SessionUnitCounter",
                column: "LastMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitCounter_LastMessageId_Desc",
                table: "Chat_SessionUnitCounter",
                column: "LastMessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitCounter_SessionUnitId",
                table: "Chat_SessionUnitCounter",
                column: "SessionUnitId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitCounter_SessionUnitId_LastMessageId",
                table: "Chat_SessionUnitCounter",
                columns: new[] { "SessionUnitId", "LastMessageId" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitDisposal_CreationTime",
                table: "Chat_SessionUnitDisposal",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitDisposal_OwnerId_Id",
                table: "Chat_SessionUnitDisposal",
                columns: new[] { "OwnerId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitEntryValue_CreationTime",
                table: "Chat_SessionUnitEntryValue",
                column: "CreationTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitEntryValue_EntryValueId",
                table: "Chat_SessionUnitEntryValue",
                column: "EntryValueId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_CreationTime",
                table: "Chat_SessionUnitMessage",
                column: "CreationTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_MessageId",
                table: "Chat_SessionUnitMessage",
                column: "MessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_OwnerId",
                table: "Chat_SessionUnitMessage",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_SessionId",
                table: "Chat_SessionUnitMessage",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_SessionUnitId_IsFavorited",
                table: "Chat_SessionUnitMessage",
                columns: new[] { "SessionUnitId", "IsFavorited" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_SessionUnitId_IsFollowing",
                table: "Chat_SessionUnitMessage",
                columns: new[] { "SessionUnitId", "IsFollowing" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_SessionUnitId_IsRead",
                table: "Chat_SessionUnitMessage",
                columns: new[] { "SessionUnitId", "IsRead" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitMessage_SessionUnitId_MessageId",
                table: "Chat_SessionUnitMessage",
                columns: new[] { "SessionUnitId", "MessageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitOrganization_SessionOrganizationId",
                table: "Chat_SessionUnitOrganization",
                column: "SessionOrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitRole_SessionRoleId",
                table: "Chat_SessionUnitRole",
                column: "SessionRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_CreationTime_SessionUnitId",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "CreationTime", "SessionUnitId" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_EndMessageId",
                table: "Chat_SessionUnitSetting",
                column: "EndMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_HistoryFristTime_HistoryLastTime_ClearTime",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "HistoryFristTime", "HistoryLastTime", "ClearTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_InviterId",
                table: "Chat_SessionUnitSetting",
                column: "InviterId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_IsImmersed",
                table: "Chat_SessionUnitSetting",
                column: "IsImmersed",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_KillerId",
                table: "Chat_SessionUnitSetting",
                column: "KillerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_LastSendMessageId",
                table: "Chat_SessionUnitSetting",
                column: "LastSendMessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_LastSendTime",
                table: "Chat_SessionUnitSetting",
                column: "LastSendTime",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_MuteExpireTime",
                table: "Chat_SessionUnitSetting",
                column: "MuteExpireTime");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_PeerReadMessageId",
                table: "Chat_SessionUnitSetting",
                column: "PeerReadMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_ReadMessageId",
                table: "Chat_SessionUnitSetting",
                column: "ReadMessageId",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_Rename",
                table: "Chat_SessionUnitSetting",
                column: "Rename");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_RenameSpelling",
                table: "Chat_SessionUnitSetting",
                column: "RenameSpelling");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_RenameSpellingAbbreviation",
                table: "Chat_SessionUnitSetting",
                column: "RenameSpellingAbbreviation");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_SessionId",
                table: "Chat_SessionUnitSetting",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_SessionUnitId_ClearTime",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "SessionUnitId", "ClearTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_SessionUnitId_HistoryFristTime",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "SessionUnitId", "HistoryFristTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_SessionUnitId_HistoryLastTime",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "SessionUnitId", "HistoryLastTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_SessionUnitId_IsEnabled_IsKilled",
                table: "Chat_SessionUnitSetting",
                columns: new[] { "SessionUnitId", "IsEnabled", "IsKilled" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitSetting_StartMessageId",
                table: "Chat_SessionUnitSetting",
                column: "StartMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_SessionUnitTag_SessionTagId",
                table: "Chat_SessionUnitTag",
                column: "SessionTagId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_TextContentWord_WordId",
                table: "Chat_TextContentWord",
                column: "WordId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_UrlSecurityRule_Host",
                table: "Chat_UrlSecurityRule",
                column: "Host");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_UrlSecurityRule_Host_IsEnabled",
                table: "Chat_UrlSecurityRule",
                columns: new[] { "Host", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_UrlSecurityRule_IsEnabled",
                table: "Chat_UrlSecurityRule",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_UrlSecurityRule_Level",
                table: "Chat_UrlSecurityRule",
                column: "Level");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_VideoGifPropagationOutbox_ProcessedTime_NextRetryTime",
                table: "Chat_VideoGifPropagationOutbox",
                columns: new[] { "ProcessedTime", "NextRetryTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_AppUserId",
                table: "Chat_Wallet",
                column: "AppUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_AvailableAmount",
                table: "Chat_Wallet",
                column: "AvailableAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_IsEnabled",
                table: "Chat_Wallet",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_IsLocked",
                table: "Chat_Wallet",
                column: "IsLocked");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_LockAmount",
                table: "Chat_Wallet",
                column: "LockAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_OwnerId",
                table: "Chat_Wallet",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Wallet_TotalAmount",
                table: "Chat_Wallet",
                column: "TotalAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_Amount",
                table: "Chat_WalletOrder",
                column: "Amount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_BusinessId",
                table: "Chat_WalletOrder",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_BusinessType",
                table: "Chat_WalletOrder",
                column: "BusinessType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_IsEnabled",
                table: "Chat_WalletOrder",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_IsExpired",
                table: "Chat_WalletOrder",
                column: "IsExpired");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_OrderNo",
                table: "Chat_WalletOrder",
                column: "OrderNo",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_OwnerId",
                table: "Chat_WalletOrder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_RecorderId",
                table: "Chat_WalletOrder",
                column: "RecorderId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_Status",
                table: "Chat_WalletOrder",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletOrder_WalletId",
                table: "Chat_WalletOrder",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_AvailableAmount",
                table: "Chat_WalletRecorder",
                column: "AvailableAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_BusinessId",
                table: "Chat_WalletRecorder",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_BusinessType",
                table: "Chat_WalletRecorder",
                column: "BusinessType");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_LockAmount",
                table: "Chat_WalletRecorder",
                column: "LockAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_OwnerId",
                table: "Chat_WalletRecorder",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_TotalAmount",
                table: "Chat_WalletRecorder",
                column: "TotalAmount");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRecorder_WalletId",
                table: "Chat_WalletRecorder",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRequest_OwnerId",
                table: "Chat_WalletRequest",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRequest_PaymentPlatformId",
                table: "Chat_WalletRequest",
                column: "PaymentPlatformId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRequest_WalletBusinessId",
                table: "Chat_WalletRequest",
                column: "WalletBusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WalletRequest_WalletRecorderId",
                table: "Chat_WalletRequest",
                column: "WalletRecorderId");

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WebhookDeliveryLog_DeliveryKey",
                table: "Chat_WebhookDeliveryLog",
                column: "DeliveryKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Chat_WebhookDeliveryLog_Status_NextAttemptAt_Id",
                table: "Chat_WebhookDeliveryLog",
                columns: new[] { "Status", "NextAttemptAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Chat_Word_Value",
                table: "Chat_Word",
                column: "Value",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageTemplateDefinition_OwnerId",
                table: "ChatMessageTemplateDefinition",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageTemplateDefinition_TenantId_OwnerId",
                table: "ChatMessageTemplateDefinition",
                columns: new[] { "TenantId", "OwnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageTemplateDefinition_TenantId_Visibility_IsEnabled",
                table: "ChatMessageTemplateDefinition",
                columns: new[] { "TenantId", "Visibility", "IsEnabled" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessageTemplateRevision_TemplateId_Version",
                table: "ChatMessageTemplateRevision",
                columns: new[] { "TemplateId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_ChatObjectId",
                table: "ChatSessionAnnouncement",
                column: "ChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_ExpireTime",
                table: "ChatSessionAnnouncement",
                column: "ExpireTime");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_PublisherChatObjectId",
                table: "ChatSessionAnnouncement",
                column: "PublisherChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_PublisherSessionUnitId",
                table: "ChatSessionAnnouncement",
                column: "PublisherSessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_ReviewerChatObjectId",
                table: "ChatSessionAnnouncement",
                column: "ReviewerChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_ReviewerSessionUnitId",
                table: "ChatSessionAnnouncement",
                column: "ReviewerSessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_SessionId_CreationTime",
                table: "ChatSessionAnnouncement",
                columns: new[] { "SessionId", "CreationTime" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_SessionId_IsPinned",
                table: "ChatSessionAnnouncement",
                columns: new[] { "SessionId", "IsPinned" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_SessionId_Sorting",
                table: "ChatSessionAnnouncement",
                columns: new[] { "SessionId", "Sorting" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncement_Status_PublishTime",
                table: "ChatSessionAnnouncement",
                columns: new[] { "Status", "PublishTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementReceipt_AnnouncementId_IsConfirmed",
                table: "ChatSessionAnnouncementReceipt",
                columns: new[] { "AnnouncementId", "IsConfirmed" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementReceipt_AnnouncementId_SessionUnitId",
                table: "ChatSessionAnnouncementReceipt",
                columns: new[] { "AnnouncementId", "SessionUnitId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementReceipt_ChatObjectId",
                table: "ChatSessionAnnouncementReceipt",
                column: "ChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementReceipt_SessionUnitId",
                table: "ChatSessionAnnouncementReceipt",
                column: "SessionUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementRevision_AnnouncementId_Version",
                table: "ChatSessionAnnouncementRevision",
                columns: new[] { "AnnouncementId", "Version" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementRevision_EditorChatObjectId",
                table: "ChatSessionAnnouncementRevision",
                column: "EditorChatObjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessionAnnouncementRevision_EditorSessionUnitId",
                table: "ChatSessionAnnouncementRevision",
                column: "EditorSessionUnitId");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_ArticleMessage_Chat_Message_MessageId",
                table: "Chat_ArticleMessage",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_BlobMessageRef_Chat_Message_MessageId",
                table: "Chat_BlobMessageRef",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Box_Chat_ChatObject_OwnerId",
                table: "Chat_Box",
                column: "OwnerId",
                principalTable: "Chat_ChatObject",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_ChatObject_Chat_Motto_MottoId",
                table: "Chat_ChatObject",
                column: "MottoId",
                principalTable: "Chat_Motto",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_DeletedCounter_Chat_Message_MessageId",
                table: "Chat_DeletedCounter",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_DeletedRecorder_Chat_Message_MessageId",
                table: "Chat_DeletedRecorder",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_DeletedRecorder_Chat_SessionUnit_SessionUnitId",
                table: "Chat_DeletedRecorder",
                column: "SessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_FavoritedCounter_Chat_Message_MessageId",
                table: "Chat_FavoritedCounter",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_FavoritedRecorder_Chat_Message_MessageId",
                table: "Chat_FavoritedRecorder",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_FavoritedRecorder_Chat_SessionUnit_SessionUnitId",
                table: "Chat_FavoritedRecorder",
                column: "SessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Follow_Chat_SessionUnit_DestinationSessionUnitId",
                table: "Chat_Follow",
                column: "DestinationSessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Follow_Chat_SessionUnit_OwnerSessionUnitId",
                table: "Chat_Follow",
                column: "OwnerSessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_HistoryMessage_Chat_Message_MessageId",
                table: "Chat_HistoryMessage",
                column: "MessageId",
                principalTable: "Chat_Message",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Message_Chat_SessionUnit_ReceiverSessionUnitId",
                table: "Chat_Message",
                column: "ReceiverSessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Message_Chat_SessionUnit_SenderSessionUnitId",
                table: "Chat_Message",
                column: "SenderSessionUnitId",
                principalTable: "Chat_SessionUnit",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Chat_Message_Chat_Session_SessionId",
                table: "Chat_Message",
                column: "SessionId",
                principalTable: "Chat_Session",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Chat_Session_Chat_Message_FirstMessageId",
                table: "Chat_Session");

            migrationBuilder.DropForeignKey(
                name: "FK_Chat_Session_Chat_Message_LastMessageId",
                table: "Chat_Session");

            migrationBuilder.DropForeignKey(
                name: "FK_Chat_SessionUnit_Chat_Message_LastMessageId",
                table: "Chat_SessionUnit");

            migrationBuilder.DropForeignKey(
                name: "FK_Chat_Motto_Chat_ChatObject_OwnerId",
                table: "Chat_Motto");

            migrationBuilder.DropTable(
                name: "Chat_AiRun");

            migrationBuilder.DropTable(
                name: "Chat_ArticleMessage");

            migrationBuilder.DropTable(
                name: "Chat_AttachmentProcessingResult");

            migrationBuilder.DropTable(
                name: "Chat_AttachmentProcessingWaiter");

            migrationBuilder.DropTable(
                name: "Chat_BlobContent");

            migrationBuilder.DropTable(
                name: "Chat_BlobMessageRef");

            migrationBuilder.DropTable(
                name: "Chat_BlobReuseRecord");

            migrationBuilder.DropTable(
                name: "Chat_CallCenterAssignment");

            migrationBuilder.DropTable(
                name: "Chat_CallCenterConfiguration");

            migrationBuilder.DropTable(
                name: "Chat_CallIdempotencyRecord");

            migrationBuilder.DropTable(
                name: "Chat_CallRecordingConsent");

            migrationBuilder.DropTable(
                name: "Chat_CallRecordingPlaybackGrant");

            migrationBuilder.DropTable(
                name: "Chat_CallRecordingShare");

            migrationBuilder.DropTable(
                name: "Chat_CallRoomLifecycle");

            migrationBuilder.DropTable(
                name: "Chat_CallWebhookEvent");

            migrationBuilder.DropTable(
                name: "Chat_ChatObjectCategoryUnit");

            migrationBuilder.DropTable(
                name: "Chat_ChatObjectEntryValue");

            migrationBuilder.DropTable(
                name: "Chat_ClientConfig");

            migrationBuilder.DropTable(
                name: "Chat_ConnectionChatObject");

            migrationBuilder.DropTable(
                name: "Chat_DeletedCounter");

            migrationBuilder.DropTable(
                name: "Chat_DeletedRecorder");

            migrationBuilder.DropTable(
                name: "Chat_Developer");

            migrationBuilder.DropTable(
                name: "Chat_EventInbox");

            migrationBuilder.DropTable(
                name: "Chat_EventOutbox");

            migrationBuilder.DropTable(
                name: "Chat_FavoritedCounter");

            migrationBuilder.DropTable(
                name: "Chat_FavoritedRecorder");

            migrationBuilder.DropTable(
                name: "Chat_Follow");

            migrationBuilder.DropTable(
                name: "Chat_HistoryMessage");

            migrationBuilder.DropTable(
                name: "Chat_HttpResponse");

            migrationBuilder.DropTable(
                name: "Chat_InvitationCode");

            migrationBuilder.DropTable(
                name: "Chat_Menu");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_ArticleContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_CmdContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_ContactsContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_FileContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_HistoryContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_HtmlContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_ImageContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_LinkContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_LocationContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_RedEnvelopeContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_SoundContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_TemplateContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_TextContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_MapTo_VideoContent");

            migrationBuilder.DropTable(
                name: "Chat_MessageChangeCursor");

            migrationBuilder.DropTable(
                name: "Chat_MessageFollower");

            migrationBuilder.DropTable(
                name: "Chat_MessageReminder");

            migrationBuilder.DropTable(
                name: "Chat_MessageReportDay");

            migrationBuilder.DropTable(
                name: "Chat_MessageReportFact");

            migrationBuilder.DropTable(
                name: "Chat_MessageReportHour");

            migrationBuilder.DropTable(
                name: "Chat_MessageReportMonth");

            migrationBuilder.DropTable(
                name: "Chat_MessageWord");

            migrationBuilder.DropTable(
                name: "Chat_OpenedCounter");

            migrationBuilder.DropTable(
                name: "Chat_OpenedRecorder");

            migrationBuilder.DropTable(
                name: "Chat_QrCode");

            migrationBuilder.DropTable(
                name: "Chat_ReadedCounter");

            migrationBuilder.DropTable(
                name: "Chat_ReadedRecorder");

            migrationBuilder.DropTable(
                name: "Chat_RedEnvelopeUnit");

            migrationBuilder.DropTable(
                name: "Chat_ScanHandler");

            migrationBuilder.DropTable(
                name: "Chat_ScheduledArticleMessage");

            migrationBuilder.DropTable(
                name: "Chat_Scoped");

            migrationBuilder.DropTable(
                name: "Chat_SecurityReport");

            migrationBuilder.DropTable(
                name: "Chat_SessionOrganizationRole");

            migrationBuilder.DropTable(
                name: "Chat_SessionPermissionRoleGrant");

            migrationBuilder.DropTable(
                name: "Chat_SessionPermissionUnitGrant");

            migrationBuilder.DropTable(
                name: "Chat_SessionRequest");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitContactTag");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitCounter");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitDisposal");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitEntryValue");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitMessage");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitOrganization");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitRole");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitSetting");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnitTag");

            migrationBuilder.DropTable(
                name: "Chat_SnowflakeNodeLease");

            migrationBuilder.DropTable(
                name: "Chat_TextContentWord");

            migrationBuilder.DropTable(
                name: "Chat_UrlSecurityRule");

            migrationBuilder.DropTable(
                name: "Chat_VideoGifPropagationOutbox");

            migrationBuilder.DropTable(
                name: "Chat_WalletOrder");

            migrationBuilder.DropTable(
                name: "Chat_WalletRequest");

            migrationBuilder.DropTable(
                name: "Chat_WebhookDeliveryLog");

            migrationBuilder.DropTable(
                name: "ChatMessageTemplateRevision");

            migrationBuilder.DropTable(
                name: "ChatSessionAnnouncementReceipt");

            migrationBuilder.DropTable(
                name: "ChatSessionAnnouncementRevision");

            migrationBuilder.DropTable(
                name: "Chat_Article");

            migrationBuilder.DropTable(
                name: "Chat_CallParticipant");

            migrationBuilder.DropTable(
                name: "Chat_CallRecording");

            migrationBuilder.DropTable(
                name: "Chat_ChatObjectCategory");

            migrationBuilder.DropTable(
                name: "Chat_Connection");

            migrationBuilder.DropTable(
                name: "Chat_HttpRequest");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_ArticleContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_CmdContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_ContactsContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_FileContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_HistoryContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_HtmlContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_ImageContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_LinkContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_LocationContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_SoundContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_TemplateContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_VideoContent");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_RedEnvelopeContent");

            migrationBuilder.DropTable(
                name: "Chat_ScanCode");

            migrationBuilder.DropTable(
                name: "Chat_SessionPermissionDefinition");

            migrationBuilder.DropTable(
                name: "Chat_ContactTag");

            migrationBuilder.DropTable(
                name: "Chat_EntryValue");

            migrationBuilder.DropTable(
                name: "Chat_SessionOrganization");

            migrationBuilder.DropTable(
                name: "Chat_SessionRole");

            migrationBuilder.DropTable(
                name: "Chat_SessionTag");

            migrationBuilder.DropTable(
                name: "Chat_Message_Template_TextContent");

            migrationBuilder.DropTable(
                name: "Chat_Word");

            migrationBuilder.DropTable(
                name: "Chat_PaymentPlatform");

            migrationBuilder.DropTable(
                name: "Chat_WalletRecorder");

            migrationBuilder.DropTable(
                name: "ChatMessageTemplateDefinition");

            migrationBuilder.DropTable(
                name: "ChatSessionAnnouncement");

            migrationBuilder.DropTable(
                name: "Chat_CallRecord");

            migrationBuilder.DropTable(
                name: "Chat_ServerHost");

            migrationBuilder.DropTable(
                name: "Chat_Blob");

            migrationBuilder.DropTable(
                name: "Chat_SessionPermissionGroup");

            migrationBuilder.DropTable(
                name: "Chat_EntryName");

            migrationBuilder.DropTable(
                name: "Chat_WalletBusiness");

            migrationBuilder.DropTable(
                name: "Chat_Wallet");

            migrationBuilder.DropTable(
                name: "Chat_BlobObject");

            migrationBuilder.DropTable(
                name: "Chat_Message");

            migrationBuilder.DropTable(
                name: "Chat_MessageChange");

            migrationBuilder.DropTable(
                name: "Chat_MessageContent");

            migrationBuilder.DropTable(
                name: "Chat_SessionUnit");

            migrationBuilder.DropTable(
                name: "Chat_Box");

            migrationBuilder.DropTable(
                name: "Chat_Session");

            migrationBuilder.DropTable(
                name: "Chat_ChatObject");

            migrationBuilder.DropTable(
                name: "Chat_ChatObjectType");

            migrationBuilder.DropTable(
                name: "Chat_Motto");
        }
    }
}
