using System.Globalization;
using ClosedXML.Excel;
using Taza.Application.Features.Import;
using Taza.Domain.Common;

namespace Taza.Infrastructure.Documents;

public sealed class ClosedXmlImportReader : IImportSpreadsheetReader
{
    public Task<Result<IReadOnlyList<ClientImportRow>>> ReadClientsAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet is null || worksheet.LastRowUsed() is null)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<ClientImportRow>>(
                    new DomainError("VALIDATION_FAILED", "The uploaded spreadsheet is empty.")));
            }

            var headers = ReadHeaders(worksheet);
            var lastRow = worksheet.LastRowUsed()!.RowNumber();
            var rows = new List<ClientImportRow>();

            for (var r = 2; r <= lastRow; r++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var xlRow = worksheet.Row(r);
                if (xlRow.IsEmpty())
                {
                    continue;
                }

                var creditLimitRaw = GetCell(xlRow, headers, "creditlimit", "credit_limit", "credit limit");
                decimal? creditLimit = null;
                if (!string.IsNullOrWhiteSpace(creditLimitRaw))
                {
                    if (!decimal.TryParse(creditLimitRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCredit))
                    {
                        return Task.FromResult(Result.Failure<IReadOnlyList<ClientImportRow>>(
                            new DomainError("VALIDATION_FAILED", $"Row {r}: creditLimit '{creditLimitRaw}' is not a valid number.")));
                    }

                    creditLimit = parsedCredit;
                }

                rows.Add(new ClientImportRow(
                    Row: r,
                    Name: GetCell(xlRow, headers, "name"),
                    Type: GetCell(xlRow, headers, "type"),
                    Phone: GetCell(xlRow, headers, "phone", "phones"),
                    ContactPerson: GetCell(xlRow, headers, "contactperson", "contact_person", "contact person"),
                    Telegram: GetCell(xlRow, headers, "telegram"),
                    WhatsApp: GetCell(xlRow, headers, "whatsapp", "whats_app"),
                    Email: GetCell(xlRow, headers, "email"),
                    Address: GetCell(xlRow, headers, "address"),
                    Tin: GetCell(xlRow, headers, "tin"),
                    CreditLimit: creditLimit,
                    Notes: GetCell(xlRow, headers, "notes")));
            }

            return Task.FromResult(Result.Success<IReadOnlyList<ClientImportRow>>(rows));
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or ArgumentException or IOException)
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<ClientImportRow>>(
                new DomainError("VALIDATION_FAILED", "The uploaded file is not a valid .xlsx workbook.")));
        }
    }

    public Task<Result<IReadOnlyList<OpeningStockImportRow>>> ReadOpeningStockAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet is null || worksheet.LastRowUsed() is null)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<OpeningStockImportRow>>(
                    new DomainError("VALIDATION_FAILED", "The uploaded spreadsheet is empty.")));
            }

            var headers = ReadHeaders(worksheet);
            var lastRow = worksheet.LastRowUsed()!.RowNumber();
            var rows = new List<OpeningStockImportRow>();

            for (var r = 2; r <= lastRow; r++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var xlRow = worksheet.Row(r);
                if (xlRow.IsEmpty())
                {
                    continue;
                }

                var qtyRaw = GetCell(xlRow, headers, "quantity", "qty");
                decimal? qty = null;
                if (!string.IsNullOrWhiteSpace(qtyRaw)
                    && decimal.TryParse(qtyRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedQty))
                {
                    qty = parsedQty;
                }

                var unitCostRaw = GetCell(xlRow, headers, "unitcost", "unit_cost", "unit cost");
                decimal? unitCost = null;
                if (!string.IsNullOrWhiteSpace(unitCostRaw))
                {
                    if (!decimal.TryParse(unitCostRaw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
                    {
                        return Task.FromResult(Result.Failure<IReadOnlyList<OpeningStockImportRow>>(
                            new DomainError("VALIDATION_FAILED", $"Row {r}: unitCost '{unitCostRaw}' is not a valid number.")));
                    }

                    unitCost = parsedCost;
                }

                rows.Add(new OpeningStockImportRow(
                    Row: r,
                    ItemCode: GetCell(xlRow, headers, "itemcode", "item_code", "item code", "code"),
                    LocationCode: GetCell(xlRow, headers, "locationcode", "location_code", "location code", "location"),
                    Quantity: qty,
                    UnitCost: unitCost));
            }

            return Task.FromResult(Result.Success<IReadOnlyList<OpeningStockImportRow>>(rows));
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or ArgumentException or IOException)
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<OpeningStockImportRow>>(
                new DomainError("VALIDATION_FAILED", "The uploaded file is not a valid .xlsx workbook.")));
        }
    }

    private static Dictionary<string, int> ReadHeaders(IXLWorksheet worksheet)
    {
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var headerRow = worksheet.Row(1);
        var lastCol = worksheet.LastColumnUsed()?.ColumnNumber() ?? 0;

        for (var col = 1; col <= lastCol; col++)
        {
            var value = headerRow.Cell(col).GetString().Trim();
            if (!string.IsNullOrEmpty(value))
            {
                headers[NormalizeHeader(value)] = col;
            }
        }

        return headers;
    }

    private static string? GetCell(IXLRow row, Dictionary<string, int> headers, params string[] aliases)
    {
        foreach (var alias in aliases)
        {
            if (headers.TryGetValue(NormalizeHeader(alias), out var col))
            {
                var value = row.Cell(col).GetString().Trim();
                return string.IsNullOrEmpty(value) ? null : value;
            }
        }

        return null;
    }

    private static string NormalizeHeader(string header) =>
        header.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("_", string.Empty, StringComparison.Ordinal);
}
