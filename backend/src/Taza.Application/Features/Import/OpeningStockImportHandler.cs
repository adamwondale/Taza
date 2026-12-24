using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Stock;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Features.Import;

public sealed class OpeningStockImportHandler(
    ICurrentUser currentUser,
    IImportSpreadsheetReader reader,
    IStockRepository stock,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public const string OpeningReference = "OPENING";

    public async Task<Result<ImportResultDto>> HandleAsync(
        Stream stream,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        if (currentUser.Role != Role.SecondManager)
        {
            return Result.Failure<ImportResultDto>(
                new DomainError("AUTH_FORBIDDEN", "Only the Second Manager may import opening stock."));
        }

        var readResult = await reader.ReadOpeningStockAsync(stream, cancellationToken);
        if (!readResult.IsSuccess)
        {
            return Result.Failure<ImportResultDto>(readResult.Error!);
        }

        var rows = readResult.Value;
        var errors = new List<ImportRowError>();
        var prepared = new List<(OpeningStockImportRow Row, Item Item, Location Location)>(rows.Count);
        var itemCache = new Dictionary<string, Item?>(StringComparer.OrdinalIgnoreCase);
        var locationCache = new Dictionary<string, Location?>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var rowValid = true;
            Item? item = null;
            Location? location = null;

            if (string.IsNullOrWhiteSpace(row.ItemCode))
            {
                errors.Add(new ImportRowError(row.Row, "itemCode", "Item code is required."));
                rowValid = false;
            }
            else
            {
                var itemCode = row.ItemCode.Trim();
                if (!itemCache.TryGetValue(itemCode, out item))
                {
                    item = await stock.FindItemByCodeAsync(itemCode, cancellationToken);
                    itemCache[itemCode] = item;
                }

                if (item is null)
                {
                    errors.Add(new ImportRowError(row.Row, "itemCode", $"Unknown item code '{itemCode}'."));
                    rowValid = false;
                }
            }

            if (string.IsNullOrWhiteSpace(row.LocationCode))
            {
                errors.Add(new ImportRowError(row.Row, "locationCode", "Location code is required."));
                rowValid = false;
            }
            else
            {
                var locationCode = row.LocationCode.Trim();
                if (!locationCache.TryGetValue(locationCode, out location))
                {
                    location = await stock.FindLocationByCodeAsync(locationCode, cancellationToken);
                    locationCache[locationCode] = location;
                }

                if (location is null)
                {
                    errors.Add(new ImportRowError(row.Row, "locationCode", $"Unknown location code '{locationCode}'."));
                    rowValid = false;
                }
            }

            if (row.Quantity is null or <= 0m)
            {
                errors.Add(new ImportRowError(row.Row, "quantity", "Quantity must be greater than zero."));
                rowValid = false;
            }

            if (row.UnitCost is < 0m)
            {
                errors.Add(new ImportRowError(row.Row, "unitCost", "Unit cost cannot be negative."));
                rowValid = false;
            }

            if (rowValid && item is not null && location is not null)
            {
                prepared.Add((row, item, location));
            }
        }

        if (dryRun || errors.Count > 0)
        {
            var orderedErrors = errors
                .OrderBy(e => e.Row)
                .ThenBy(e => e.Field, StringComparer.Ordinal)
                .ToList();
            return Result.Success(new ImportResultDto(dryRun, rows.Count, 0, orderedErrors));
        }

        var now = timeProvider.GetUtcNow();
        var txResult = await unitOfWork.WithTransactionAsync(async ct =>
        {
            var imported = 0;
            foreach (var (row, item, location) in prepared)
            {
                var itemLocation = await stock.LockOrCreateItemLocationAsync(item.Id, location.Id, ct);
                var post = StockLedger.Post(
                    itemLocation,
                    new StockPostRequest(
                        item.Code,
                        location.Code,
                        StockMovementType.StockIn,
                        row.Quantity!.Value,
                        now,
                        UnitCost: row.UnitCost,
                        Reference: OpeningReference,
                        Reason: "Opening stock import",
                        ApprovedBy: currentUser.UserId));

                if (!post.IsSuccess)
                {
                    return Result.Failure<ImportResultDto>(post.Error!);
                }

                await stock.AddMovementAsync(post.Value.Movement, ct);
                imported++;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(new ImportResultDto(false, rows.Count, imported, []));
        }, cancellationToken);

        return txResult;
    }
}
