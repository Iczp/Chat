using IczpNet.AbpCommons;
using IczpNet.Chat.Enums;
using IczpNet.Chat.SessionUnits;
using System;
using System.ComponentModel.DataAnnotations.Schema;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("IczpNet.Chat.Domain.Tests")]

namespace IczpNet.Chat.MessageSections.Messages;

public partial class Message
{
    public const int QuotePathMaxLength = 1000;
    public const int ForwardPathMaxLength = 1000;
    public const string Delimiter = "/";
    protected Message() : base() { }

    internal static Message RestoreHotMessage(HotStreamMessageEnvelope env)
    {
        if (env.Operation != "Insert" || env.SenderSessionUnitId == null || env.MessageId <= 0 ||
            env.SessionSeq <= 0 || env.IsPrivate && !env.ReceiverSessionUnitId.HasValue)
            throw new InvalidOperationException("Incomplete message envelope.");
        var msg = new Message(new SessionUnitCacheItem
        {
            Id = env.SenderSessionUnitId.Value, SessionId = env.SessionId,
            OwnerId = env.SenderId ?? throw new InvalidOperationException("Missing sender."),
            DestinationId = env.ReceiverId, OwnerObjectType = env.SenderType
        }, env.CreatorId)
        {
            ReceiverType = env.ReceiverType, CreationTime = env.CreationTime,
            ClientMessageId = env.ClientMessageId, QuoteMessageId = env.QuoteMessageId,
            QuotePath = env.QuotePath, QuoteDepth = env.QuotePath?.Split('/', StringSplitOptions.RemoveEmptyEntries).Length ?? 0
        };
        msg.SetId(env.MessageId);
        msg.SetSessionSeq(env.SessionSeq);
        msg.SetShortId(env.ShortId);
        msg.SetMessageType(env.MessageType);
        msg.SetContentJson(env.StoredContentJson ?? env.ContentJson ??
            throw new InvalidOperationException("Missing message body."));
        if (env.MessageType == IczpNet.Chat.Enums.MessageTypes.Call)
            msg.SetSize(System.Text.Encoding.UTF8.GetByteCount(msg.ContentJson));
        else
        {
            // Only deserialize the registered entity type, never a type name from a delivery.
            var type = IczpNet.Chat.Attributes.ContentTypeAttribute.GetPropertyInfo(env.MessageType)
                .PropertyType.GetGenericArguments()[0];
            var entity = System.Text.Json.JsonSerializer.Deserialize(env.ContentJson, type) as IContentEntity
                ?? throw new InvalidOperationException("Invalid message content.");
            if (entity.Id == Guid.Empty)
            {
                using var body = System.Text.Json.JsonDocument.Parse(env.ContentJson);
                entity.SetId(body.RootElement.GetProperty("Id").GetGuid());
            }
            entity.SetOwnerId(env.SenderId);
            msg.SetMessageContent(entity);
        }
        if (env.IsPrivate) msg.SetPrivateMessage(env.ReceiverSessionUnitId.Value);
        if (env.IsRemindAll) msg.SetRemindAll();
        if (env.ReminderIds.Count > 0) msg.SetReminder(env.ReminderIds, Enums.ReminderTypes.Normal);
        if (env.FollowerIds.Count > 0) msg.SetFollowerIds(env.FollowerIds);
        return msg;
    }

    internal Message(SessionUnitCacheItem sessionUnit, Guid? creatorId) : this(sessionUnit)
    {
        // Capture the authenticated actor before a different request saves the batch.
        CreatorId = creatorId;
    }

    public Message(SessionUnitCacheItem sessionUnit) : base()
    {
        //直接给导航属性赋值,可能导致意外更新实体: SenderSessionUnit
        //SenderSessionUnit = sessionUnit;
        SenderId = sessionUnit.OwnerId;
        SenderType = sessionUnit.OwnerObjectType;
        ReceiverId = sessionUnit.DestinationId;
        ReceiverType = sessionUnit.DestinationObjectType;
        //Session = sessionUnit.Session
        SenderSessionUnitId = sessionUnit.Id;
        SessionId = sessionUnit.SessionId;
        //Channel = sessionUnit.Session.Channel;
        //SessionKey = sessionUnit.Session.SessionKey;
    }

    /// <summary>
    /// 设置短Id
    /// </summary>
    /// <param name="shortId"></param>
    public virtual void SetShortId(string shortId)
    {
        ShortId = shortId;
    }

    /// <summary>
    /// 设置引用消息
    /// </summary>
    /// <param name="source"></param>
    public virtual void SetQuoteMessage(Message source)
    {
        //QuoteMessage = source;
        QuoteDepth = source.QuoteDepth + 1;
        QuotePath = source.QuotePath + Delimiter + source.Id;
        QuoteMessageId = source.Id;
        Assert.If(QuotePath.Length > QuotePathMaxLength, "Maximum length exceeded in [QuotePath].");
    }

    /// <summary>
    /// 设置转发消息
    /// </summary>
    /// <param name="source"></param>
    public virtual void SetForwardMessage(Message source)
    {
        //ForwardMessage = source;
        ForwardDepth = source.ForwardDepth + 1;
        ForwardPath = source.ForwardPath + Delimiter + source.Id;
        ForwardMessageId = source.Id;
        Assert.If(ForwardPath.Length > ForwardPathMaxLength, "Maximum length exceeded in [ForwardPath].");
    }

    /// <summary>
    /// 设置键值对
    /// </summary>
    /// <param name="keyName"></param>
    /// <param name="keyValue"></param>
    public virtual void SetKey(string keyName, string keyValue)
    {
        KeyName = keyName;
        KeyValue = keyValue;
    }

    /// <summary>
    /// 设置内容Json
    /// </summary>
    /// <param name="contentJson"></param>
    public virtual void SetContentJson(string contentJson)
    {
        ContentJson = contentJson;
    }

    /// <summary>
    /// 设置消息类型
    /// </summary>
    /// <param name="messageType"></param>
    public virtual void SetMessageType(MessageTypes messageType)
    {
        MessageType = messageType;
    }

    /// <summary>
    /// 设置大小
    /// </summary>
    /// <param name="size"></param>
    public virtual void SetSize(long size)
    {
        Size = size;
    }

    /// <summary>
    /// 撤回消息
    /// </summary>
    /// <param name="now"></param>
    internal void Rollback(DateTime now)
    {
        IsRollbacked = true;
        RollbackTime = now;
    }

    /// <summary>
    /// 设置私有消息
    /// </summary>
    /// <param name="receiverSessionUnitId"></param>
    internal void SetPrivateMessage(Guid receiverSessionUnitId)
    {
        //ReceiverSessionUnit = receiverSessionUnit;
        //ReceiverId = receiverSessionUnit.OwnerId;
        //ReceiverType = receiverSessionUnit.OwnerObjectType;
        ReceiverSessionUnitId = receiverSessionUnitId;
        IsPrivate = true;
    }

    [NotMapped]
    public virtual bool? IsOpened { get; set; }

    [NotMapped]
    public virtual bool? IsReaded { get; set; }

    [NotMapped]
    public virtual bool? IsFavorited { get; set; }

    /// <summary>
    /// 朋友关系Id
    /// </summary>
    [NotMapped]
    public virtual Guid? FriendshipSessionUnitId { get; set; }

    /// <summary>
    /// 发送人显示名称
    /// </summary>
    [NotMapped]
    public virtual string SenderDisplayName { get; set; }

    public override string ToString()
    {
        return $"Id={Id},MessageType={MessageType},SenderId={SenderId},ReceiverId={ReceiverId},SenderSessionUnitId={SenderSessionUnitId}";
    }
}
