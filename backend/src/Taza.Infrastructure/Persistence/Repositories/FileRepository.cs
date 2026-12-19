using Microsoft.EntityFrameworkCore;
using Taza.Application.Files;
using Taza.Domain.Files;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class FileRepository(TazaDbContext db) : IFileRepository
{
    public async Task AddAsync(StoredFile file, CancellationToken cancellationToken = default) =>
        await db.StoredFiles.AddAsync(file, cancellationToken);

    public async Task<StoredFile?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.StoredFiles.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StoredFile>> FindByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var distinctIds = ids.Distinct().ToArray();
        return await db.StoredFiles
            .Where(x => distinctIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }
}
