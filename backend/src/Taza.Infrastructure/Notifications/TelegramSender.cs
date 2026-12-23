using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Taza.Application.Features.Notifications;
using Telegram.Bot;

namespace Taza.Infrastructure.Notifications;

public sealed class TelegramOptions : ITelegramBotInfo
{
    public const string SectionName = "Telegram";

    public string BotToken { get; set; } = string.Empty;

    public string BotUsername { get; set; } = "TazaPrintBot";

    public string WebhookSecret { get; set; } = string.Empty;
}

internal sealed class TelegramBotSender(
    IOptions<TelegramOptions> options,
    ILogger<TelegramBotSender> logger) : ITelegramSender
{
    public async Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default)
    {
        var token = options.Value.BotToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            logger.LogDebug("Telegram bot token not configured; skipping outbound message to chat {ChatId}.", chatId);
            return;
        }

        var client = new TelegramBotClient(token);
        await client.SendMessage(chatId, text, cancellationToken: cancellationToken);
    }
}
