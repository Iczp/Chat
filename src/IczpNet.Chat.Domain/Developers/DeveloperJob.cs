using IczpNet.BizCrypts;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Follows;
using IczpNet.Chat.HttpRequests;
using IczpNet.Chat.MessageSections;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.MessageSections.Templates;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Json;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Developers;

public class DeveloperJob(
    IMessageSender messageSender,
    ISessionUnitManager sessionUnitManager,
    IFollowManager followManager,
    IMessageRepository messageRepository,
    IJsonSerializer jsonSerializer,
    IBackgroundJobManager backgroundJobManager,
    IChatObjectManager chatObjectManager,
    IDeveloperManager developerManager,
    IHttpRequestManager httpRequestManager) : DomainService, IAsyncBackgroundJob<DeveloperJobArg>, ITransientDependency
{
    public const string DurableHttpClientName = "Chat.DeveloperWebhook";

    protected IMessageSender MessageSender { get; } = messageSender;
    protected ISessionUnitManager SessionUnitManager { get; } = sessionUnitManager;
    protected IFollowManager FollowManager { get; } = followManager;
    protected IJsonSerializer JsonSerializer { get; } = jsonSerializer;
    protected IBackgroundJobManager BackgroundJobManager { get; } = backgroundJobManager;
    protected IDeveloperManager DeveloperManager { get; } = developerManager;
    protected IChatObjectManager ChatObjectManager { get; } = chatObjectManager;
    protected IMessageRepository MessageRepository { get; } = messageRepository;
    protected IHttpRequestManager HttpRequestManager { get; } = httpRequestManager;

    protected Type ObjectMapperContext { get; set; }
    protected IObjectMapper ObjectMapper => LazyServiceProvider.LazyGetService<IObjectMapper>(provider =>
        ObjectMapperContext == null
            ? provider.GetRequiredService<IObjectMapper>()
            : (IObjectMapper)provider.GetRequiredService(typeof(IObjectMapper<>).MakeGenericType(ObjectMapperContext)));

    [UnitOfWork]
    public async Task ExecuteAsync(DeveloperJobArg args)
    {
        if (args.DeliveryId is Guid deliveryId)
        {
            await ExecuteDeliveryAsync(deliveryId);
            return;
        }

        Logger.LogInformation($"{nameof(DeveloperJob)} is executed:{args}");
        await DeliverAsync(args.MessageId, null, CancellationToken.None);
    }

    private async Task ExecuteDeliveryAsync(Guid deliveryId)
    {
        var unitOfWorkManager = LazyServiceProvider.LazyGetRequiredService<IUnitOfWorkManager>();
        var deliveries = LazyServiceProvider.LazyGetRequiredService<IWebhookDeliveryLogRepository>();
        var token = LazyServiceProvider.LazyGetRequiredService<ICancellationTokenProvider>().Token;
        var leaseToken = GuidGenerator.Create();
        WebhookDeliveryLog delivery;
        using (var claim = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            delivery = await deliveries.TryClaimAsync(deliveryId, leaseToken, Clock.Now.AddMinutes(3), token);
            await claim.CompleteAsync(token);
        }
        if (delivery == null)
        {
            return;
        }

        (WebhookDeliveryStatus Status, int? HttpStatus, string ErrorCode) result;
        using var tenant = CurrentTenant.Change(delivery.TenantId);
        try
        {
            using var read = unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
            result = await DeliverAsync(delivery.MessageId, delivery, token);
            await read.CompleteAsync(token);
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            result = (WebhookDeliveryStatus.Pending, null, "delivery-error");
        }

        var now = Clock.Now;
        var status = result.Status == WebhookDeliveryStatus.Pending &&
            delivery.AttemptCount >= WebhookDeliveryLog.MaxAttempts
            ? WebhookDeliveryStatus.Failed : result.Status;
        var retryAt = status == WebhookDeliveryStatus.Pending
            ? now.AddSeconds(Math.Min(300, 5 * Math.Pow(2, delivery.AttemptCount - 1)))
            : now;
        using var finish = unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var finished = await deliveries.FinishAsync(deliveryId, leaseToken, status, now, retryAt, result.HttpStatus, result.ErrorCode);
        await finish.CompleteAsync(token);
        if (!finished || status == WebhookDeliveryStatus.Failed)
        {
            Logger.LogWarning("Webhook delivery {DeliveryId} ended with {Status}, attempt {Attempt}", deliveryId, status, delivery.AttemptCount);
        }
    }

    private async Task<(WebhookDeliveryStatus Status, int? HttpStatus, string ErrorCode)> DeliverAsync(
        long messageId, WebhookDeliveryLog delivery, CancellationToken cancellationToken)
    {
        var message = delivery == null
            ? await MessageRepository.GetAsync(messageId)
            : await MessageRepository.FindAsync(messageId, includeDetails: false, cancellationToken: cancellationToken);

        if (message == null || message.IsRollbackMessage())
        {
            return (WebhookDeliveryStatus.Suppressed, null, "message-unavailable");
        }

        if (!message.ReceiverId.HasValue || !message.SenderId.HasValue)
        {
            Logger.LogInformation($"Message ReceiverId or SenderId is null: {message.Id}");
            return (WebhookDeliveryStatus.Suppressed, null, "message-unavailable");
        }

        if (delivery != null && message.IsPrivate)
        {
            var sessionUnits = LazyServiceProvider.LazyGetRequiredService<ISessionUnitRepository>();
            if (message.ReceiverSessionUnitId is not Guid recipientUnitId ||
                !await sessionUnits.AnyAsync(unit => unit.Id == recipientUnitId && unit.OwnerId == delivery.TargetId,
                    cancellationToken: cancellationToken) ||
                !await MessageRepository.CanReadAsync(recipientUnitId, message.Id, cancellationToken: cancellationToken))
            {
                return (WebhookDeliveryStatus.Suppressed, null, "target-not-visible");
            }
        }

        var receiver = message.Receiver ?? await ChatObjectManager.GetAsync(message.ReceiverId.Value);
        var developer = receiver.Developer;

        if ((delivery != null && receiver.Id != delivery.TargetId) ||
            developer == null || !developer.IsEnabled || string.IsNullOrWhiteSpace(developer.PostUrl))
        {
            Logger.LogInformation($"Receiver Developer is null or not enabled: ReceiverId={message.ReceiverId}");
            return (WebhookDeliveryStatus.Suppressed, null, "target-unavailable");
        }

        var content = message.ContentJson;
        if (message.MessageType == MessageTypes.Text && !string.IsNullOrWhiteSpace(message.ContentJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(message.ContentJson);
                if (doc.RootElement.TryGetProperty("text", out var t) || doc.RootElement.TryGetProperty("Text", out t))
                {
                    content = t.GetString();
                }
            }
            catch { }
        }

        var payload = JsonSerializer.Serialize(new
        {
            ToUserName = receiver.Code ?? receiver.Id.ToString(),
            FromUserName = message.Sender?.Code ?? message.SenderId.ToString(),
            CreateTime = delivery == null ? DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                : new DateTimeOffset(message.CreationTime.ToUniversalTime()).ToUnixTimeSeconds(),
            MsgType = message.MessageType.ToString().ToLower(),
            Content = content,
            MsgId = message.Id.ToString(),
            SessionUnitId = message.SenderSessionUnitId?.ToString()
        });

        var bizCrypt = new BizCrypt(developer.Token, developer.EncodingAesKey, developer.OwnerId.ToString());
        var timeStamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var nonce = BizCrypt.CreateRandCode(10, "123456789");
        var echo = bizCrypt.Encrypt(payload);
        var signature = BizCrypt.GenerateSignature(developer.Token, timeStamp, nonce, echo);

        var remoteUrl = developer.PostUrl + (developer.PostUrl.Contains("?") ? "&" : "?") +
            $"signature={signature}&timestamp={timeStamp}&nonce={nonce}";

        var jsonBody = JsonSerializer.Serialize(new { encrypt = echo });
        using var httpContent = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        int statusCode;
        string responseBody;
        if (delivery == null)
        {
            var req = await HttpRequestManager.RequestAsync(HttpMethod.Post, remoteUrl, httpContent, name: nameof(DeveloperJob));
            if (!req.IsSuccess)
            {
                return (WebhookDeliveryStatus.Failed, (int?)req.StatusCode, "http-response");
            }
            statusCode = (int)req.StatusCode;
            responseBody = req.Response?.Content;
        }
        else
        {
            var remainingLease = delivery.LeaseUntil.GetValueOrDefault() - Clock.Now;
            if (remainingLease <= TimeSpan.Zero)
            {
                return (WebhookDeliveryStatus.Pending, null, "lease-expired");
            }
            using var request = new HttpRequestMessage(HttpMethod.Post, remoteUrl) { Content = httpContent };
            request.Headers.Add("Idempotency-Key", delivery.DeliveryKey);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(remainingLease < TimeSpan.FromSeconds(30) ? remainingLease : TimeSpan.FromSeconds(30));
            using var response = await LazyServiceProvider.LazyGetRequiredService<IHttpClientFactory>()
                .CreateClient(DurableHttpClientName).SendAsync(request, timeout.Token);
            statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                var status = statusCode is 408 or 429 || statusCode >= 500
                    ? WebhookDeliveryStatus.Pending : WebhookDeliveryStatus.Failed;
                return (status, statusCode, "http-response");
            }
            responseBody = await response.Content.ReadAsStringAsync(timeout.Token);
        }

        if (!string.IsNullOrWhiteSpace(responseBody))
        {
            var rawBody = responseBody.Trim();
            if (!string.Equals(rawBody, "success", StringComparison.OrdinalIgnoreCase))
            {
                var replyText = TryExtractReplyText(rawBody, bizCrypt);
                if (!string.IsNullOrWhiteSpace(replyText))
                {
                    var replySessionUnit = await SessionUnitManager.FindCacheAsync(message.ReceiverId.Value, message.SenderId.Value);
                    if (replySessionUnit != null)
                    {
                        await MessageSender.SendTextAsync(replySessionUnit, new MessageInput<TextContentInfo>
                        {
                            QuoteMessageId = message.Id,
                            ClientMessageId = delivery?.Id.ToString("N")[..26],
                            Content = new TextContentInfo
                            {
                                Text = replyText
                            }
                        });
                        Logger.LogInformation($"DeveloperJob passive reply sent for MessageId={message.Id}");
                    }
                }
            }
        }
        return (WebhookDeliveryStatus.Delivered, statusCode, null);
    }

    protected virtual string TryExtractReplyText(string rawBody, BizCrypt bizCrypt)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("encrypt", out var encryptProp))
            {
                var cipher = encryptProp.GetString();
                if (!string.IsNullOrWhiteSpace(cipher))
                {
                    var decrypted = bizCrypt.Decrypt(cipher);
                    return ExtractFromContentOrRaw(decrypted);
                }
            }
            else if (doc.RootElement.TryGetProperty("Content", out var contentProp) ||
                     doc.RootElement.TryGetProperty("content", out contentProp))
            {
                return contentProp.GetString();
            }
        }
        catch
        {
            try
            {
                var decrypted = bizCrypt.Decrypt(rawBody);
                return ExtractFromContentOrRaw(decrypted);
            }
            catch
            {
                return rawBody;
            }
        }
        return rawBody;
    }

    private static string ExtractFromContentOrRaw(string decrypted)
    {
        if (string.IsNullOrWhiteSpace(decrypted)) return null;
        try
        {
            using var doc = JsonDocument.Parse(decrypted);
            if (doc.RootElement.TryGetProperty("Content", out var contentProp) ||
                doc.RootElement.TryGetProperty("content", out contentProp))
            {
                return contentProp.GetString();
            }
        }
        catch { }
        return decrypted;
    }
}
