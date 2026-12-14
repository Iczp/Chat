using IczpNet.Chat.Ai;
using IczpNet.Chat.AiRuns;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.ChatObjectTypes;
using IczpNet.Chat.Developers;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using IczpNet.Chat.Sessions;
using IczpNet.Chat.SessionUnits;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.DistributedEvents;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Modularity;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Xunit;

namespace IczpNet.Chat.EntityFrameworkCore;

[DependsOn(typeof(MessageQueryReviewTestModule))]
public class MessageReportOutboxTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var redis = Substitute.For<IConnectionMultiplexer>();
        redis.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(Substitute.For<IDatabase>());
        context.Services.AddSingleton(redis);
        Configure<MessageReportOptions>(options => options.DurableFactsEnabled = true);
        Configure<AiRunDispatcherOptions>(options => options.DurableDispatchEnabled = true);
        Configure<MessageOptions>(options => options.DurableRealtimeDispatchEnabled = true);
        Configure<MessageOptions>(options => options.DurableCallCenterDispatchEnabled = true);
        Configure<MessageOptions>(options => options.DurableDeveloperDispatchEnabled = true);
        context.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IMessageRepository>()));
        context.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IChatObjectManager>()));
        context.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IAiResolver>()));
        context.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IDeveloperManager>()));
        context.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IHttpClientFactory>()));
        Configure<AbpDistributedEventBusOptions>(options =>
            options.Outboxes.Configure(ChatEntityFrameworkCoreModule.MessageOutboxName, outbox =>
            {
                outbox.UseDbContext<ChatDbContext>();
                outbox.Selector = type => type == typeof(MessageReportRequestedEto) ||
                    type == typeof(MessageRealtimeRequestedEto) ||
                    type == typeof(MessageCallCenterRequestedEto) ||
                    type == typeof(MessageDeveloperRequestedEto) ||
                    type == typeof(MessageAiRequestedEto) || type == typeof(MessageSentEto);
                outbox.IsSendingEnabled = false;
            }));
    }
}

[Collection("MessageQueryReview")]
public class MessageReportOutbox_Tests : ChatTestBase<MessageReportOutboxTestModule>
{
    [Fact]
    public async Task New_message_and_outbox_records_commit_and_roll_back_together()
    {
        const long committedId = 701;
        const long rolledBackId = 702;
        var contextProvider = ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>();
        var transaction = new AbpUnitOfWorkOptions { IsTransactional = true };
        await WithUnitOfWorkAsync(transaction, async () => await AddMessageAsync(committedId));

        using (var unitOfWork = ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin(transaction))
        {
            var message = await AddMessageAsync(rolledBackId);
            var handler = ServiceProvider.GetRequiredService<PublishDistributedEventForMessageCreatedLocalEventHandler>();
            await handler.HandleEventAsync(new EntityCreatedEventData<Message>(message));
            await unitOfWork.SaveChangesAsync();
            var context = await contextProvider.GetDbContextAsync();
            Assert.Equal(2, await context.OutgoingEvents.CountAsync(row => row.EventName == "chat.message.report.v1"));
            Assert.Equal(2, await context.OutgoingEvents.CountAsync(row => row.EventName == "chat.message.realtime.v1"));
            await unitOfWork.RollbackAsync();
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var context = await contextProvider.GetDbContextAsync();
            Assert.True(await context.Message.AnyAsync(message => message.Id == committedId));
            Assert.False(await context.Message.AnyAsync(message => message.Id == rolledBackId));
            var outbox = await context.OutgoingEvents.OrderBy(row => row.EventName).ToListAsync();
            Assert.Equal(3, outbox.Count);
            Assert.Contains(outbox, row => row.EventName == "chat.message.report.v1");
            Assert.Contains(outbox, row => row.EventName == "chat.message.realtime.v1");
            Assert.DoesNotContain(outbox, row => row.EventName == "chat.message.ai.v1");
        });

        async Task<Message> AddMessageAsync(long messageId)
        {
            var context = await contextProvider.GetDbContextAsync();
            var sessionId = Guid.NewGuid();
            context.Add(new Session(sessionId, sessionId.ToString("N"), (Channels)0));
            var message = new Message(new SessionUnitCacheItem { SessionId = sessionId });
            message.SetSessionSeq(1);
            message.SetShortId(messageId.ToString());
            context.Add(message);
            context.Entry(message).Property(x => x.Id).CurrentValue = messageId;
            context.Entry(message).Property(x => x.SenderSessionUnitId).CurrentValue = null;
            context.Entry(message).Property(x => x.SenderId).CurrentValue = null;
            return message;
        }
    }

    [Fact]
    public async Task Batch_deferred_outbox_stages_multiple_messages_without_per_item_save_and_commits_or_rolls_back_atomically()
    {
        const long committedFirstId = 711;
        const long committedSecondId = 712;
        const long rolledBackId = 713;
        var contextProvider = ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>();
        var uowManager = ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var transaction = new AbpUnitOfWorkOptions { IsTransactional = true };

        using (var uow = uowManager.Begin(transaction, requiresNew: true))
        {
            uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
            var context = await contextProvider.GetDbContextAsync();
            var sessionId = Guid.NewGuid();
            context.Add(new Session(sessionId, sessionId.ToString("N"), (Channels)0));
            AddBatchMessage(context, sessionId, committedFirstId, 1);
            AddBatchMessage(context, sessionId, committedSecondId, 2);
            await uow.SaveChangesAsync();

            // Before CompleteAsync, deferred mode buffers outbox records in UnitOfWork rather than per-item SaveChanges.
            Assert.Equal(0, await context.OutgoingEvents.CountAsync());
            await uow.CompleteAsync();
        }

        using (var uow = uowManager.Begin(transaction, requiresNew: true))
        {
            uow.Items[PublishDistributedEventForMessageCreatedLocalEventHandler.DeferOutboxFlushItemKey] = true;
            var context = await contextProvider.GetDbContextAsync();
            var sessionId = Guid.NewGuid();
            context.Add(new Session(sessionId, sessionId.ToString("N"), (Channels)0));
            AddBatchMessage(context, sessionId, rolledBackId, 1);
            await uow.SaveChangesAsync();
            await uow.RollbackAsync();
        }

        await WithUnitOfWorkAsync(async () =>
        {
            var context = await contextProvider.GetDbContextAsync();
            Assert.True(await context.Message.AnyAsync(x => x.Id == committedFirstId));
            Assert.True(await context.Message.AnyAsync(x => x.Id == committedSecondId));
            Assert.False(await context.Message.AnyAsync(x => x.Id == rolledBackId));
            Assert.Equal(2, await context.OutgoingEvents.CountAsync(x => x.EventName == "chat.message.report.v1"));
            Assert.Equal(2, await context.OutgoingEvents.CountAsync(x => x.EventName == "chat.message.realtime.v1"));
            Assert.Equal(6, await context.OutgoingEvents.CountAsync());
        });

        static void AddBatchMessage(ChatDbContext context, Guid sessionId, long messageId, long seq)
        {
            var message = new Message(new SessionUnitCacheItem { SessionId = sessionId });
            message.SetSessionSeq(seq);
            message.SetShortId(messageId.ToString());
            context.Add(message);
            context.Entry(message).Property(x => x.Id).CurrentValue = messageId;
            context.Entry(message).Property(x => x.SenderSessionUnitId).CurrentValue = null;
            context.Entry(message).Property(x => x.SenderId).CurrentValue = null;
        }
    }

    [Fact]
    public async Task Ai_stage_uses_the_outbox_and_repeated_delivery_reuses_the_persisted_run()
    {
        var sessionId = Guid.NewGuid();
        var requesterId = Guid.NewGuid();
        const long messageId = 801;
        const long receiverId = 204;
        var message = new Message(new SessionUnitCacheItem
        {
            SessionId = sessionId,
            Id = requesterId,
            OwnerId = 203,
            DestinationId = receiverId,
            DestinationObjectType = ChatObjectTypeEnums.ShopKeeper
        });
        message.SetSessionSeq(9);
        await WithUnitOfWorkAsync(new AbpUnitOfWorkOptions { IsTransactional = true }, async () =>
        {
            var context = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            context.Entry(message).Property(x => x.Id).CurrentValue = messageId;
            var publisher = ServiceProvider.GetRequiredService<PublishDistributedEventForMessageCreatedLocalEventHandler>();
            await publisher.HandleEventAsync(new EntityCreatedEventData<Message>(message));
        });
        await WithUnitOfWorkAsync(async () =>
        {
            var context = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            Assert.Single(await context.OutgoingEvents.Where(row => row.EventName == "chat.message.ai.v1").ToListAsync());
            Assert.Single(await context.OutgoingEvents.Where(row => row.EventName == "chat.message.call-center.v1").ToListAsync());
            Assert.Single(await context.OutgoingEvents.Where(row => row.EventName == "chat.message.developer.v1").ToListAsync());
        });

        ServiceProvider.GetRequiredService<IMessageRepository>().FindAsync(messageId, includeDetails: false).Returns(message);
        ServiceProvider.GetRequiredService<IChatObjectManager>().GetItemByCacheAsync(receiverId)
            .Returns(new ChatObjectInfo { Code = "ai-provider-test" });
        ServiceProvider.GetRequiredService<IAiResolver>().HasProvider("ai-provider-test").Returns(true);
        var handler = ServiceProvider.GetRequiredService<MessageAiRequestedEventHandler>();
        var request = new MessageAiRequestedEto(null, messageId, sessionId, 9);
        await handler.HandleEventAsync(request);
        await handler.HandleEventAsync(request);

        ServiceProvider.GetRequiredService<IDeveloperManager>().IsEnabledAsync((long?)receiverId).Returns(true);
        var webhook = ServiceProvider.GetRequiredService<MessageDeveloperRequestedEventHandler>();
        var webhookRequest = new MessageDeveloperRequestedEto(null, messageId, sessionId, 9);
        var transaction = new AbpUnitOfWorkOptions { IsTransactional = true };
        await WithUnitOfWorkAsync(transaction, () => webhook.HandleEventAsync(webhookRequest));
        await WithUnitOfWorkAsync(transaction, () => webhook.HandleEventAsync(webhookRequest));

        await WithUnitOfWorkAsync(async () =>
        {
            var context = await ServiceProvider.GetRequiredService<IDbContextProvider<ChatDbContext>>().GetDbContextAsync();
            var run = Assert.Single(await context.Set<AiRun>().Where(run => run.SourceMessageId == messageId).ToListAsync());
            Assert.Equal(requesterId, run.RequesterSessionUnitId);
            Assert.Equal(AiRunStatus.Queued, run.Status);
            var delivery = Assert.Single(await context.Set<WebhookDeliveryLog>().ToListAsync());
            Assert.Equal(receiverId, delivery.TargetId);
            Assert.Equal($"message.created:{messageId}:{receiverId}", delivery.DeliveryKey);
        });
    }

    [Fact]
    public async Task Webhook_recovers_an_abandoned_schedule_and_only_the_current_lease_can_finish()
    {
        var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
        var deliveries = ServiceProvider.GetRequiredService<IWebhookDeliveryLogRepository>();
        var id = Guid.NewGuid();
        var oldLease = Guid.NewGuid();
        var newLease = Guid.NewGuid();
        var scheduledUntil = now.AddMinutes(1);
        var leasedUntil = scheduledUntil.AddMinutes(3);
        var token = CancellationToken.None;
        await WithUnitOfWorkAsync(async () =>
            await deliveries.InsertAsync(new WebhookDeliveryLog(id, null, 99L, 27L, "message.created:99:27", now)));

        await WithUnitOfWorkAsync(async () =>
        {
            Assert.Equal(id, Assert.Single(await deliveries.GetDueIdsAsync(now, 50, token)));
            Assert.True(await deliveries.TryScheduleAsync(id, now, scheduledUntil, token));
            Assert.False(await deliveries.TryScheduleAsync(id, now.AddSeconds(1), leasedUntil, token));
            Assert.True(await deliveries.TryScheduleAsync(id, scheduledUntil, scheduledUntil.AddMinutes(1), token));
            Assert.NotNull(await deliveries.TryClaimAsync(id, oldLease, leasedUntil, token));
            Assert.Null(await deliveries.TryClaimAsync(id, newLease, leasedUntil, token));
            Assert.True(await deliveries.TryScheduleAsync(id, leasedUntil, leasedUntil.AddMinutes(1), token));
            var recovered = await deliveries.TryClaimAsync(id, newLease, leasedUntil.AddMinutes(3), token);
            Assert.Equal(2, recovered.AttemptCount);
            Assert.False(await deliveries.FinishAsync(id, oldLease, WebhookDeliveryStatus.Delivered, leasedUntil, leasedUntil, 200, null));
            Assert.True(await deliveries.FinishAsync(id, newLease, WebhookDeliveryStatus.Delivered, leasedUntil, leasedUntil, 200, null));
            Assert.Empty(await deliveries.GetDueIdsAsync(leasedUntil.AddHours(1), 50, token));
        });
    }

    [Fact]
    public async Task Developer_job_retries_transient_http_with_the_same_key_and_ignores_terminal_duplicates()
    {
        const long messageId = 501;
        const long targetId = 502;
        const string deliveryKey = "message.created:501:502";
        var now = ServiceProvider.GetRequiredService<IClock>().Now;
        var deliveryId = Guid.NewGuid();
        var deliveries = ServiceProvider.GetRequiredService<IWebhookDeliveryLogRepository>();
        var receiver = new ChatObject("receiver", "receiver", new ChatObjectType("personal")
        {
            Name = "Personal",
            ObjectType = ChatObjectTypeEnums.Personal
        }, null)
        {
            Developer = new Developer
            {
                OwnerId = targetId,
                IsEnabled = true,
                PostUrl = "https://webhook.example.invalid",
                Token = "test-token",
                EncodingAesKey = Convert.ToBase64String(new byte[32]).TrimEnd('=')
            }
        };
        typeof(ChatObject).GetProperty(nameof(ChatObject.Id))!.SetValue(receiver, targetId);
        var message = new Message(new SessionUnitCacheItem { OwnerId = 503, DestinationId = targetId })
        {
            CreationTime = now
        };
        typeof(Message).GetProperty(nameof(Message.Id))!.SetValue(message, messageId);
        typeof(Message).GetProperty(nameof(Message.Receiver))!.SetValue(message, receiver);
        ServiceProvider.GetRequiredService<IMessageRepository>().FindAsync(messageId, includeDetails: false)
            .Returns(message);
        var http = new StubWebhookHandler();
        using var client = new HttpClient(http);
        ServiceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(DeveloperJob.DurableHttpClientName)
            .Returns(client);
        var job = ServiceProvider.GetRequiredService<DeveloperJob>();
        var args = new DeveloperJobArg { DeliveryId = deliveryId };
        await WithUnitOfWorkAsync(async () =>
            await deliveries.InsertAsync(new WebhookDeliveryLog(deliveryId, null, messageId, targetId, deliveryKey, now)));

        await ScheduleAsync(now);
        await job.ExecuteAsync(args);
        var pending = await WithUnitOfWorkAsync(async () => await deliveries.GetAsync(deliveryId));
        Assert.Equal(WebhookDeliveryStatus.Pending, pending.Status);
        Assert.Equal(503, pending.LastHttpStatus);

        await ScheduleAsync(pending.NextAttemptAt);
        await job.ExecuteAsync(args);
        await job.ExecuteAsync(args);
        var delivered = await WithUnitOfWorkAsync(async () => await deliveries.GetAsync(deliveryId));
        Assert.Equal(WebhookDeliveryStatus.Delivered, delivered.Status);
        Assert.Equal(2, delivered.AttemptCount);
        Assert.Equal(new[] { deliveryKey, deliveryKey }, http.Keys);

        Task ScheduleAsync(DateTime due) => WithUnitOfWorkAsync(async () =>
            Assert.True(await deliveries.TryScheduleAsync(deliveryId, due, due.AddMinutes(1), CancellationToken.None)));
    }

    private sealed class StubWebhookHandler : HttpMessageHandler
    {
        public List<string> Keys { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Keys.Add(request.Headers.GetValues("Idempotency-Key").Single());
            return Task.FromResult(new HttpResponseMessage(Keys.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK)
            {
                Content = new StringContent("success")
            });
        }
    }
}
