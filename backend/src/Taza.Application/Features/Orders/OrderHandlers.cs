using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Domain.Common;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

internal static class OrderErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to perform this order action.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Order was not found.");

    public static DomainError ClientNotFound { get; } =
        new(
            "NOT_FOUND",
            "Client was not found.",
            new Dictionary<string, string[]> { ["clientId"] = ["Client was not found."] });

    public static DomainError ConcurrencyConflict { get; } =
        new("CONCURRENCY_CONFLICT", "The order was modified by another user. Reload and try again.");
}

internal static class OrderHandlerSupport
{
    public static IReadOnlyList<OrderLineInput> ToDomainLines(IReadOnlyList<OrderLineInputDto> lines) =>
        lines
            .Select(l => new OrderLineInput(
                l.Kind,
                l.Description,
                l.Quantity,
                l.Unit,
                l.UnitPrice,
                l.SizeBreakdown))
            .ToList();

    public static async Task<OrderDetailDto> BuildDetailDtoAsync(
        Order order,
        IOrderRepository orders,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var clientName = await orders.GetClientNameAsync(order.ClientId, cancellationToken) ?? string.Empty;
        var userIds = order.History.Select(h => h.UserId).Distinct().ToArray();
        var actorNames = await orders.GetUserNamesAsync(userIds, cancellationToken);
        return OrderDtoMapper.ToDetailDto(
            order,
            clientName,
            actorNames,
            currentUser.Role,
            timeProvider.GetAddisAbabaToday());
    }

    public static async Task<Result<OrderDetailDto>> ExecuteActionAsync(
        Guid orderId,
        string action,
        string permission,
        string? reason,
        int? rowVersion,
        ICurrentUser currentUser,
        IOrderRepository orders,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (!currentUser.HasPermission(permission)
            || currentUser.UserId is not { } actorId
            || currentUser.Role is not { } role)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(orderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (rowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var applied = order.Apply(
                action,
                new OrderActionContext(role, actorId, timeProvider.GetUtcNow(), reason));

            if (!applied.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(applied.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await BuildDetailDtoAsync(order, orders, currentUser, timeProvider, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class CreateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IOrderNumberGenerator orderNumbers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        CreateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new CreateOrderValidator(timeProvider).Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        if (!await orders.ExistsClientAsync(command.ClientId, cancellationToken))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.ClientNotFound);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var orderNo = await orderNumbers.NextAsync(ct);
            var created = Order.Create(
                orderNo,
                command.ClientId,
                command.Title,
                command.Specifications?.ToDomain(),
                command.Deadline,
                command.PaymentTerms,
                OrderHandlerSupport.ToDomainLines(command.Lines!),
                actorId,
                timeProvider.GetUtcNow(),
                command.Priority,
                command.SampleRequired,
                command.DepositPercent,
                command.DepositGate,
                command.Discount);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(created.Error!);
            }

            await orders.AddAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                created.Value,
                orders,
                currentUser,
                timeProvider,
                ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class UpdateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        UpdateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var validation = new UpdateOrderValidator(timeProvider).Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderDetailDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.Id, ct);
            if (order is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            if (command.RowVersion is { } expectedVersion && order.RowVersion != expectedVersion)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            if (order.ClientId != command.ClientId && !await orders.ExistsClientAsync(command.ClientId, ct))
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ClientNotFound);
            }

            var updated = order.Update(
                command.ClientId,
                command.Title,
                command.Specifications?.ToDomain(),
                command.Deadline,
                command.Priority,
                command.PaymentTerms,
                command.DepositPercent,
                command.DepositGate,
                command.SampleRequired,
                OrderHandlerSupport.ToDomainLines(command.Lines!),
                command.Discount);

            if (!updated.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(updated.Error!);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.ConcurrencyConflict);
            }

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                order,
                orders,
                currentUser,
                timeProvider,
                ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class ListOrdersHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    TimeProvider timeProvider)
{
    public async Task<Result<PagedResult<OrderDto>>> HandleAsync(
        ListOrdersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<PagedResult<OrderDto>>(OrderErrors.Forbidden);
        }

        var today = timeProvider.GetAddisAbabaToday();
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var (items, total) = await orders.ListAsync(
            query.Status,
            query.Category,
            query.ClientId,
            query.Overdue,
            query.Query,
            today,
            page,
            pageSize,
            cancellationToken);

        var clientNames = await orders.GetClientNamesAsync(
            items.Select(o => o.ClientId).ToArray(),
            cancellationToken);

        var dtos = items
            .Select(o => OrderDtoMapper.ToDto(
                o,
                clientNames.TryGetValue(o.ClientId, out var clientName) ? clientName : string.Empty,
                today))
            .ToList();

        return Result.Success(new PagedResult<OrderDto>(dtos, total));
    }
}

public sealed class GetOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        GetOrderQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.Id, cancellationToken);
        if (order is null)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
        }

        var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
            order,
            orders,
            currentUser,
            timeProvider,
            cancellationToken);
        return Result.Success(dto);
    }
}

public sealed class HoldOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public Task<Result<OrderDetailDto>> HandleAsync(
        HoldOrderCommand command,
        CancellationToken cancellationToken = default) =>
        OrderHandlerSupport.ExecuteActionAsync(
            command.Id,
            "hold",
            Permissions.OrdersHold,
            command.Reason,
            command.RowVersion,
            currentUser,
            orders,
            unitOfWork,
            timeProvider,
            cancellationToken);
}

public sealed class ResumeOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public Task<Result<OrderDetailDto>> HandleAsync(
        ResumeOrderCommand command,
        CancellationToken cancellationToken = default) =>
        OrderHandlerSupport.ExecuteActionAsync(
            command.Id,
            "resume",
            Permissions.OrdersHold,
            command.Reason,
            command.RowVersion,
            currentUser,
            orders,
            unitOfWork,
            timeProvider,
            cancellationToken);
}

public sealed class CancelOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public Task<Result<OrderDetailDto>> HandleAsync(
        CancelOrderCommand command,
        CancellationToken cancellationToken = default) =>
        OrderHandlerSupport.ExecuteActionAsync(
            command.Id,
            "cancel",
            Permissions.OrdersCancel,
            command.Reason,
            command.RowVersion,
            currentUser,
            orders,
            unitOfWork,
            timeProvider,
            cancellationToken);
}

public sealed class DuplicateOrderHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IOrderNumberGenerator orderNumbers,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDetailDto>> HandleAsync(
        DuplicateOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersCreate) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderDetailDto>(OrderErrors.Forbidden);
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var source = await orders.FindByIdAsync(command.Id, ct);
            if (source is null)
            {
                return Result.Failure<OrderDetailDto>(OrderErrors.NotFound);
            }

            var today = timeProvider.GetAddisAbabaToday();
            var deadline = source.Deadline < today ? today : source.Deadline;
            var lines = source.Lines
                .OrderBy(l => l.LineNo)
                .Select(l => new OrderLineInput(
                    l.Kind,
                    l.Description,
                    l.Quantity,
                    l.Unit,
                    l.UnitPrice,
                    l.SizeBreakdown))
                .ToList();

            var orderNo = await orderNumbers.NextAsync(ct);
            var created = Order.Create(
                orderNo,
                source.ClientId,
                source.Title,
                source.Specifications,
                deadline,
                source.PaymentTerms,
                lines,
                actorId,
                timeProvider.GetUtcNow(),
                source.Priority,
                source.SampleRequired,
                source.DepositPercent,
                source.DepositGate,
                source.Discount);

            if (!created.IsSuccess)
            {
                return Result.Failure<OrderDetailDto>(created.Error!);
            }

            await orders.AddAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await OrderHandlerSupport.BuildDetailDtoAsync(
                created.Value,
                orders,
                currentUser,
                timeProvider,
                ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}
