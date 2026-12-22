using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

public interface IOrderRepository
{
    Task<Order?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Order?> LockByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Order> Items, int Total)> ListAsync(
        OrderStatus? status,
        OrderCategory? category,
        Guid? clientId,
        bool? overdue,
        string? query,
        DateOnly today,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(Order order, CancellationToken cancellationToken = default);

    Task<bool> ExistsClientAsync(Guid clientId, CancellationToken cancellationToken = default);

    Task<string?> GetClientNameAsync(Guid clientId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetClientNamesAsync(
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> FindDesignQueueAsync(
        string assigneeFilter,
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}
