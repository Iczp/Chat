using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.MessageSections.Messages;

[EventName("chat.message.call-center.v1")]
public sealed record MessageCallCenterRequestedEto(Guid? TenantId, long MessageId, Guid SessionId, long SessionSeq);
