using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.MessageSections.Messages;

[EventName("chat.message.ai.v1")]
public sealed record MessageAiRequestedEto(Guid? TenantId, long MessageId, Guid SessionId, long SessionSeq);
