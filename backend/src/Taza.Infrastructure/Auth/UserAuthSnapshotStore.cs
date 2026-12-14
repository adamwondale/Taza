using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using Taza.Application.Common.Auth;

namespace Taza.Infrastructure.Auth;

internal sealed class UserAuthSnapshotStore(IUserRepository users, AuthSnapshotCache cache) : IUserAuthSnapshotStore
{
    public Task<UserAuthSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        cache.GetAsync(userId, async ct => (await users.FindByIdAsync(userId, ct))?.ToSnapshot(), cancellationToken);

    public Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default) =>
        cache.InvalidateAsync(userId, cancellationToken);
}

public sealed class AuthSnapshotCache(IMemoryCache cache) : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource _generation = new();

    internal async Task<UserAuthSnapshot?> GetAsync(
        Guid userId,
        Func<CancellationToken, Task<UserAuthSnapshot?>> load,
        CancellationToken cancellationToken)
    {
        var key = new SnapshotKey(userId);
        if (cache.TryGetValue(key, out UserAuthSnapshot? cached))
        {
            return cached;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(key, out cached))
            {
                return cached;
            }

            var snapshot = await load(cancellationToken);
            if (snapshot is not null)
            {
                cache.Set(key, snapshot, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = Lifetime,
                    ExpirationTokens = { new CancellationChangeToken(_generation.Token) },
                });
            }

            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    internal async Task InvalidateAsync(Guid userId, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            cache.Remove(new SnapshotKey(userId));
        }
        finally
        {
            _gate.Release();
        }
    }

    internal async Task ClearAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _generation.Cancel();
            _generation.Dispose();
            _generation = new CancellationTokenSource();
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _generation.Dispose();
        _gate.Dispose();
    }

    private readonly record struct SnapshotKey(Guid UserId);
}
