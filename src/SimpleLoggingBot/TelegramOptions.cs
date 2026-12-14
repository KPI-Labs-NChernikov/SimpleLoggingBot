namespace SimpleLoggingBot;

public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    /// <summary>Token from @BotFather. Config key <c>Telegram:BotToken</c>, env var <c>Telegram__BotToken</c>.</summary>
    public required string BotToken { get; init; }
}
