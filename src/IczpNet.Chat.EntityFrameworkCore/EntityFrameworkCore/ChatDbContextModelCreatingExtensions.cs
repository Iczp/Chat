using IczpNet.AbpCommons.EntityFrameworkCore;
using IczpNet.Chat.AiRuns;
using IczpNet.Chat.Articles;
using IczpNet.Chat.Attributes;
using IczpNet.Chat.Blobs;
using IczpNet.Chat.ChatObjectCategoryUnits;
using IczpNet.Chat.ChatObjectEntryValues;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.Connections;
using IczpNet.Chat.DbTables;
using IczpNet.Chat.DeletedRecorders;
using IczpNet.Chat.Developers;
using IczpNet.Chat.FavoritedRecorders;
using IczpNet.Chat.Follows;
using IczpNet.Chat.HttpRequests;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Counters;
using IczpNet.Chat.MessageSections.MessageFollowers;
using IczpNet.Chat.MessageSections.MessageReminders;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.MessageTemplates;
using IczpNet.Chat.MessageWords;
using IczpNet.Chat.OpenedRecorders;
using IczpNet.Chat.QrCodes;
using IczpNet.Chat.ReadedRecorders;
using IczpNet.Chat.RedEnvelopes;
using IczpNet.Chat.Repositories;
using IczpNet.Chat.Security;
using IczpNet.Chat.Scopeds;
using IczpNet.Chat.SessionPermissionRoleGrants;
using IczpNet.Chat.SessionPermissionUnitGrants;
using IczpNet.Chat.SessionUnitContactTags;
using IczpNet.Chat.SessionUnitCounters;
using IczpNet.Chat.SessionUnitEntryValues;
using IczpNet.Chat.SessionUnitMessages;
using IczpNet.Chat.SessionUnitOrganizations;
using IczpNet.Chat.SessionOrganizationRoles;
using IczpNet.Chat.SessionUnitRoles;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.SessionUnitSettings;
using IczpNet.Chat.SessionUnitTags;
using IczpNet.Chat.TextContentWords;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Reflection;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.EntityFrameworkCore.DistributedEvents;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace IczpNet.Chat.EntityFrameworkCore;

public static class ChatDbContextModelCreatingExtensions
{
    public static void ConfigureChat(
        this ModelBuilder builder)
    {
        Check.NotNull(builder, nameof(builder));

        builder.ConfigureEventOutbox();
        builder.ConfigureEventInbox();
        builder.Entity<OutgoingEventRecord>()
            .ToTable($"{ChatDbProperties.DbTablePrefix}_EventOutbox", ChatDbProperties.DbSchema);
        builder.Entity<IncomingEventRecord>(inbox =>
        {
            inbox.ToTable($"{ChatDbProperties.DbTablePrefix}_EventInbox", ChatDbProperties.DbSchema);
            inbox.HasIndex(record => record.MessageId).IsUnique();
            inbox.HasIndex(record => new { record.Status, record.NextRetryTime, record.CreationTime });
        });

        /* Configure all entities here. Example:

        builder.Entity<Question>(b =>
        {
            //Configure table & schema name
            b.ToTable(ChatDbProperties.DbTablePrefix + "Questions", ChatDbProperties.DbSchema);

            b.ConfigureByConvention();

            //Properties
            b.Property(q => q.Title).IsRequired().HasMaxLength(QuestionConsts.MaxTitleLength);

            //Relations
            b.HasMany(question => question.Tags).WithOne().HasForeignKey(qt => qt.QuestionId);

            //Indexes
            b.HasIndex(q => q.CreationTime);
        });
        */



        builder.ConfigEntities<ChatDomainModule>(ChatDbProperties.DbTablePrefix, ChatDbProperties.DbSchema);
        builder.Entity<IczpNet.Chat.Calls.CallWebhookEvent>(b =>
        {
            b.HasIndex(x => new { x.RecordingNextAttemptAtUtc, x.Id })
                .HasFilter("[RecordingNextAttemptAtUtc] IS NOT NULL");
        });
        builder.Entity<IczpNet.Chat.Calls.CallRecording>(b =>
        {
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.CallId, x.RoomEpoch, x.RecordingSeq }).IsUnique();
            b.HasIndex(x => x.EgressId).IsUnique().HasFilter("[EgressId] IS NOT NULL");
            b.HasIndex(x => new { x.Bucket, x.ObjectKey }).IsUnique();
            b.HasIndex(x => new { x.NextAttemptAtUtc, x.Id }).HasFilter("[NextAttemptAtUtc] IS NOT NULL");
            b.HasIndex(x => new { x.Status, x.ExpiresAtUtc, x.Id });
            b.HasOne<IczpNet.Chat.Calls.CallRecord>().WithMany().HasForeignKey(x => x.CallId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IczpNet.Chat.Calls.CallRecordingConsent>(b =>
        {
            b.HasIndex(x => new { x.CallId, x.RoomEpoch, x.CallParticipantId, x.RequestId }).IsUnique();
            b.HasIndex(x => new { x.CallId, x.RoomEpoch, x.CallParticipantId, x.DecidedAtUtc });
            b.HasOne<IczpNet.Chat.Calls.CallParticipant>().WithMany().HasForeignKey(x => x.CallParticipantId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IczpNet.Chat.Calls.CallRecordingPlaybackGrant>(b =>
        {
            b.HasIndex(x => new { x.CallRecordingId, x.IssuedAtUtc });
            b.HasOne<IczpNet.Chat.Calls.CallRecording>().WithMany().HasForeignKey(x => x.CallRecordingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IczpNet.Chat.Calls.CallRecordingShare>(b =>
        {
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.SenderUserId, x.RequestId }).IsUnique();
            b.HasIndex(x => new { x.RecipientSessionUnitId, x.RevokedAtUtc, x.Id });
            b.HasIndex(x => new { x.CallRecordingId, x.CreatedAtUtc, x.Id });
            b.HasIndex(x => new { x.NextAttemptAtUtc, x.Id }).HasFilter("[NextAttemptAtUtc] IS NOT NULL");
            b.HasOne<IczpNet.Chat.Calls.CallRecording>().WithMany().HasForeignKey(x => x.CallRecordingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WebhookDeliveryLog>(delivery =>
        {
            delivery.ToTable($"{ChatDbProperties.DbTablePrefix}_WebhookDeliveryLog", ChatDbProperties.DbSchema);
            delivery.ConfigureByConvention();
            delivery.Property(item => item.DeliveryKey).IsRequired().HasMaxLength(96);
            delivery.Property(item => item.LastErrorCode).HasMaxLength(64);
            delivery.HasIndex(item => item.DeliveryKey).IsUnique();
            delivery.HasIndex(item => new { item.Status, item.NextAttemptAt, item.Id });
        });

        builder.Entity<ScheduledArticleMessage>(b =>
        {
            b.Property(x => x.InputJson).IsRequired();
            b.Property(x => x.LastError).HasMaxLength(512);
            b.HasIndex(x => new { x.Status, x.ScheduledAt, x.LeaseUntil });
            b.HasIndex(x => new { x.SenderSessionUnitId, x.CreationTime });
        });

        builder.Entity<AiRun>(b =>
        {
            //b.ToTable(ChatDbProperties.DbTablePrefix + "AiRuns", ChatDbProperties.DbSchema);
            b.Property(x => x.Provider).IsRequired().HasMaxLength(64);
            b.Property(x => x.LeaseOwner).HasMaxLength(128);
            b.Property(x => x.LastErrorCode).HasMaxLength(64);
            b.Property(x => x.LastErrorMessage).HasMaxLength(2048);
            b.HasIndex(x => x.SourceMessageId).IsUnique();
            b.HasIndex(x => new { x.Status, x.NextAttemptAt });
            b.HasIndex(x => new { x.SessionId, x.Status, x.CreationTime });
            b.HasIndex(x => new { x.Status, x.LeaseUntilTime });
        });

        builder.Entity<UrlSecurityRule>(b =>
        {
            b.Property(x => x.Host).IsRequired().HasMaxLength(256);
            b.Property(x => x.Reason).HasMaxLength(512);
            b.HasIndex(x => x.Host);
            b.HasIndex(x => new { x.Host, x.IsEnabled });
            b.HasIndex(x => x.Level);
        });

        builder.Entity<SecurityReport>(b =>
        {
            b.Property(x => x.TargetType).IsRequired().HasMaxLength(64);
            b.Property(x => x.TargetContent).IsRequired().HasMaxLength(1024);
            b.Property(x => x.Reason).IsRequired().HasMaxLength(128);
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.AuditRemark).HasMaxLength(1024);
            b.HasIndex(x => x.TargetContent);
            b.HasIndex(x => x.Status);
            b.HasIndex(x => x.CreationTime);
        });

        builder.Entity<QrCode>(b =>
        {
            b.Property(x => x.Code).IsRequired().HasMaxLength(64);
            b.Property(x => x.Title).HasMaxLength(200);
            b.Property(x => x.Content).HasMaxLength(1024);
            b.Property(x => x.PayloadJson).HasMaxLength(2000);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => new { x.OwnerId, x.Scene, x.IsPermanent, x.IsEnabled });
            b.HasIndex(x => x.ExpirationTime);
            b.HasOne(x => x.Owner)
                .WithMany()
                .HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            b.HasOne(x => x.Inviter)
                .WithMany()
                .HasForeignKey(x => x.InviterId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        builder.Entity<IczpNet.Chat.SessionSections.Announcements.SessionAnnouncement>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + "SessionAnnouncement", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasOne(x => x.Session).WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.ChatObject).WithMany().HasForeignKey(x => x.ChatObjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.PublisherSessionUnit).WithMany().HasForeignKey(x => x.PublisherSessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.PublisherChatObject).WithMany().HasForeignKey(x => x.PublisherChatObjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.ReviewerSessionUnit).WithMany().HasForeignKey(x => x.ReviewerSessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.ReviewerChatObject).WithMany().HasForeignKey(x => x.ReviewerChatObjectId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });

        builder.Entity<IczpNet.Chat.SessionSections.Announcements.SessionAnnouncementReceipt>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + "SessionAnnouncementReceipt", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedOnAdd();
            b.HasOne(x => x.Announcement).WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne(x => x.SessionUnit).WithMany().HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.ChatObject).WithMany().HasForeignKey(x => x.ChatObjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        builder.Entity<IczpNet.Chat.SessionSections.Announcements.SessionAnnouncementRevision>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + "SessionAnnouncementRevision", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasOne(x => x.Announcement).WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.HasOne(x => x.EditorSessionUnit).WithMany().HasForeignKey(x => x.EditorSessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne(x => x.EditorChatObject).WithMany().HasForeignKey(x => x.EditorChatObjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        ConfigMessageTemplateEntitys(builder);
        //ForEachEntitys(builder);
        //ConfigKeys(builder);

        builder.Entity<DbTable>(b =>
        {
            b.HasNoKey();
            b.ToTable("TableRow", t => t.ExcludeFromMigrations());
        });

        builder.Entity<ChatObject>(b =>
        {
            //b.Property<long>(nameof(ChatObject.AutoId))
            //    .ValueGeneratedOnAdd()
            //    .HasColumnType("bigint")
            //    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);
            b.UseTptMappingStrategy();
        });
        builder.Entity<ConnectionChatObject>(b =>
        {
            b.HasKey(x => new { x.ChatObjectId, x.ConnectionId });
            b.HasOne(x => x.ChatObject).WithMany(x => x.ConnectionChatObjectList).HasForeignKey(x => x.ChatObjectId).OnDelete(DeleteBehavior.NoAction).IsRequired(false);
            b.HasOne(x => x.Connection).WithMany(x => x.ConnectionChatObjectList).HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.NoAction).IsRequired(false);
        });
        builder.Entity<ChatObjectEntryValue>(b =>
        {
            b.HasKey(x => new { x.OwnerId, x.EntryValueId });
            b.HasOne(x => x.Owner).WithMany(x => x.Entries).HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction).IsRequired(false);
            b.HasOne(x => x.EntryValue).WithMany(x => x.ChatObjectEntryValueList).HasForeignKey(x => x.EntryValueId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });

        builder.Entity<ChatObjectCategoryUnit>(b =>
        {
            b.HasKey(x => new { x.ChatObjectId, x.CategoryId });
            b.HasOne(x => x.Category).WithMany(x => x.ChatObjectCategoryUnitList).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.ChatObject).WithMany(x => x.ChatObjectCategoryUnitList).HasForeignKey(x => x.ChatObjectId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<ArticleMessage>(b =>
        {
            b.HasKey(x => new { x.MessageId, x.ArticleId });
            b.HasOne(x => x.Article).WithMany(x => x.MessageList).HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.Message).WithMany(x => x.ArticleMessageList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });

        builder.Entity<HistoryMessage>(b =>
        {
            b.HasKey(x => new { x.MessageId, x.HistoryContentId });
            b.HasOne(x => x.Message).WithMany(x => x.HistoryMessageList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.HistoryContent).WithMany(x => x.HistoryMessageList).HasForeignKey(x => x.HistoryContentId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<MessageWord>(b =>
        {
            b.HasKey(x => new { x.MessageId, x.WordId });
            b.HasOne(x => x.Message).WithMany(x => x.MessageWordList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.Word).WithMany(x => x.MessageWordList).HasForeignKey(x => x.WordId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });

        builder.Entity<SessionUnitEntryValue>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.EntryValueId });
            b.HasOne(x => x.SessionUnit).WithMany(x => x.Entries).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.EntryValue).WithMany(x => x.SessionUnitEntryValueList).HasForeignKey(x => x.EntryValueId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<SessionUnitTag>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.SessionTagId });
            b.HasOne(x => x.SessionUnit).WithMany(x => x.SessionUnitTagList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.SessionTag).WithMany(x => x.SessionUnitTagList).HasForeignKey(x => x.SessionTagId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);

        });
        builder.Entity<SessionUnitContactTag>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.TagId });
            b.HasOne(x => x.SessionUnit).WithMany(x => x.SessionUnitContactTagList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.Tag).WithMany(x => x.SessionUnitContactTagList).HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });

        builder.Entity<SessionUnitRole>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.SessionRoleId });
            b.HasOne(x => x.SessionUnit).WithMany(x => x.SessionUnitRoleList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.SessionRole).WithMany(x => x.SessionUnitRoleList).HasForeignKey(x => x.SessionRoleId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<SessionUnitOrganization>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.SessionOrganizationId });
            b.HasOne(x => x.SessionUnit).WithMany(x => x.SessionUnitOrganizationList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.SessionOrganization).WithMany(x => x.SessionUnitOrganizationList).HasForeignKey(x => x.SessionOrganizationId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<SessionOrganizationRole>(b =>
        {
            b.HasKey(x => new { x.SessionOrganizationId, x.SessionRoleId });
            b.HasIndex(x => x.SessionRoleId);
            b.HasOne(x => x.SessionOrganization).WithMany().HasForeignKey(x => x.SessionOrganizationId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.SessionRole).WithMany().HasForeignKey(x => x.SessionRoleId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<SessionPermissionRoleGrant>(b =>
        {
            b.HasKey(x => new { x.DefinitionId, x.RoleId });
            b.HasOne(x => x.Definition).WithMany(x => x.RoleGrantList).HasForeignKey(x => x.DefinitionId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.Role).WithMany(x => x.GrantList).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });
        builder.Entity<SessionPermissionUnitGrant>(b =>
        {
            b.HasKey(x => new { x.DefinitionId, x.SessionUnitId });
            b.HasOne(x => x.Definition).WithMany(x => x.UnitGrantList).HasForeignKey(x => x.DefinitionId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.GrantList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
        });

        builder.Entity<Follow>(entity =>
        {
            entity.HasKey(x => new { x.OwnerSessionUnitId, x.DestinationSessionUnitId });

            // OwnerSessionUnit 关系
            entity.HasOne(e => e.OwnerSessionUnit)
                .WithMany(su => su.FollowingList)
                .HasForeignKey(e => e.OwnerSessionUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);

            // DestinationSessionUnit 关系
            entity.HasOne(e => e.DestinationSessionUnit)
                .WithMany(su => su.FollowerList)
                .HasForeignKey(e => e.DestinationSessionUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);

            // ChatObject 关系（可选）
            entity.HasOne(e => e.Owner)
                .WithMany(su => su.FollowingList)
                .HasForeignKey(e => e.OwnerId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Destination)
                .WithMany(su => su.FollowerList)
                .HasForeignKey(e => e.DestinationId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<MessageReminder>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasIndex(x => x.CreationTime).IsDescending([true]);

            b.HasOne(x => x.Message).WithMany(x => x.MessageReminderList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.ReminderList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);

        });
        builder.Entity<MessageFollower>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.MessageFollowerList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.MessageFollowerList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });

        builder.Entity<FavoritedRecorder>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.FavoriteList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.FavoriteList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);

        });
        builder.Entity<OpenedRecorder>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.OpenedRecorderList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.OpenedRecorderList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });
        builder.Entity<ReadedRecorder>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.ReadedRecorderList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.ReadedRecorderList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });
        builder.Entity<DeletedRecorder>(b =>
        {

            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.DeletedList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.DeletedRecorderList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);

            ////ChatGPT 优化 2025.11.20
            //b.HasIndex(x => new { x.SessionUnitId, x.MessageId }).HasDatabaseName("IX_Chat_DeletedRecorder_MessageUnit");
        });

        builder.Entity<Scoped>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId, x.MessageId });
            b.HasOne(x => x.Message).WithMany(x => x.ScopedList).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
            b.HasOne(x => x.SessionUnit).WithMany(x => x.ScopedList).HasForeignKey(x => x.SessionUnitId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);
        });

        builder.Entity<TextContentWord>(b =>
        {
            b.HasKey(x => new { x.TextContentId, x.WordId });
            b.HasOne(x => x.Word).WithMany(x => x.TextContentWordList).HasForeignKey(x => x.WordId).OnDelete(DeleteBehavior.Cascade).IsRequired(false);
            b.HasOne(x => x.TextContent).WithMany(x => x.TextContentWordList).HasForeignKey(x => x.TextContentId).OnDelete(DeleteBehavior.Restrict).IsRequired(false);

        });

        builder.Entity<ReadedCounter>(b => { b.HasKey(x => new { x.MessageId }); });
        builder.Entity<OpenedCounter>(b => { b.HasKey(x => new { x.MessageId }); });
        builder.Entity<FavoritedCounter>(b => { b.HasKey(x => new { x.MessageId }); });
        builder.Entity<DeletedCounter>(b => { b.HasKey(x => new { x.MessageId }); });


        builder.Entity<SessionUnitCounter>(b => { b.HasKey(x => new { x.SessionUnitId }); });
        builder.Entity<SessionUnitSetting>(b =>
        {
            b.HasKey(x => new { x.SessionUnitId });
            b.Property(x => x.CounterVersion).IsConcurrencyToken();
        });

        builder.Entity<SessionUnit>(b =>
        {
            b.HasOne(x => x.Setting).WithOne(x => x.SessionUnit).HasForeignKey<SessionUnitSetting>(x => x.SessionUnitId).IsRequired(false);
            b.HasOne(x => x.Counter).WithOne(x => x.SessionUnit).HasForeignKey<SessionUnitCounter>(x => x.SessionUnitId).IsRequired(true);

            // 唯一约束：同一个会话 OwnerId 只能有一条记录
            b.HasIndex(x => new { x.OwnerId, x.SessionId }).IsUnique();

            // 唯一约束：会话好友 只能有一条记录
            b.HasIndex(x => new { x.OwnerId, x.DestinationId }).IsUnique();

            // 外键
            b.HasOne(x => x.Owner)
                .WithMany(x => x.OwnerSessionUnitList)
                .HasForeignKey(x => x.OwnerId)
                .OnDelete(DeleteBehavior.Restrict); //DeleteBehavior.Restrict: 删除 ChatObject（用户）时，系统应该阻止删除


            // 外键
            b.HasOne(x => x.Destination)
                .WithMany(x => x.DestinationSessionUnitList)
                .HasForeignKey(x => x.DestinationId)
                .OnDelete(DeleteBehavior.Restrict); //DeleteBehavior.Restrict: 删除 ChatObject（用户）时，系统应该阻止删除

            //b.HasOne(x => x.Box)
            //    .WithMany(x => x.SessionUnitList)
            //    .HasForeignKey(x => x.BoxId)
            //    //.IsRequired()
            //    .OnDelete(DeleteBehavior.SetNull);

        });

        builder.Entity<SessionUnit>().Navigation(x => x.Setting).AutoInclude();

        builder.Entity<Developer>(b =>
        {
            b.HasKey(x => x.OwnerId);
            b.HasOne(x => x.Owner).WithOne(x => x.Developer).HasForeignKey<Developer>(x => x.OwnerId).IsRequired(false);
        });

        builder.Entity<HttpResponse>(b =>
        {
            b.HasKey(x => new { x.HttpRequestId });
            b.HasOne(x => x.HttpRequest).WithOne(x => x.Response).HasForeignKey<HttpResponse>(x => x.HttpRequestId).IsRequired(false);
        });

        builder.Entity<BlobObject>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(BlobObject)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.StorageScope).IsRequired().HasMaxLength(64);
            b.Property(x => x.Container).IsRequired().HasMaxLength(50);
            b.Property(x => x.StorageName).IsRequired().HasMaxLength(500);
            b.Property(x => x.Sha256).IsRequired().HasMaxLength(64);
            b.Property(x => x.MimeType).HasMaxLength(128);
            b.HasIndex(x => new { x.StorageScope, x.Container, x.Sha256, x.FileSize })
                .IsUnique()
                .HasFilter("IsDeleted = 0");
            b.HasIndex(x => new { x.Status, x.CreationTime });
        });

        builder.Entity<AttachmentProcessingResult>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(AttachmentProcessingResult)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.StorageScope).IsRequired().HasMaxLength(64);
            b.Property(x => x.Container).IsRequired().HasMaxLength(50);
            b.Property(x => x.SourceSha256).IsRequired().HasMaxLength(64);
            b.Property(x => x.RecipeHash).IsRequired().HasMaxLength(64);
            b.Property(x => x.OutputMimeType).HasMaxLength(128);
            b.Property(x => x.OutputSuffix).HasMaxLength(16);
            b.Property(x => x.MetadataJson).HasMaxLength(2000);
            b.Property(x => x.LeaseOwner).HasMaxLength(128);
            b.Property(x => x.LastError).HasMaxLength(1024);
            b.Property(x => x.Version).IsConcurrencyToken();
            b.HasIndex(x => new
            {
                x.StorageScope,
                x.Container,
                x.SourceSha256,
                x.SourceFileSize,
                x.MediaType,
                x.OutputRole,
                x.RecipeHash
            }).IsUnique().HasFilter("IsDeleted = 0");
            b.HasIndex(x => x.OutputStorageObjectId);
            b.HasIndex(x => new { x.Status, x.LeaseExpireTime });
        });

        builder.Entity<AttachmentProcessingWaiter>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(AttachmentProcessingWaiter)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => new { x.MessageId, x.OutputRole })
                .IsUnique()
                .HasFilter("IsDeleted = 0");
            b.HasIndex(x => new { x.ProcessingResultId, x.Status });
        });

        builder.Entity<BlobReuseRecord>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(BlobReuseRecord)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.ClientUploadId).IsRequired().HasMaxLength(64);
            b.Property(x => x.FileNameDigest).IsRequired().HasMaxLength(64);
            b.Property(x => x.ResultJson).IsRequired().HasMaxLength(4000);
            b.HasIndex(x => new { x.UserId, x.SessionUnitId, x.SourcePrimaryBlobId, x.ClientUploadId })
                .IsUnique()
                .HasFilter("IsDeleted = 0");
            b.HasIndex(x => x.ExpireTime);
        });

        builder.Entity<VideoGifPropagationOutbox>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(VideoGifPropagationOutbox)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.GifUrl).IsRequired().HasMaxLength(1024);
            b.Property(x => x.LastError).HasMaxLength(2000);
            b.HasIndex(x => new { x.ProcessedTime, x.NextRetryTime });
        });

        builder.Entity<Blob>(b =>
        {
            b.HasOne(x => x.StorageObject)
                .WithMany()
                .HasForeignKey(x => x.StorageObjectId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        builder.Entity<BlobContent>(b =>
        {
            b.HasKey(x => new { x.BlobId });
            b.HasOne(x => x.Blob).WithOne(x => x.Content).HasForeignKey<BlobContent>(x => x.BlobId).OnDelete(DeleteBehavior.NoAction).IsRequired(false);
        });

        builder.Entity<BlobMessageRef>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(BlobMessageRef)}", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasOne(x => x.Blob).WithMany().HasForeignKey(x => x.BlobId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.NoAction);
        });



        builder.Entity<MessageChange>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_MessageChange", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedOnAdd();
            b.Property(x => x.Description).HasMaxLength(500);
            b.HasIndex(x => x.MessageId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.SessionId, x.Id });
            b.HasIndex(x => new { x.IsDeleted, x.DeletionTime });
        });
        builder.Entity<MessageChangeCursor>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_MessageChangeCursor", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => x.Id);
            b.Property(x => x.DeviceId).IsRequired().HasMaxLength(200);
            b.HasIndex(x => new { x.TenantId, x.UserId, x.ChatObjectId, x.DeviceId })
                .IsUnique()
                .HasFilter(null);
        });
        builder.Entity<SessionUnitDisposal>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_SessionUnitDisposal", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedOnAdd();
            b.Property(x => x.Description).HasMaxLength(256);
            b.HasIndex(x => new { x.OwnerId, x.Id });
            b.HasIndex(x => x.CreationTime);
        });
        builder.Entity<Message>(b =>
            {
                if (ChatDbProperties.UseSnowflakeMessageId)
                {
                    b.Property(x => x.Id).ValueGeneratedNever();
                }

                b.HasIndex(message => new { message.SenderSessionUnitId, message.ClientMessageId })
                .HasDatabaseName(MessageRepository.ClientMessageIdIndexName)
                .IsUnique()
                .HasFilter("[SenderSessionUnitId] IS NOT NULL AND [ClientMessageId] IS NOT NULL");

                b.HasIndex(x => new { x.SessionId, x.SessionSeq }).IsUnique().HasFilter(null);
                b.HasOne<MessageChange>()
                    .WithMany()
                    .HasForeignKey(x => x.MessageChangeId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasIndex(x => x.MessageChangeId);
                var _prefix = $"{ChatDbProperties.DbTablePrefix}_{nameof(Message)}_MapTo";
                b.HasMany(x => x.CmdContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(CmdContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.TextContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(TextContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.HtmlContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(HtmlContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.ArticleContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(ArticleContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.LinkContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(LinkContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.ImageContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(ImageContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.SoundContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(SoundContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.VideoContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(VideoContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.FileContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(FileContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.LocationContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(LocationContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.ContactsContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(ContactsContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.RedEnvelopeContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(RedEnvelopeContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.HistoryContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(HistoryContent)}", ChatDbProperties.DbSchema));
                b.HasMany(x => x.TemplateContentList).WithMany(x => x.MessageList).UsingEntity(x => x.ToTable($"{_prefix}_{nameof(TemplateContent)}", ChatDbProperties.DbSchema));
                //b.Property<long>(nameof(Message.AutoId))
                //    .ValueGeneratedOnAdd()
                //    .HasColumnType("bigint")
                //    //.HasColumnType("uniqueidentifier")
                //    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                b.HasOne(x => x.ReadedCounter).WithOne(x => x.Message).HasForeignKey<ReadedCounter>(x => x.MessageId).IsRequired(true);
                b.HasOne(x => x.OpenedCounter).WithOne(x => x.Message).HasForeignKey<OpenedCounter>(x => x.MessageId).IsRequired(true);
                b.HasOne(x => x.FavoritedCounter).WithOne(x => x.Message).HasForeignKey<FavoritedCounter>(x => x.MessageId).IsRequired(true);
                b.HasOne(x => x.DeletedCounter).WithOne(x => x.Message).HasForeignKey<DeletedCounter>(x => x.MessageId).IsRequired(true);

                //ChatGPT 优化 2025.11.20
                //b.HasIndex(x => new { x.SessionId, x.IsDeleted, x.IsPrivate }).HasDatabaseName("IX_ChatMessage_CountQuery").IncludeProperties(x => new { x.Id, x.SenderSessionUnitId, x.ReceiverSessionUnitId });


                // 优化 GetList COUNT 的关键索引
                //b.HasIndex(x => new
                //{
                //    x.SessionId,
                //    x.IsDeleted,
                //    x.IsPrivate,
                //    x.SenderSessionUnitId,
                //    x.ReceiverSessionUnitId
                //})
                //.HasDatabaseName("IX_Message_Session_Count")
                //.IncludeProperties(x => new { x.Id });

                var indexBuilder1 = b.HasIndex(x => new { x.SessionId, x.IsDeleted, x.IsPrivate })
                                     .HasDatabaseName("IX_ChatMessage_CountQuery");

                SqlServerIndexBuilderExtensions.IncludeProperties(indexBuilder1, x => new {
                    x.Id,
                    x.SenderSessionUnitId,
                    x.ReceiverSessionUnitId
                });

                var indexBuilder2 = b.HasIndex(x => new {
                    x.SessionId,
                    x.IsDeleted,
                    x.IsPrivate,
                    x.SenderSessionUnitId,
                    x.ReceiverSessionUnitId
                })
                .HasDatabaseName("IX_Message_Session_Count");

                SqlServerIndexBuilderExtensions.IncludeProperties(indexBuilder2, x => new { x.Id });

            });

        builder.Entity<SessionUnitMessage>(b =>
        {
            // 主键，自增 Id
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedOnAdd();

            // 唯一约束：一个 SessionUnit 对同一 message 只能有一条记录
            b.HasIndex(x => new { x.SessionUnitId, x.MessageId }).IsUnique();

            // MessageId 单字段查询（比如通过消息找所有 SessionUnitMessage）
            b.HasIndex(x => x.MessageId).IsDescending(true);

            // 已读查询
            b.HasIndex(x => new { x.SessionUnitId, x.IsRead });

            // 是否关注
            b.HasIndex(x => new { x.SessionUnitId, x.IsFollowing });

            // 是否收藏
            b.HasIndex(x => new { x.SessionUnitId, x.IsFavorited });

            // 创建时间排序（用于按时间分页）
            b.HasIndex(x => x.CreationTime).IsDescending(true);

            // 外键
            b.HasOne(x => x.SessionUnit)
                .WithMany()
                .HasForeignKey(x => x.SessionUnitId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Message)
                .WithMany()
                .HasForeignKey(x => x.MessageId)
                .OnDelete(DeleteBehavior.Cascade);

        });

        builder.Entity<MessageReportFact>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_MessageReportFact", ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Id).ValueGeneratedOnAdd();
            b.Property(x => x.AppliedBatchId).IsConcurrencyToken();
            b.HasIndex(x => new { x.MessageId, x.ReportType }).IsUnique();
            b.HasIndex(x => new { x.AppliedBatchId, x.Id }).HasFilter("[AppliedBatchId] IS NULL");
            b.HasIndex(x => new { x.ReportType, x.AppliedBatchId, x.DateBucket, x.SessionId, x.MessageType })
                .HasFilter("[AppliedBatchId] IS NULL");
        });

        builder.Entity<MessageReportDay>(b =>
        {
            b.Property(x => x.AppliedThroughBatchId).HasDefaultValue(0L).IsConcurrencyToken();
            b.Property(x => x.Count).IsConcurrencyToken();
            b.HasIndex(x => new { x.SessionId, x.MessageType }).IsUnique(false);
            b.HasIndex(x => new { x.SessionId, x.DateBucket, x.MessageType }).IsUnique(true);
            b.HasIndex(x => x.SessionId);
            b.HasIndex(x => x.MessageType);
            //b.Property(x => x.MessageType).HasConversion<string>().HasMaxLength(32);
        });
        builder.Entity<MessageReportMonth>(b =>
        {
            b.Property(x => x.AppliedThroughBatchId).HasDefaultValue(0L).IsConcurrencyToken();
            b.Property(x => x.Count).IsConcurrencyToken();
            b.HasIndex(x => new { x.SessionId, x.MessageType }).IsUnique(false);
            b.HasIndex(x => new { x.SessionId, x.DateBucket, x.MessageType }).IsUnique(true);
            b.HasIndex(x => x.SessionId);
            b.HasIndex(x => x.MessageType);
            //b.Property(x => x.MessageType).HasConversion<string>().HasMaxLength(32);
        });
        builder.Entity<MessageReportHour>(b =>
        {
            b.Property(x => x.AppliedThroughBatchId).HasDefaultValue(0L).IsConcurrencyToken();
            b.Property(x => x.Count).IsConcurrencyToken();
            b.HasIndex(x => new { x.SessionId, x.MessageType }).IsUnique(false);
            b.HasIndex(x => new { x.SessionId, x.DateBucket, x.MessageType }).IsUnique(true);
            b.HasIndex(x => x.SessionId);
            b.HasIndex(x => x.MessageType);
            //b.Property(x => x.MessageType).HasConversion<string>().HasMaxLength(32);
        });

        builder.Entity<TemplateContent>(b =>
        {
            b.ConfigureByConvention();
            b.Property(x => x.FallbackText).IsRequired().HasMaxLength(MessageTemplateConsts.MaxFallbackTextLength);
            b.Property(x => x.SnapshotJson).IsRequired();
            b.HasIndex(x => x.TemplateId);
        });

        builder.Entity<MessageTemplateDefinition>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(MessageTemplateDefinition), ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(MessageTemplateConsts.MaxNameLength);
            b.Property(x => x.Description).HasMaxLength(MessageTemplateConsts.MaxDescriptionLength);
            b.Property(x => x.DraftJson).IsRequired();
            b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.TenantId, x.OwnerId });
            b.HasIndex(x => new { x.TenantId, x.Visibility, x.IsEnabled });
        });

        builder.Entity<MessageTemplateRevision>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(MessageTemplateRevision), ChatDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.DefinitionJson).IsRequired();
            b.Property(x => x.DefinitionHash).IsRequired().HasMaxLength(64);
            b.HasIndex(x => new { x.TemplateId, x.Version }).IsUnique();
            b.HasOne(x => x.Template).WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<SnowflakeNodeLease>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(SnowflakeNodeLease)}", ChatDbProperties.DbSchema);
            b.HasKey(x => x.WorkerId);
            b.Property(x => x.WorkerId).ValueGeneratedNever();
            b.Property(x => x.OwnerInstance).HasMaxLength(128);
        });

        builder.Entity<PendingMessageWrite>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_PendingMessageWrite", ChatDbProperties.DbSchema);
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Payload).IsRequired();
            b.Property(x => x.ClientMessageId).IsRequired().HasMaxLength(26);
            b.HasIndex(x => new { x.SessionId, x.SessionSeq }).IsUnique();
            b.HasIndex(x => new { x.SenderSessionUnitId, x.ClientMessageId }).IsUnique();
        });

        builder.Entity<IdWatermark>(b =>
        {
            b.ToTable($"{ChatDbProperties.DbTablePrefix}_{nameof(IdWatermark)}", ChatDbProperties.DbSchema);
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(64).ValueGeneratedNever();
        });

    }

    public static void ForEachEntitys(this ModelBuilder builder)
    {
        var moduleType = typeof(ChatDomainModule);

        string entityNamespace = moduleType.Namespace;

        var entityTypes = moduleType.Assembly.GetExportedTypes()
                .Where(t => t.Namespace.StartsWith(entityNamespace) && !t.IsAbstract
                    && t.GetInterfaces().Any(x => typeof(IEntity).IsAssignableFrom(x) || x.IsGenericType && typeof(IEntity<>).IsAssignableFrom(x.GetGenericTypeDefinition())))
                .Where(t => t.GetCustomAttribute<NotMappedAttribute>() == null);


        //foreach (var t in entityTypes)
        //{
        //    builder.Entity(t, ConfigureEnums);
        //}
    }

    private static void ConfigMessageTemplateEntitys(this ModelBuilder builder)
    {
        var moduleType = typeof(ChatDomainModule);

        string entityNamespace = moduleType.Namespace;

        var entityTypes = moduleType.Assembly.GetExportedTypes()
                .Where(t => t.Namespace.StartsWith(entityNamespace) && !t.IsAbstract
                    && t.GetInterfaces().Any(x => typeof(IContentEntity).IsAssignableFrom(x)));

        var _prefix = $"{ChatDbProperties.DbTablePrefix}_{nameof(Message)}_Template";

        foreach (var t in entityTypes)
        {
            builder.Entity(t, b =>
            {
                var tableAttribute = t.GetCustomAttribute<TableAttribute>();

                if (tableAttribute == null)
                {
                    b.ToTable($"{_prefix}_{t.Name}", ChatDbProperties.DbSchema);
                }
            });
        }

    }

    private static void ConfigKeys(this ModelBuilder builder)
    {
        var moduleType = typeof(ChatDomainModule);

        string entityNamespace = moduleType.Namespace;

        var entityTypes = moduleType.Assembly.GetExportedTypes()
                .Where(t => t.Namespace.StartsWith(entityNamespace) && !t.IsAbstract
                    && t.GetInterfaces().Any(x => typeof(IEntity).IsAssignableFrom(x)));

        foreach (var t in entityTypes)
        {
            builder.Entity(t, b =>
            {
                var keyAttributes = t.GetCustomAttributes<HasKeyAttribute>();

                foreach (var keyAttribute in keyAttributes)
                {
                    b.HasKey(keyAttribute.PropertyNames.ToArray());
                }
            });
        }

        builder.Entity<IczpNet.Chat.Calls.CallRecord>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(IczpNet.Chat.Calls.CallRecord), ChatDbProperties.DbSchema);
            b.Property(x => x.StateVersion).IsConcurrencyToken();
            b.HasIndex(x => x.SessionId)
                .IsUnique()
                .HasDatabaseName("UX_Chat_CallRecord_ActiveGroupSession")
                .HasFilter("[CallMode] = 2 AND [State] <> 4");
            b.HasIndex(x => new { x.State, x.NextCheckAt });
            b.HasIndex(x => x.SummaryClientMessageId).IsUnique();
            b.HasIndex(x => x.SummaryMessageId).IsUnique().HasFilter("[SummaryMessageId] IS NOT NULL");
        });

        builder.Entity<IczpNet.Chat.Calls.CallParticipant>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(IczpNet.Chat.Calls.CallParticipant), ChatDbProperties.DbSchema);
            b.HasIndex(x => new { x.CallId, x.SessionUnitId }).IsUnique();
            b.HasIndex(x => x.OwnerId)
                .IsUnique()
                .HasDatabaseName("UX_Chat_CallParticipant_ActiveOwner")
                .HasFilter("[IsActiveBusy] = 1");
        });

        builder.Entity<IczpNet.Chat.Calls.CallRoomLifecycle>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(IczpNet.Chat.Calls.CallRoomLifecycle), ChatDbProperties.DbSchema);
            b.HasIndex(x => new { x.CallId, x.RoomEpoch }).IsUnique();
            b.HasIndex(x => new { x.ActionState, x.NextRetryAt });
        });

        builder.Entity<IczpNet.Chat.Calls.CallIdempotencyRecord>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(IczpNet.Chat.Calls.CallIdempotencyRecord), ChatDbProperties.DbSchema);
            b.HasIndex(x => new { x.SessionUnitId, x.DeviceId, x.Action, x.RequestId }).IsUnique();
        });

        builder.Entity<IczpNet.Chat.Calls.CallWebhookEvent>(b =>
        {
            b.ToTable(ChatDbProperties.DbTablePrefix + nameof(IczpNet.Chat.Calls.CallWebhookEvent), ChatDbProperties.DbSchema);
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(128);
        });
    }

    public static void ConfigureEnums(this EntityTypeBuilder b)
    {
        foreach (var prop in b.Metadata.GetProperties())
        {
            if (prop.Name.Equals("ExtraProperties", StringComparison.CurrentCulture))
            {
                continue;
            }

            var propType = prop.ClrType;

            if (propType.IsGenericType)
            {
                propType = Nullable.GetUnderlyingType(propType);
            }

            if (!propType.IsEnum)
            {
                continue;
            }

            b.Property(prop.Name).HasConversion<string>().HasMaxLength(20);

            b.HasIndex(prop.Name);
        }
    }
}
