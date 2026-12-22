using Taza.Domain.Orders;

namespace Taza.Application.Features.Tickets;

public interface ITicketRepository
{
    Task<ProductionTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionTicket>> GetByOrderIdAsync(
        Guid orderId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionTicket>> ListAsync(
        int? floor,
        ProductionTicketStatus? status,
        CancellationToken cancellationToken = default);

    Task AddAsync(ProductionTicket ticket, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IEnumerable<ProductionTicket> tickets, CancellationToken cancellationToken = default);

    Task AddOutputAsync(ProductionOutput output, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionOutput>> GetOutputsByTicketIdsAsync(
        IReadOnlyCollection<Guid> ticketIds,
        CancellationToken cancellationToken = default);
}
