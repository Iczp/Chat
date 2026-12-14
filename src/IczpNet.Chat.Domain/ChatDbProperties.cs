namespace IczpNet.Chat;

public static class ChatDbProperties
{
    public static string DbTablePrefix { get; set; } = "Chat";

    public static string DbSchema { get; set; } = null;

    public const string ConnectionStringName = "Chat";

    /// <summary>
    /// Enable only after Chat_Message.Id IDENTITY is removed in the database.
    /// </summary>
    public static bool UseSnowflakeMessageId { get; set; }
}
