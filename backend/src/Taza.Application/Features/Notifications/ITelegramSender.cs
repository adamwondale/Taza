namespace Taza.Application.Features.Notifications;

public interface ITelegramSender
{
    Task SendAsync(long chatId, string text, CancellationToken cancellationToken = default);
}
