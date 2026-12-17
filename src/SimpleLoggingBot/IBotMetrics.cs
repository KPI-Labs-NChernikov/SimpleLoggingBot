using Telegram.Bot.Polling;

namespace SimpleLoggingBot;

/// <summary>Records bot-specific metrics.</summary>
public interface IBotMetrics
{
    /// <param name="duration">Time from receiving the update until handling finished.</param>
    void MessageHandled(TimeSpan duration);

    /// <param name="command">A known command, or "unknown": user input must not become a label value.</param>
    /// <param name="duration">Time from receiving the update until handling (including the reply) finished.</param>
    void CommandHandled(string command, TimeSpan duration);

    void ErrorOccurred(HandleErrorSource source);
}
