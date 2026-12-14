namespace IczpNet.Chat.MessageSections.Messages;

/// <summary>
/// 统一消息 ID 生成器
/// </summary>
public interface IMessageIdGenerator
{
    /// <summary>
    /// 生成下一个全局唯一、趋势递增的正数消息 ID
    /// </summary>
    long NextId();
}
