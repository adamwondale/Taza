using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Stock;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Materials;

internal static class MaterialErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to perform this material action.");

    public static DomainError OrderNotFound { get; } =
        new("NOT_FOUND", "Order was not found.");

    public static DomainError LineNotFound { get; } =
        new("NOT_FOUND", "Material requirement line was not found.");

    public static DomainError Locked { get; } =
        new("ORDER_LOCKED", "Material requirements cannot be edited after mass production is authorized.");
}

internal static class MaterialDtoMapper
{
    public static async Task<OrderMaterialsDto> BuildAsync(
        Order order,
        IReadOnlyList<MaterialRequirement> lines,
        IStockRepository stock,
        CancellationToken cancellationToken)
    {
        var itemIds = lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();
        var locationIds = lines.Where(l => l.LocationId is not null).Select(l => l.LocationId!.Value).Distinct().ToList();
        var userIds = lines.SelectMany(l => l.Receipts).Select(r => r.ReceivedBy).Distinct().ToList();

        var itemsById = itemIds.Count == 0
            ? new Dictionary<Guid, Item>()
            : await stock.GetItemsByIdsAsync(itemIds, cancellationToken);
        var locationsById = locationIds.Count == 0
            ? new Dictionary<Guid, Location>()
            : await stock.GetLocationsByIdsAsync(locationIds, cancellationToken);
        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await stock.GetUserNamesAsync(userIds, cancellationToken);

        var lineDtos = lines
            .Select(line =>
            {
                Item? item = null;
                if (line.ItemId is { } iid)
                {
                    itemsById.TryGetValue(iid, out item);
                }

                Location? loc = null;
                if (line.LocationId is { } lid)
                {
                    locationsById.TryGetValue(lid, out loc);
                }

                var receiptDtos = line.Receipts
                    .OrderByDescending(r => r.ReceivedAt)
                    .Select(r => new ClientMaterialReceiptDto(
                        r.Id,
                        r.MaterialRequirementId,
                        r.QtyReceived,
                        r.ReceivedBy,
                        userNames.GetValueOrDefault(r.ReceivedBy),
                        r.ReceivedAt,
                        r.ConditionNote))
                    .ToList();

                return new MaterialRequirementDto(
                    line.Id,
                    line.OrderId,
                    line.OrderLineId,
                    line.ItemId,
                    item?.Code,
                    item?.NameEn,
                    item?.NameAm,
                    line.LocationId,
                    loc?.Code,
                    line.Description,
                    line.Quantity,
                    line.Unit,
                    line.Source.ToString(),
                    line.Stage.ToString(),
                    line.ReservedQty,
                    line.IssuedQty,
                    line.ReturnedQty,
                    line.ReceivedQty,
                    line.IsFullyReceived,
                    receiptDtos);
            })
            .ToList();

        return new OrderMaterialsDto(
            order.Id,
            order.OrderNo,
            order.MaterialStatus.ToString(),
            !order.CanEditMaterials(),
            lineDtos);
    }
}

public sealed class GetOrderMaterialsHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IMaterialRepository materials,
    IStockRepository stock)
{
    public async Task<Result<OrderMaterialsDto>> HandleAsync(
        GetOrderMaterialsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<OrderMaterialsDto>(MaterialErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<OrderMaterialsDto>(MaterialErrors.OrderNotFound);
        }

        var lines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var dto = await MaterialDtoMapper.BuildAsync(order, lines, stock, cancellationToken);
        return Result.Success(dto);
    }
}

public sealed class ReplaceOrderMaterialsHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IStockRepository stock,
    MaterialAllocator allocator,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly ReplaceOrderMaterialsValidator Validator = new();

    public async Task<Result<OrderMaterialsDto>> HandleAsync(
        ReplaceOrderMaterialsCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersDefineMaterials) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderMaterialsDto>(MaterialErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderMaterialsDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderMaterialsDto>(MaterialErrors.OrderNotFound);
            }

            if (!order.CanEditMaterials())
            {
                return Result.Failure<OrderMaterialsDto>(MaterialErrors.Locked);
            }

            var reconciled = await allocator.ReconcileOrderAsync(order, command.Lines, actorId, now, ct);
            if (!reconciled.IsSuccess)
            {
                return Result.Failure<OrderMaterialsDto>(reconciled.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);

            var dto = await MaterialDtoMapper.BuildAsync(order, reconciled.Value, stock, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class RecordClientMaterialReceiptHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IMaterialRepository materials,
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly RecordClientReceiptValidator Validator = new();

    public async Task<Result<OrderMaterialsDto>> HandleAsync(
        RecordClientReceiptCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersReceiveClientMaterial) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<OrderMaterialsDto>(MaterialErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<OrderMaterialsDto>(ValidationErrors.From(validation));
        }

        var now = timeProvider.GetUtcNow();

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var order = await orders.FindByIdAsync(command.OrderId, ct);
            if (order is null)
            {
                return Result.Failure<OrderMaterialsDto>(MaterialErrors.OrderNotFound);
            }

            var lines = await materials.GetByOrderIdAsync(order.Id, ct);
            var line = lines.FirstOrDefault(l => l.Id == command.LineId);
            if (line is null)
            {
                return Result.Failure<OrderMaterialsDto>(MaterialErrors.LineNotFound);
            }

            var receipt = line.AddReceipt(command.QtyReceived, actorId, now, command.ConditionNote);
            if (!receipt.IsSuccess)
            {
                return Result.Failure<OrderMaterialsDto>(receipt.Error!);
            }

            await materials.AddReceiptAsync(receipt.Value, ct);
            order.SetMaterialStatus(MaterialStatusCalculator.Compute(lines));
            await unitOfWork.SaveChangesAsync(ct);

            var dto = await MaterialDtoMapper.BuildAsync(order, lines, stock, ct);
            return Result.Success(dto);
        }, cancellationToken);
    }
}

public sealed class GetOrderMaterialUsageHandler(
    ICurrentUser currentUser,
    IOrderRepository orders,
    IMaterialRepository materials,
    IStockRepository stock)
{
    public async Task<Result<OrderMaterialUsageDto>> HandleAsync(
        GetOrderMaterialUsageQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.OrdersView))
        {
            return Result.Failure<OrderMaterialUsageDto>(MaterialErrors.Forbidden);
        }

        var order = await orders.FindByIdAsync(query.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure<OrderMaterialUsageDto>(MaterialErrors.OrderNotFound);
        }

        var lines = await materials.GetByOrderIdAsync(order.Id, cancellationToken);
        var itemIds = lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Distinct().ToList();
        var locationIds = lines.Where(l => l.LocationId is not null).Select(l => l.LocationId!.Value).Distinct().ToList();

        var itemsById = itemIds.Count == 0
            ? new Dictionary<Guid, Item>()
            : await stock.GetItemsByIdsAsync(itemIds, cancellationToken);
        var locationsById = locationIds.Count == 0
            ? new Dictionary<Guid, Location>()
            : await stock.GetLocationsByIdsAsync(locationIds, cancellationToken);

        var usageLines = lines
            .Select(line =>
            {
                Item? item = null;
                if (line.ItemId is { } iid)
                {
                    itemsById.TryGetValue(iid, out item);
                }

                Location? loc = null;
                if (line.LocationId is { } lid)
                {
                    locationsById.TryGetValue(lid, out loc);
                }

                return new MaterialUsageLineDto(
                    line.Id,
                    line.OrderLineId,
                    line.ItemId,
                    item?.Code,
                    item?.NameEn,
                    item?.NameAm,
                    line.LocationId,
                    loc?.Code,
                    line.Description,
                    line.Unit,
                    line.Source.ToString(),
                    line.Stage.ToString(),
                    line.Quantity,
                    line.IssuedQty,
                    line.ReturnedQty,
                    line.IssuedQty - line.ReturnedQty);
            })
            .ToList();

        return Result.Success(new OrderMaterialUsageDto(order.Id, order.OrderNo, usageLines));
    }
}
