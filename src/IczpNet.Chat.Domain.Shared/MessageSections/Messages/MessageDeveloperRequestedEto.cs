using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.MessageSections.Messages;

[EventName("chat.message.developer.v1")]
public sealed record MessageDeveloperRequestedEto(Guid? TenantId, long MessageId, Guid SessionId, long SessionSeq);
