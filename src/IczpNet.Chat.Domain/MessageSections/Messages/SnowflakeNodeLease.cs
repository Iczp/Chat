using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// Snowflake 节点原子租约表实体（对应 Chat_SnowflakeNodeLease）
/// </summary>
[Table("Chat_SnowflakeNodeLease")]
public class SnowflakeNodeLease
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int WorkerId { get; set; }

    [MaxLength(128)]
    public string OwnerInstance { get; set; }

    public long LeaseEpoch { get; set; }
    public long ReservedUntilUtcMs { get; set; }
    public long LastHeartbeatUtcMs { get; set; }
    public bool IsReleased { get; set; }
}
