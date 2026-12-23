using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Taza.Application.Features.Notifications;
using Taza.Infrastructure.Notifications;

namespace Taza.Api.Endpoints;

public static class TelegramWebhookEndpoints
{
    public static IEndpointRouteBuilder MapTelegramWebhookEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/telegram/webhook", HandleAsync)
            .AllowAnonymous()
            .ExcludeFromDescription();

        return endpoints;
    }

    private static async Task<IResult> HandleAsync(
        HttpRequest request,
        TelegramUpdateRequest? update,
        [FromServices] IOptions<TelegramOptions> options,
        [FromServices] ConsumeTelegramLinkHandler handler,
        CancellationToken cancellationToken)
    {
        var secret = options.Value.WebhookSecret;
        if (!string.IsNullOrEmpty(secret))
        {
            var header = request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString();
            var expectedBytes = Encoding.UTF8.GetBytes(secret);
            var actualBytes = Encoding.UTF8.GetBytes(header);
            if (!CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
            {
                return Results.Unauthorized();
            }
        }

        var message = update?.Message;
        var text = message?.Text?.Trim();
        var chatId = message?.Chat?.Id;
        if (chatId is not { } validChatId || string.IsNullOrEmpty(text))
        {
            return Results.Ok(new { ok = true, linked = false });
        }

        if (!text.StartsWith("/start", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Ok(new { ok = true, linked = false });
        }

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Results.Ok(new { ok = true, linked = false });
        }

        var result = await handler.HandleAsync(parts[1], validChatId, cancellationToken);
        return Results.Ok(new { ok = true, linked = result.IsSuccess });
    }

    private sealed record TelegramUpdateRequest(
        [property: JsonPropertyName("message")] TelegramMessageRequest? Message = null);

    private sealed record TelegramMessageRequest(
        [property: JsonPropertyName("text")] string? Text = null,
        [property: JsonPropertyName("chat")] TelegramChatRequest? Chat = null);

    private sealed record TelegramChatRequest(
        [property: JsonPropertyName("id")] long Id = 0);
}
