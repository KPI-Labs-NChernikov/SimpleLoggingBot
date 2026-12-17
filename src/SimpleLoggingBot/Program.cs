using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using SimpleLoggingBot;
using Telegram.Bot;

var builder = WebApplication.CreateBuilder(args);

// Keep non-ASCII text (e.g. Cyrillic) readable in JSON instead of \uXXXX escapes.
builder.Services.Configure<JsonConsoleFormatterOptions>(o =>
    o.JsonWriterOptions = new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

builder.Services.AddOptions<TelegramOptions>()
    .Bind(builder.Configuration.GetSection(TelegramOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BotToken),
        $"{TelegramOptions.SectionName}:{nameof(TelegramOptions.BotToken)} is not set")
    .ValidateOnStart();

builder.Services.AddSingleton<ITelegramBotClient>(sp =>
    new TelegramBotClient(sp.GetRequiredService<IOptions<TelegramOptions>>().Value.BotToken));

builder.Services.AddHostedService<BotService>();

builder.Services.AddSingleton<IBotMetrics, BotMetrics>();
builder.Services.AddOpenTelemetry()
    // Shown as service_name on the target_info series. Falls back to the assembly name ("SimpleLoggingBot").
    .ConfigureResource(r => r.AddService(
        builder.Configuration["OpenTelemetry:ServiceName"] ?? builder.Environment.ApplicationName))
    .WithMetrics(metrics => metrics
        .AddMeter(BotMetrics.MeterName)
        // Built into .NET: GC, memory, threads, exceptions; outgoing HTTP calls (i.e. the Telegram Bot API).
        .AddMeter("System.Runtime", "System.Net.Http")
        .AddPrometheusExporter());

var app = builder.Build();

app.MapPrometheusScrapingEndpoint();
try
{
    await app.RunAsync();
    return 0;
}
catch
{
    // Already logged by the host ("Hosting failed to start" / "BackgroundService failed");
    // just exit non-zero instead of printing a second, unstructured copy of the exception.
    return 1;
}
