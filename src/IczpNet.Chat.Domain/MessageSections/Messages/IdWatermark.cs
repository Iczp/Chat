using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// 全局 ID 安全水位表实体（对应 Chat_IdWatermark），用于 Redis 发号预留号段与重启无损恢复
/// </summary>
[Table("Chat_IdWatermark")]
public class IdWatermark
{
    public const string MessageIdKey = "Chat.Message.Id";
    public const int DefaultStepSize = 50_000;

    [Key]
    [MaxLength(64)]
    public string Key { get; set; } = MessageIdKey;

    /// <summary>
    /// 下一个尚未预留的安全 ID 起点（单调递增）
    /// </summary>
    public long NextAvailableId { get; set; }

    /// <summary>
    /// 每次向 Redis 预留的步长
    /// </summary>
    public int StepSize { get; set; } = DefaultStepSize;

    public DateTime LastModificationTime { get; set; }
}
