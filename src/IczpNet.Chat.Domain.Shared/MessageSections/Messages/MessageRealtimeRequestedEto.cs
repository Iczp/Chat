using System;
using Volo.Abp.EventBus;

namespace IczpNet.Chat.MessageSections.Messages;

[EventName("chat.message.realtime.v1")]
public sealed record MessageRealtimeRequestedEto(Guid? TenantId, long MessageId, Guid SessionId, long SessionSeq);
