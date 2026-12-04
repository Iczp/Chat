using System;
using Volo.Abp.Domain.Entities;

namespace IczpNet.Chat.Developers;

public enum WebhookDeliveryStatus
{
    Pending,
    Scheduled,
    Running,
    Delivered,
    Suppressed,
    Failed
}

public class WebhookDeliveryLog : Entity<Guid>
{
    public const int MaxAttempts = 8;

    protected WebhookDeliveryLog() { }

    public WebhookDeliveryLog(Guid id, Guid? tenantId, long messageId, long targetId, string deliveryKey, DateTime now)
        : base(id)
    {
        TenantId = tenantId;
        MessageId = messageId;
        TargetId = targetId;
        DeliveryKey = deliveryKey;
        CreationTime = now;
        NextAttemptAt = now;
    }

    public virtual Guid? TenantId { get; protected set; }
    public virtual long MessageId { get; protected set; }
    public virtual long TargetId { get; protected set; }
    public virtual string DeliveryKey { get; protected set; }
    public virtual WebhookDeliveryStatus Status { get; protected set; }
    public virtual int AttemptCount { get; protected set; }
    public virtual DateTime CreationTime { get; protected set; }
    public virtual DateTime NextAttemptAt { get; protected set; }
    public virtual Guid? LeaseToken { get; protected set; }
    public virtual DateTime? LeaseUntil { get; protected set; }
    public virtual int? LastHttpStatus { get; protected set; }
    public virtual string LastErrorCode { get; protected set; }
    public virtual DateTime? CompletedAt { get; protected set; }
}
