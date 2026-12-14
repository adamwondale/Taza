namespace Taza.Application.Common.Auth;

public interface IUserAuthSnapshotStore
{
    Task<UserAuthSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task InvalidateAsync(Guid userId, CancellationToken cancellationToken = default);
}
