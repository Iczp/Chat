using IczpNet.Chat.Enums;
using System;
using Volo.Abp.Domain.Entities;

namespace IczpNet.Chat.MessageReports;

public class MessageReportFact : Entity<long>
{
    protected MessageReportFact() { }

    public MessageReportFact(
        long messageId,
        MessageReportTypes reportType,
        Guid sessionId,
        MessageTypes messageType,
        long dateBucket,
        DateTime creationTime)
    {
        MessageId = messageId;
        ReportType = reportType;
        SessionId = sessionId;
        MessageType = messageType;
        DateBucket = dateBucket;
        CreationTime = creationTime;
        Delta = 1;
    }

    public virtual long MessageId { get; protected set; }
    public virtual MessageReportTypes ReportType { get; protected set; }
    public virtual Guid SessionId { get; protected set; }
    public virtual MessageTypes MessageType { get; protected set; }
    public virtual long DateBucket { get; protected set; }
    public virtual long Delta { get; protected set; }
    public virtual DateTime CreationTime { get; protected set; }
    public virtual long? AppliedBatchId { get; protected set; }

    public void MarkApplied(long batchId)
    {
        if (AppliedBatchId.HasValue || batchId <= 0)
        {
            throw new InvalidOperationException("A report fact can only be applied once.");
        }

        AppliedBatchId = batchId;
    }
}
