using System;
using System.ComponentModel.DataAnnotations;

namespace IczpNet.Chat.MessageSections.Messages.Dtos;

public class MessageGetLatestInput 
{
    /// <summary>
    /// 会话单元Id
    /// </summary>
    [Required]
    public virtual Guid SessionUnitId { get; set; }

    /// <summary>
    /// 
    /// </summary>
    public virtual int MaxResultCount { get; set; } = 20;

    /// <summary>
    /// 最小消息Id
    /// </summary>
    public virtual long MinMessageId { get; set; }

    /// <summary>
    /// 会话内正向同步游标（返回 SessionSeq &gt; AfterSeq 的消息）
    /// </summary>
    public virtual long? AfterSeq { get; set; }

    /// <summary>
    /// 本次同步冻结的会话序号上界（可选，未传则冻结为当前已提交 LastMessageSeq）
    /// </summary>
    public virtual long? ThroughSeq { get; set; }

    /// <summary>Read committed SQL visibility and state for a V2 page.</summary>
    public bool Authoritative { get; set; }

    /// <summary>是否在 extra.senders 中以去重字典返回发送人详情，并置空每条消息内的重复 SenderSessionUnit。</summary>
    public bool CompactSenders { get; set; }
}
