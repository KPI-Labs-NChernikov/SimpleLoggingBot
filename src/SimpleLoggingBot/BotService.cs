using System.Diagnostics;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace SimpleLoggingBot;

/// <summary>Receives updates via long polling (getUpdates), logs every message and answers commands.</summary>
public sealed class BotService(ITelegramBotClient bot, IBotMetrics metrics, ILogger<BotService> logger)
    : BackgroundService, IUpdateHandler
{
    private const string HelpText =
        """
        I log every message you send me.

        /start - welcome message
        /help - this help

        Test logging at a given level (text is optional):
        /trace, /debug, /info, /warn, /error, /critical <text>
        """;

    private string _botUsername = "";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var me = await bot.GetMe(stoppingToken);
        _botUsername = me.Username ?? "";

        // Shown in the "/" menu of Telegram clients.
        await bot.SetMyCommands(
        [
            new BotCommand { Command = "start", Description = "Welcome message" },
            new BotCommand { Command = "help", Description = "What this bot does" },
            new BotCommand { Command = "trace", Description = "Log text at Trace level" },
            new BotCommand { Command = "debug", Description = "Log text at Debug level" },
            new BotCommand { Command = "info", Description = "Log text at Information level" },
            new BotCommand { Command = "warn", Description = "Log text at Warning level" },
            new BotCommand { Command = "error", Description = "Log text at Error level" },
            new BotCommand { Command = "critical", Description = "Log text at Critical level" },
        ], cancellationToken: stoppingToken);

        logger.LogInformation("Bot @{BotUsername} started (long polling)", me.Username);

        var receiverOptions = new ReceiverOptions { AllowedUpdates = [UpdateType.Message] };
        await bot.ReceiveAsync(this, receiverOptions, stoppingToken);
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { } msg)
            return;

        var startedAt = Stopwatch.GetTimestamp();

        // Every log line written while handling this update (including command handlers) gets these fields:
        // Scopes[].UpdateId / UserId / ChatId in JSON, "=> Update ..." in the simple console format.
        using var scope = logger.BeginScope("(UpdateId: {UpdateId}; UserId: {UserId}; ChatId: {ChatId}): ",
            update.Id, msg.From?.Id, msg.Chat.Id);

        // Commands for this bot are handled (and logged by their handlers if needed), not logged as messages.
        if (TryParseCommand(msg.Text, out var command, out var args))
        {
            var isKnown = await HandleCommandAsync(msg, command, args, cancellationToken);
            // Unknown commands are free-form user input, so they share one label value.
            metrics.CommandHandled(isKnown ? command : "unknown", Stopwatch.GetElapsedTime(startedAt));
            return;
        }

        await HandleMessageAsync(msg, cancellationToken);
        metrics.MessageHandled(Stopwatch.GetElapsedTime(startedAt));
    }

    public async Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Polling error ({Source})", source);
        metrics.ErrorOccurred(source);

        // Polling continues after this returns; don't hammer Telegram while e.g. the network is down.
        if (source is HandleErrorSource.PollingError)
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
    }

    private Task HandleMessageAsync(Message msg, CancellationToken ct)
    {
        logger.LogInformation(
            "Message {MessageId} from @{Username}: {Text}",
            msg.Id,  msg.From?.Username, msg.Text ?? msg.Caption);
        return TestDelay(100, () => ReplyAsync(msg, "Message received.", ct), ct);
    }

    /// <returns><c>false</c> if the command is not one this bot knows.</returns>
    private async Task<bool> HandleCommandAsync(Message msg, string command, string args, CancellationToken ct)
    {
        Task? handled = command switch
        {
            "/start" => OnStartAsync(msg, args, ct),
            "/help" => ReplyAsync(msg, HelpText, ct),
            "/trace" => ReplyToLogLevelAsync(msg, LogLevel.Trace, args, ct),
            "/debug" => ReplyToLogLevelAsync(msg, LogLevel.Debug, args, ct),
            "/info" => ReplyToLogLevelAsync(msg, LogLevel.Information, args, ct),
            "/warn" => TestDelay(Random.Shared.Next(100, 500),
                () => ReplyToLogLevelAsync(msg, LogLevel.Warning, args, ct), ct),
            "/error" => TestDelay(Random.Shared.Next(500, 1000),
                () => ReplyToLogLevelAsync(msg, LogLevel.Error, args, ct), ct),
            "/critical" => TestDelay(3000,
                () => ReplyToLogLevelAsync(msg, LogLevel.Error, args, ct), ct),
            _ => null,
        };

        await (handled ?? HandleUnknownCommandAsync(msg, command, ct));
        return handled is not null;
    }

    private Task HandleUnknownCommandAsync(Message msg, string command, CancellationToken ct)
    {
        logger.LogInformation("Unknown command {Command}", command);

        // In groups a bare /foo may be meant for another bot, so stay quiet there.
        return msg.Chat.Type == ChatType.Private
            ? ReplyAsync(msg, $"Unknown command {command}. See /help", ct)
            : Task.CompletedTask;
    }

    private Task OnStartAsync(Message msg, string payload, CancellationToken ct)
    {
        // Deep links (t.me/<bot>?start=<payload>) arrive as "/start <payload>".
        logger.LogInformation("User started the bot (payload: {StartPayload})", payload);

        var name = msg.From?.FirstName ?? "there";
        return ReplyAsync(msg, $"Hi, {name}!\n\n{HelpText}", ct);
    }

    private Task ReplyToLogLevelAsync(Message msg, LogLevel level, string text, CancellationToken ct)
    {
        // Trace/Debug are below the configured minimum level (Information) by default and are dropped,
        // so tell the user instead of claiming they were logged.
        if (!logger.IsEnabled(level))
            return ReplyAsync(msg, $"{level} is disabled by the logging configuration, nothing was logged", ct);

        logger.Log(level, "User log at {RequestedLevel}: {UserText}", level,
            string.IsNullOrEmpty(text) ? "(no text)" : text);
        return ReplyAsync(msg, $"Logged at {level}", ct);
    }

    /// <summary>
    /// Testing: waits <paramref name="delayMs"/> before running <paramref name="action"/>,
    /// to get a spread in bot_update_duration_seconds.
    /// </summary>
    private static async Task TestDelay(int delayMs, Func<Task> action, CancellationToken ct)
    {
        await Task.Delay(delayMs, ct);
        await action();
    }

    private Task ReplyAsync(Message msg, string text, CancellationToken ct) =>
        bot.SendMessage(msg.Chat.Id, text, cancellationToken: ct);
    /// <summary>
    /// Splits "/help@MyBot some args" into "/help" and "some args".
    /// Commands addressed to another bot in a group (/help@OtherBot) are not ours.
    /// </summary>
    private bool TryParseCommand(string? text, out string command, out string args)
    {
        command = args = "";
        if (text is null || !text.StartsWith('/'))
            return false;

        var parts = text.Split(' ', 2, StringSplitOptions.TrimEntries);
        var target = parts[0].Split('@', 2);
        if (target.Length == 2 && !target[1].Equals(_botUsername, StringComparison.OrdinalIgnoreCase))
            return false;

        command = target[0].ToLowerInvariant();
        args = parts.Length > 1 ? parts[1] : "";
        return true;
    }
}
