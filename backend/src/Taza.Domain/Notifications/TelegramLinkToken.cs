using System.Security.Cryptography;
using System.Text;

namespace Taza.Domain.Notifications;

public sealed class TelegramLinkToken
{
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(15);

    private TelegramLinkToken()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static TelegramLinkToken Create(Guid userId, string tokenHash, DateTimeOffset createdAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = tokenHash.Trim().ToLowerInvariant(),
            ExpiresAt = createdAt.Add(DefaultTtl),
            ConsumedAt = null,
            CreatedAt = createdAt,
        };

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(bytes);
    }

    public bool CanConsume(DateTimeOffset now) =>
        ConsumedAt is null && now <= ExpiresAt;

    public bool TryConsume(DateTimeOffset now)
    {
        if (!CanConsume(now))
        {
            return false;
        }

        ConsumedAt = now;
        return true;
    }

    public void Revoke(DateTimeOffset now)
    {
        ConsumedAt ??= now;
    }
}
