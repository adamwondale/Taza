using Taza.Domain.Common;

namespace Taza.Application.Features.Import;

public sealed record ImportRowError(int Row, string Field, string Message);

public sealed record ImportResultDto(
    bool DryRun,
    int TotalRows,
    int ImportedCount,
    IReadOnlyList<ImportRowError> Errors);

public sealed record ClientImportRow(
    int Row,
    string? Name,
    string? Type,
    string? Phone,
    string? ContactPerson,
    string? Telegram,
    string? WhatsApp,
    string? Email,
    string? Address,
    string? Tin,
    decimal? CreditLimit,
    string? Notes);

public sealed record OpeningStockImportRow(
    int Row,
    string? ItemCode,
    string? LocationCode,
    decimal? Quantity,
    decimal? UnitCost);

public interface IImportSpreadsheetReader
{
    Task<Result<IReadOnlyList<ClientImportRow>>> ReadClientsAsync(
        Stream stream,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<OpeningStockImportRow>>> ReadOpeningStockAsync(
        Stream stream,
        CancellationToken cancellationToken = default);
}
