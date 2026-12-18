using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Domain.Common;
using Taza.Domain.Inventory;

namespace Taza.Application.Features.Items;

internal static class ItemErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to access items.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Item was not found.");

    public static DomainError DuplicateCode() =>
        ValidationErrors.For("code", "An item with this code already exists.");
}

public sealed class CreateItemHandler(
    ICurrentUser currentUser,
    IItemRepository items,
    IUnitOfWork unitOfWork)
{
    private static readonly CreateItemValidator Validator = new();

    public async Task<Result<ItemDto>> HandleAsync(
        CreateItemCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsManage))
        {
            return Result.Failure<ItemDto>(ItemErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ItemDto>(ValidationErrors.From(validation));
        }

        var normalizedCode = command.Code.Trim().ToUpperInvariant();
        if (await items.ExistsByCodeAsync(normalizedCode, cancellationToken: cancellationToken))
        {
            return Result.Failure<ItemDto>(ItemErrors.DuplicateCode());
        }

        var created = Item.Create(
            command.Code,
            command.NameEn,
            command.NameAm,
            command.Category,
            command.Unit,
            command.StandardCost,
            command.Active);

        if (!created.IsSuccess)
        {
            return Result.Failure<ItemDto>(created.Error!);
        }

        if (command.Locations is { Count: > 0 })
        {
            var locationMap = await items.GetLocationsByCodeAsync(cancellationToken);
            foreach (var input in command.Locations)
            {
                var code = input.LocationCode.Trim().ToUpperInvariant();
                if (!locationMap.TryGetValue(code, out var location))
                {
                    return Result.Failure<ItemDto>(
                        ValidationErrors.For("locations", $"Unknown location '{input.LocationCode}'."));
                }

                var setResult = created.Value.SetReorderLevel(location.Id, input.ReorderLevel);
                if (!setResult.IsSuccess)
                {
                    return Result.Failure<ItemDto>(setResult.Error!);
                }
            }
        }

        await unitOfWork.WithTransactionAsync(async ct =>
        {
            await items.AddAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        var reloaded = await items.FindByIdAsync(created.Value.Id, cancellationToken) ?? created.Value;
        return Result.Success(ItemDto.From(reloaded));
    }
}

public sealed class UpdateItemHandler(
    ICurrentUser currentUser,
    IItemRepository items,
    IUnitOfWork unitOfWork)
{
    private static readonly UpdateItemValidator Validator = new();

    public async Task<Result<ItemDto>> HandleAsync(
        UpdateItemCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsManage))
        {
            return Result.Failure<ItemDto>(ItemErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ItemDto>(ValidationErrors.From(validation));
        }

        var normalizedCode = command.Code.Trim().ToUpperInvariant();
        if (await items.ExistsByCodeAsync(normalizedCode, excludeItemId: command.Id, cancellationToken))
        {
            return Result.Failure<ItemDto>(ItemErrors.DuplicateCode());
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var item = await items.FindByIdAsync(command.Id, ct);
            if (item is null)
            {
                return Result.Failure<ItemDto>(ItemErrors.NotFound);
            }

            var updated = item.Update(
                command.Code,
                command.NameEn,
                command.NameAm,
                command.Category,
                command.Unit,
                command.StandardCost,
                command.Active);

            if (!updated.IsSuccess)
            {
                return Result.Failure<ItemDto>(updated.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(ItemDto.From(item));
        }, cancellationToken);
    }
}

public sealed class SetItemLocationsHandler(
    ICurrentUser currentUser,
    IItemRepository items,
    IUnitOfWork unitOfWork)
{
    private static readonly SetItemLocationsValidator Validator = new();

    public async Task<Result<ItemDto>> HandleAsync(
        SetItemLocationsCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsManage))
        {
            return Result.Failure<ItemDto>(ItemErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ItemDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var item = await items.FindByIdAsync(command.ItemId, ct);
            if (item is null)
            {
                return Result.Failure<ItemDto>(ItemErrors.NotFound);
            }

            var locationMap = await items.GetLocationsByCodeAsync(ct);
            foreach (var input in command.Locations)
            {
                var code = input.LocationCode.Trim().ToUpperInvariant();
                if (!locationMap.TryGetValue(code, out var location))
                {
                    return Result.Failure<ItemDto>(
                        ValidationErrors.For("locations", $"Unknown location '{input.LocationCode}'."));
                }

                var setResult = item.SetReorderLevel(location.Id, input.ReorderLevel);
                if (!setResult.IsSuccess)
                {
                    return Result.Failure<ItemDto>(setResult.Error!);
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            var reloaded = await items.FindByIdAsync(item.Id, ct) ?? item;
            return Result.Success(ItemDto.From(reloaded));
        }, cancellationToken);
    }
}

public sealed class ListItemsHandler(ICurrentUser currentUser, IItemRepository items)
{
    public async Task<Result<PagedResult<ItemDto>>> HandleAsync(
        ListItemsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsView))
        {
            return Result.Failure<PagedResult<ItemDto>>(ItemErrors.Forbidden);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (list, total) = await items.ListAsync(query.Query, query.Category, query.Active, page, pageSize, cancellationToken);
        return Result.Success(new PagedResult<ItemDto>(list.Select(ItemDto.From).ToList(), total));
    }
}

public sealed class GetItemHandler(ICurrentUser currentUser, IItemRepository items)
{
    public async Task<Result<ItemDto>> HandleAsync(
        GetItemQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsView))
        {
            return Result.Failure<ItemDto>(ItemErrors.Forbidden);
        }

        var item = await items.FindByIdAsync(query.Id, cancellationToken);
        return item is null
            ? Result.Failure<ItemDto>(ItemErrors.NotFound)
            : Result.Success(ItemDto.From(item));
    }
}

public sealed class ListLocationsHandler(ICurrentUser currentUser, IItemRepository items)
{
    public async Task<Result<IReadOnlyList<LocationDto>>> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ItemsView) && !currentUser.HasPermission(Permissions.StockView))
        {
            return Result.Failure<IReadOnlyList<LocationDto>>(ItemErrors.Forbidden);
        }

        var locations = await items.ListLocationsAsync(cancellationToken);
        return Result.Success<IReadOnlyList<LocationDto>>(locations.Select(LocationDto.From).ToList());
    }
}
