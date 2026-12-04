using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.MessageReports;

[EventName("chat.message.report.v1")]
public sealed record MessageReportRequestedEto(Guid? TenantId, long MessageId, Guid SessionId, long SessionSeq);
