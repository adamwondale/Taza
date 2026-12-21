using Taza.Domain.Orders;

namespace Taza.Application.Features.Materials;

public sealed record ShortageOrderEntry(
    Order Order,
    IReadOnlyList<MaterialRequirement> AllOrderLines);

public interface IMaterialRepository
{
    Task<IReadOnlyList<MaterialRequirement>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task AddRangeAsync(
        IEnumerable<MaterialRequirement> requirements,
        CancellationToken cancellationToken = default);

    void RemoveRange(IEnumerable<MaterialRequirement> requirements);

    Task AddReceiptAsync(
        ClientMaterialReceipt receipt,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShortageOrderEntry>> GetShortageOrdersNeedingItemAsync(
        Guid itemId,
        Guid locationId,
        CancellationToken cancellationToken = default);
}
