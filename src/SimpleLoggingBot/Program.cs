using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using SimpleLoggingBot;
using Telegram.Bot;

var builder = Host.CreateApplicationBuilder(args);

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

var host = builder.Build();
try
{
    await host.RunAsync();
    return 0;
}
catch
{
    // Already logged by the host ("Hosting failed to start" / "BackgroundService failed");
    // just exit non-zero instead of printing a second, unstructured copy of the exception.
    return 1;
}
