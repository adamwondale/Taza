using Taza.Domain.Inventory;

namespace Taza.Application.Features.Stock;

public interface IStockRepository
{
    Task<Item?> FindItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<Item?> FindItemByCodeAsync(string itemCode, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Item>> GetItemsByIdsAsync(
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken = default);

    Task<Location?> FindLocationByCodeAsync(string locationCode, CancellationToken cancellationToken = default);

    Task<Location?> FindLocationByIdAsync(Guid locationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Location>> GetLocationsByIdsAsync(
        IReadOnlyCollection<Guid> locationIds,
        CancellationToken cancellationToken = default);

    Task<ItemLocation> LockOrCreateItemLocationAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default);

    Task AddMovementAsync(StockMovement movement, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(
        string? locationCode,
        string? itemQuery,
        StockState? state,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(
        Guid? itemId,
        string? locationCode,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default);

    Task AddDamageRequestAsync(DamageRequest request, CancellationToken cancellationToken = default);

    Task<DamageRequest?> FindDamageRequestByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DamageRequestDto>> ListDamageRequestsAsync(
        DamageRequestStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default);

    Task AddTransferAsync(StockTransfer transfer, CancellationToken cancellationToken = default);

    Task<StockTransfer?> FindTransferByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(
        StockTransferStatus? status,
        string? locationCode,
        CancellationToken cancellationToken = default);

    Task AddCountAsync(StockCount count, CancellationToken cancellationToken = default);

    Task<StockCount?> FindCountByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
}
