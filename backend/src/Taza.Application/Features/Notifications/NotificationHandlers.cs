using System.Security.Cryptography;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Profile;
using Taza.Application.Features.Stock;
using Taza.Domain.Common;
using Taza.Domain.Notifications;

namespace Taza.Application.Features.Notifications;

public interface ITelegramLinkTokenRepository
{
    Task AddAsync(TelegramLinkToken token, CancellationToken cancellationToken = default);

    Task<TelegramLinkToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task RevokeUnconsumedForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public interface ITelegramBotInfo
{
    string BotUsername { get; }
}

public sealed record TelegramLinkResponse(string DeepLink, DateTimeOffset ExpiresAt);

public sealed record UpdateNotificationSettingsRequest(string[]? MutedTypes = null);

public sealed class ListNotificationsHandler(
    ICurrentUser currentUser,
    INotificationRepository notifications)
{
    public async Task<Result<IReadOnlyList<NotificationDto>>> HandleAsync(
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<IReadOnlyList<NotificationDto>>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var items = await notifications.ListForUserAsync(userId, unreadOnly, cancellationToken);
        return Result.Success<IReadOnlyList<NotificationDto>>(
            items.Select(NotificationDto.From).ToList());
    }
}

public sealed class MarkNotificationReadHandler(
    ICurrentUser currentUser,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<NotificationDto>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var notification = await notifications.FindByIdAsync(id, cancellationToken);
        if (notification is null)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("NOT_FOUND", "Notification was not found."));
        }

        if (notification.UserId != userId)
        {
            return Result.Failure<NotificationDto>(
                new DomainError("AUTH_FORBIDDEN", "You cannot modify another user's notification."));
        }

        notification.MarkRead();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(NotificationDto.From(notification));
    }
}

public sealed class MarkAllNotificationsReadHandler(
    ICurrentUser currentUser,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<int>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var updated = await notifications.MarkAllReadForUserAsync(userId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(updated);
    }
}

public sealed class CreateTelegramLinkHandler(
    ICurrentUser currentUser,
    ITelegramLinkTokenRepository tokens,
    ITelegramBotInfo botInfo,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<TelegramLinkResponse>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<TelegramLinkResponse>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var tokenHash = TelegramLinkToken.HashToken(rawToken);
        var entity = TelegramLinkToken.Create(userId, tokenHash, now);

        await unitOfWork.WithTransactionAsync(async ct =>
        {
            await tokens.RevokeUnconsumedForUserAsync(userId, now, ct);
            await tokens.AddAsync(entity, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        var botUsername = string.IsNullOrWhiteSpace(botInfo.BotUsername) ? "TazaPrintBot" : botInfo.BotUsername.TrimStart('@');
        var deepLink = $"https://t.me/{botUsername}?start={rawToken}";
        return Result.Success(new TelegramLinkResponse(deepLink, entity.ExpiresAt));
    }
}

public sealed class UnlinkTelegramHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<MeDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<MeDto>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var user = await users.FindByIdForUpdateAsync(userId, ct);
            if (user is not { IsActive: true })
            {
                return Result.Failure<MeDto>(new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
            }

            user.TelegramChatId = null;
            var saved = await users.UpdateAsync(user, ct);
            if (!saved.IsSuccess)
            {
                return Result.Failure<MeDto>(saved.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(MeDto.From(user, timeProvider));
        }, cancellationToken);
    }
}

public sealed class ConsumeTelegramLinkHandler(
    ITelegramLinkTokenRepository tokens,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> HandleAsync(
        string rawToken,
        long chatId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Telegram link token is required."));
        }

        var now = timeProvider.GetUtcNow();
        var hash = TelegramLinkToken.HashToken(rawToken.Trim());

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var token = await tokens.FindByHashAsync(hash, ct);
            if (token is null || !token.TryConsume(now))
            {
                return Result.Failure(new DomainError("VALIDATION_FAILED", "Telegram link token is invalid or expired."));
            }

            var user = await users.FindByIdForUpdateAsync(token.UserId, ct);
            if (user is not { IsActive: true })
            {
                return Result.Failure(new DomainError("NOT_FOUND", "User not found."));
            }

            user.TelegramChatId = chatId;
            var saved = await users.UpdateAsync(user, ct);
            if (!saved.IsSuccess)
            {
                return Result.Failure(saved.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}

public sealed class UpdateNotificationSettingsHandler(
    ICurrentUser currentUser,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<MeDto>> HandleAsync(
        UpdateNotificationSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<MeDto>(
                new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
        }

        var validated = NotificationTypes.ValidateMutedTypes(request.MutedTypes);
        if (!validated.IsSuccess)
        {
            return Result.Failure<MeDto>(validated.Error!);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var user = await users.FindByIdForUpdateAsync(userId, ct);
            if (user is not { IsActive: true })
            {
                return Result.Failure<MeDto>(new DomainError("AUTH_FORBIDDEN", "Authentication is required."));
            }

            user.NotificationMutedTypes = [.. validated.Value!];
            var saved = await users.UpdateAsync(user, ct);
            if (!saved.IsSuccess)
            {
                return Result.Failure<MeDto>(saved.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(MeDto.From(user, timeProvider));
        }, cancellationToken);
    }
}
