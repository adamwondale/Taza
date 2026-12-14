namespace Taza.Infrastructure.Auth;

public sealed class RefreshToken
{
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    public required string TokenHash { get; init; }

    public required string SecurityStamp { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public bool RememberDevice { get; init; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedAt { get; init; }
}
