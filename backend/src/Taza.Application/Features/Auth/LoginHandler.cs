using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Auth;

public sealed class LoginHandler(
    IUserRepository users,
    IRefreshTokenRepository refreshTokens,
    ITokenService tokens,
    ILoginRateLimiter rateLimiter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly LoginValidator Validator = new();
    private static readonly DomainError InvalidCredentials =
        new("AUTH_INVALID_CREDENTIALS", "The username or password is incorrect.");
    private static readonly DomainError RateLimited =
        new("AUTH_RATE_LIMITED", "Too many failed login attempts.");

    public async Task<Result<LoginResult>> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<LoginResult>(ValidationErrors.From(validation));
        }

        var login = command.UserName.Trim();
        if (rateLimiter.IsLimited(login))
        {
            return Result.Failure<LoginResult>(RateLimited);
        }

        var candidate = await users.FindByLoginAsync(login, cancellationToken);
        if (candidate is null)
        {
            // Match the cost of a password check for a known account.
            await users.CheckPasswordAsync(null, command.Password, cancellationToken);
            rateLimiter.RecordFailure(login);
            return Result.Failure<LoginResult>(InvalidCredentials);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var user = await users.FindByIdForUpdateAsync(candidate.Id, ct);
            if (user is not null && !string.Equals(login, user.UserName, StringComparison.OrdinalIgnoreCase))
            {
                var currentMatch = await users.FindByLoginAsync(login, ct);
                if (currentMatch?.Id != user.Id)
                {
                    user = null;
                }
            }

            var key = user?.UserName ?? login;
            if (rateLimiter.IsLimited(key))
            {
                return Result.Failure<LoginResult>(RateLimited);
            }

            var passwordMatches = await users.CheckPasswordAsync(user, command.Password, ct);
            if (user is null || !passwordMatches || !user.IsActive || string.IsNullOrEmpty(user.SecurityStamp))
            {
                rateLimiter.RecordFailure(key);
                return Result.Failure<LoginResult>(InvalidCredentials);
            }

            var (session, credential) = AuthSession.Create(user, tokens, timeProvider.GetUtcNow(), command.RememberDevice);
            await refreshTokens.AddAsync(credential, ct);
            await unitOfWork.SaveChangesAsync(ct);
            rateLimiter.Reset(key);
            return Result.Success(session);
        }, cancellationToken);
    }

    public async Task<int?> TryGetRetryAfterSecondsAsync(string login, CancellationToken cancellationToken = default)
    {
        var input = login.Trim();
        var seconds = rateLimiter.TryGetRetryAfterSeconds(input);
        if (seconds is not null)
        {
            return seconds;
        }

        var user = await users.FindByLoginAsync(input, cancellationToken);
        return user is null ? null : rateLimiter.TryGetRetryAfterSeconds(user.UserName);
    }
}
