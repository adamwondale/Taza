using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

public sealed record LinkedOrderSummaryDto(
    Guid Id,
    string OrderNo,
    string Title,
    OrderCategory Category,
    OrderStatus Status);

public sealed record LinkOrderCommand(Guid OrderId, Guid LinkedOrderId);

public interface IOrderLinkRepository
{
    Task<bool> ExistsAsync(Guid orderId, Guid linkedOrderId, CancellationToken cancellationToken = default);

    Task AddAsync(OrderLink link, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LinkedOrderSummaryDto>> GetLinkedOrdersAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed class LinkOrderHandler(
    IOrderRepository orders,
    IOrderLinkRepository links,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<LinkedOrderSummaryDto>> HandleAsync(
        LinkOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.UserId is not { } userId)
        {
            return Result.Failure<LinkedOrderSummaryDto>(new DomainError(
                "AUTH_FORBIDDEN",
                "You do not have permission to link orders."));
        }

        var created = OrderLink.Create(command.OrderId, command.LinkedOrderId, userId, timeProvider.GetUtcNow());
        if (!created.IsSuccess)
        {
            return Result.Failure<LinkedOrderSummaryDto>(created.Error!);
        }

        var first = await orders.FindByIdAsync(command.OrderId, cancellationToken);
        var second = await orders.FindByIdAsync(command.LinkedOrderId, cancellationToken);
        if (first is null || second is null)
        {
            return Result.Failure<LinkedOrderSummaryDto>(new DomainError(
                "NOT_FOUND",
                "One or both orders were not found."));
        }

        if (await links.ExistsAsync(created.Value.OrderId, created.Value.LinkedOrderId, cancellationToken))
        {
            return Result.Failure<LinkedOrderSummaryDto>(new DomainError(
                "CONFLICT",
                "These orders are already linked."));
        }

        await links.AddAsync(created.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new LinkedOrderSummaryDto(
            second.Id,
            second.OrderNo,
            second.Title,
            second.Category,
            second.Status));
    }
}
