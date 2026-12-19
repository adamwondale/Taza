using Taza.Domain.Files;

namespace Taza.Application.Files;

public interface IFileRepository
{
    Task AddAsync(StoredFile file, CancellationToken cancellationToken = default);

    Task<StoredFile?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredFile>> FindByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}
