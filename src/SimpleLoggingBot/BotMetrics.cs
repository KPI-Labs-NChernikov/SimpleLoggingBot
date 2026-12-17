using System.Diagnostics.Metrics;
using Telegram.Bot.Polling;

namespace SimpleLoggingBot;

/// <summary>Bot-specific instruments, exported at /metrics next to the built-in .NET ones.</summary>
public sealed class BotMetrics : IBotMetrics
{
    public const string MeterName = "SimpleLoggingBot";

    // Exported to Prometheus as bot_update_duration_seconds{type, command} and bot_errors_total{source}.
    // Count handled updates with the histogram's bot_update_duration_seconds_count series.
    private readonly Histogram<double> _updateDuration;
    private readonly Counter<long> _errors;

    public BotMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _updateDuration = meter.CreateHistogram<double>("bot.update.duration", "s",
            "Time to handle an update, including the reply to Telegram", tags: null,
            // The SDK's default buckets (0-10000) suit milliseconds; these are the ones .NET uses for HTTP in seconds.
            advice: new InstrumentAdvice<double>
            {
                HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10],
            });
        _errors = meter.CreateCounter<long>("bot.errors", "{error}", "Errors reported by the update receiver");
    }

    public void MessageHandled(TimeSpan duration) =>
        _updateDuration.Record(duration.TotalSeconds, new KeyValuePair<string, object?>("type", "message"));

    public void CommandHandled(string command, TimeSpan duration) =>
        _updateDuration.Record(duration.TotalSeconds,
            new KeyValuePair<string, object?>("type", "command"), new KeyValuePair<string, object?>("command", command));

    public void ErrorOccurred(HandleErrorSource source) =>
        _errors.Add(1, new KeyValuePair<string, object?>("source", source.ToString()));
}
