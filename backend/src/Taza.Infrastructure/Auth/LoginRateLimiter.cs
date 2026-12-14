using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using Taza.Application.Common.Auth;

namespace Taza.Infrastructure.Auth;

public sealed class LoginRateLimiter(IMemoryCache cache, TimeProvider clock) : ILoginRateLimiter, IDisposable
{
    private const int AllowedFailures = 5;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly object _gate = new();
    private CancellationTokenSource _generation = new();

    public bool IsLimited(string userName) => TryGetRetryAfterSeconds(userName).HasValue;

    public int? TryGetRetryAfterSeconds(string userName)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var failures = GetFailures(KeyFor(userName), now);
            return failures is { Count: >= AllowedFailures }
                ? (int)Math.Ceiling((failures.Peek() + Window - now).TotalSeconds)
                : null;
        }
    }

    public void RecordFailure(string userName)
    {
        lock (_gate)
        {
            var key = KeyFor(userName);
            var now = clock.GetUtcNow();
            var failures = GetFailures(key, now) ?? new Queue<DateTimeOffset>(AllowedFailures);
            if (failures.Count < AllowedFailures)
            {
                failures.Enqueue(now);
                cache.Set(key, failures, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = Window,
                    ExpirationTokens = { new CancellationChangeToken(_generation.Token) },
                });
            }
        }
    }

    public void Reset(string userName)
    {
        lock (_gate)
        {
            cache.Remove(KeyFor(userName));
        }
    }

    public void ClearAll()
    {
        lock (_gate)
        {
            _generation.Cancel();
            _generation.Dispose();
            _generation = new CancellationTokenSource();
        }
    }

    public void Dispose() => _generation.Dispose();

    private Queue<DateTimeOffset>? GetFailures(RateLimitKey key, DateTimeOffset now)
    {
        if (!cache.TryGetValue(key, out Queue<DateTimeOffset>? failures) || failures is null)
        {
            return null;
        }

        while (failures.TryPeek(out var time) && now - time >= Window)
        {
            failures.Dequeue();
        }

        return failures;
    }

    private static RateLimitKey KeyFor(string userName) => new(userName.Trim().ToUpperInvariant());

    private readonly record struct RateLimitKey(string Name);
}
