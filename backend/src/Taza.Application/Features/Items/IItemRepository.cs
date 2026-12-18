using Taza.Domain.Inventory;

namespace Taza.Application.Features.Items;

public interface IItemRepository
{
    Task<Item?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsByCodeAsync(
        string normalizedCode,
        Guid? excludeItemId = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Item> Items, int Total)> ListAsync(
        string? query,
        string? category,
        bool? active,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(Item item, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Location>> GetLocationsByCodeAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Location>> ListLocationsAsync(CancellationToken cancellationToken = default);
}
