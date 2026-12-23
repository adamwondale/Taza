using System.Globalization;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Reports;
using Taza.Domain.Users;

namespace Taza.Application.Features.Reports;

public sealed record GetReportQuery(
    string Name,
    DateOnly? From = null,
    DateOnly? To = null);

public sealed record ReportResultDto(
    string Name,
    string Title,
    bool IsMoneyReport,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<object?>> Rows)
{
    public ReportExportTable ToExportTable() =>
        new(Title, Name, Columns, Rows);
}

public static class ReportCatalog
{
    public static readonly HashSet<string> MoneyReports = new(StringComparer.OrdinalIgnoreCase)
    {
        "sales-by-client",
        "sales-by-category",
        "payments-by-method",
        "receivables-ageing",
    };

    public static readonly HashSet<string> StockReports = new(StringComparer.OrdinalIgnoreCase)
    {
        "stock-balance",
        "stock-movements",
        "material-usage",
        "damage",
    };

    public static readonly HashSet<string> OperationalReports = new(StringComparer.OrdinalIgnoreCase)
    {
        "orders",
        "revisions",
        "turnaround",
    };

    public static readonly IReadOnlyList<string> AllNames =
    [
        "orders",
        "sales-by-client",
        "sales-by-category",
        "payments-by-method",
        "receivables-ageing",
        "stock-balance",
        "stock-movements",
        "material-usage",
        "damage",
        "revisions",
        "turnaround",
    ];
}

public sealed class GetReportHandler(
    IReportRepository reports,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
{
    public async Task<Result<ReportResultDto>> HandleAsync(
        GetReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var name = query.Name.Trim().ToLowerInvariant();
        if (!ReportCatalog.AllNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return Result.Failure<ReportResultDto>(new DomainError(
                "NOT_FOUND",
                $"Unknown report '{query.Name}'."));
        }

        if (ReportCatalog.MoneyReports.Contains(name))
        {
            if (!currentUser.HasPermission(Permissions.PricesView)
                || !currentUser.HasPermission(Permissions.ReportsFinance))
            {
                return Result.Failure<ReportResultDto>(new DomainError(
                    "AUTH_FORBIDDEN",
                    "Money reports require prices.view and reports.finance permissions."));
            }
        }
        else if (ReportCatalog.StockReports.Contains(name))
        {
            if (!currentUser.HasPermission(Permissions.ReportsStockOwn)
                && !currentUser.HasPermission(Permissions.ReportsOperational))
            {
                return Result.Failure<ReportResultDto>(new DomainError(
                    "AUTH_FORBIDDEN",
                    "You do not have permission to view stock reports."));
            }
        }
        else if (!currentUser.HasPermission(Permissions.ReportsOperational))
        {
            return Result.Failure<ReportResultDto>(new DomainError(
                "AUTH_FORBIDDEN",
                "You do not have permission to view operational reports."));
        }

        var today = timeProvider.GetAddisAbabaToday();
        var fromAt = query.From is { } f ? new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(3)) : (DateTimeOffset?)null;
        var toAt = query.To is { } t ? new DateTimeOffset(t.ToDateTime(TimeOnly.MaxValue), TimeSpan.FromHours(3)) : (DateTimeOffset?)null;
        var scopedLocation = ResolveFloorStoreScope();

        return name switch
        {
            "orders" => Result.Success(await BuildOrdersReportAsync(query.From, query.To, cancellationToken)),
            "sales-by-client" => Result.Success(await BuildSalesByClientReportAsync(query.From, query.To, cancellationToken)),
            "sales-by-category" => Result.Success(await BuildSalesByCategoryReportAsync(query.From, query.To, cancellationToken)),
            "payments-by-method" => Result.Success(await BuildPaymentsByMethodReportAsync(fromAt, toAt, cancellationToken)),
            "receivables-ageing" => Result.Success(await BuildReceivablesAgeingReportAsync(today, cancellationToken)),
            "stock-balance" => Result.Success(await BuildStockBalanceReportAsync(scopedLocation, cancellationToken)),
            "stock-movements" => Result.Success(await BuildStockMovementsReportAsync(scopedLocation, fromAt, toAt, cancellationToken)),
            "material-usage" => Result.Success(await BuildMaterialUsageReportAsync(query.From, query.To, cancellationToken)),
            "damage" => Result.Success(await BuildDamageReportAsync(scopedLocation, fromAt, toAt, cancellationToken)),
            "revisions" => Result.Success(await BuildRevisionsReportAsync(query.From, query.To, cancellationToken)),
            "turnaround" => Result.Success(await BuildTurnaroundReportAsync(query.From, query.To, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(new DomainError("NOT_FOUND", $"Unknown report '{query.Name}'.")),
        };
    }

    private string? ResolveFloorStoreScope() =>
        currentUser.Role switch
        {
            Role.PrintLead => Location.Store2F,
            Role.GarmentLead => Location.Store6F,
            _ => null,
        };

    private async Task<ReportResultDto> BuildOrdersReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var orders = await reports.ListOrdersForReportAsync(from, to, cancellationToken);
        var clientNames = await reports.GetClientNamesAsync(orders.Select(o => o.ClientId).Distinct().ToArray(), cancellationToken);
        var canSeePrices = currentUser.HasPermission(Permissions.PricesView);

        string[] headers = canSeePrices
            ? ["Order No", "Client", "Title", "Category", "Status", "Deadline", "Total Amount"]
            : ["Order No", "Client", "Title", "Category", "Status", "Deadline"];

        var rows = orders
            .OrderBy(o => o.OrderNo, StringComparer.Ordinal)
            .Select(o =>
            {
                var client = clientNames.TryGetValue(o.ClientId, out var c) ? c : string.Empty;
                var row = new List<object?>
                {
                    o.OrderNo,
                    client,
                    o.Title,
                    o.Category.ToString(),
                    o.Status.ToString(),
                    o.Deadline.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                };
                if (canSeePrices)
                {
                    row.Add(o.TotalAmount);
                }

                return (IReadOnlyList<object?>)row;
            })
            .ToList();

        return new ReportResultDto("orders", "Orders Report", false, headers, rows);
    }

    private async Task<ReportResultDto> BuildSalesByClientReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var orders = await reports.ListOrdersForReportAsync(from, to, cancellationToken);
        var clientNames = await reports.GetClientNamesAsync(orders.Select(o => o.ClientId).Distinct().ToArray(), cancellationToken);
        var inputs = orders.Select(o => new SalesOrderInput(
            o.Id,
            o.ClientId,
            clientNames.TryGetValue(o.ClientId, out var c) ? c : o.ClientId.ToString(),
            o.Category,
            o.Status,
            o.TotalAmount));

        var summary = SalesReportCalculator.ByClient(inputs);
        var rows = summary
            .Select(r => (IReadOnlyList<object?>)[r.ClientName, r.OrderCount, r.TotalAmount])
            .ToList();

        return new ReportResultDto("sales-by-client", "Sales by Client", true, ["Client", "Orders", "Total Amount"], rows);
    }

    private async Task<ReportResultDto> BuildSalesByCategoryReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var orders = await reports.ListOrdersForReportAsync(from, to, cancellationToken);
        var inputs = orders.Select(o => new SalesOrderInput(
            o.Id,
            o.ClientId,
            string.Empty,
            o.Category,
            o.Status,
            o.TotalAmount));

        var summary = SalesReportCalculator.ByCategory(inputs);
        var rows = summary
            .Select(r => (IReadOnlyList<object?>)[r.Category.ToString(), r.OrderCount, r.TotalAmount])
            .ToList();

        return new ReportResultDto("sales-by-category", "Sales by Category", true, ["Category", "Orders", "Total Amount"], rows);
    }

    private async Task<ReportResultDto> BuildPaymentsByMethodReportAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var payments = await reports.ListPaymentsForReportAsync(from, to, cancellationToken);
        var rows = payments
            .GroupBy(p => p.Method)
            .OrderBy(g => g.Key)
            .Select(g => (IReadOnlyList<object?>)[
                g.Key.ToString(),
                g.Count(),
                g.Sum(p => p.IsReversal ? -p.Amount : p.Amount)
            ])
            .ToList();

        return new ReportResultDto("payments-by-method", "Payments by Method", true, ["Method", "Count", "Net Amount"], rows);
    }

    private async Task<ReportResultDto> BuildReceivablesAgeingReportAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var receivables = await reports.ListReceivablesForAgeingAsync(today, cancellationToken);
        var summary = ReceivablesAgeing.Summarize(
            receivables.Select(r => new ReceivableAgeingInput(r.OrderId, r.DueDate, r.BalanceDue)),
            today);

        var rows = summary
            .Select(b => (IReadOnlyList<object?>)[b.Bucket, b.Count, b.TotalAmount])
            .ToList();

        return new ReportResultDto("receivables-ageing", "Receivables Ageing", true, ["Bucket", "Orders", "Balance Due"], rows);
    }

    private async Task<ReportResultDto> BuildStockBalanceReportAsync(
        string? locationCode,
        CancellationToken cancellationToken)
    {
        var balances = await reports.ListStockBalancesForReportAsync(locationCode, cancellationToken);
        var rows = balances
            .Select(b => (IReadOnlyList<object?>)[
                b.ItemCode,
                b.ItemNameEn,
                b.LocationCode,
                b.OnHand,
                b.Reserved,
                b.Available,
                b.ReorderLevel,
                b.State
            ])
            .ToList();

        return new ReportResultDto(
            "stock-balance",
            "Stock Balance",
            false,
            ["Item Code", "Item", "Location", "On Hand", "Reserved", "Available", "Reorder Level", "State"],
            rows);
    }

    private async Task<ReportResultDto> BuildStockMovementsReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var movements = await reports.ListStockMovementsForReportAsync(locationCode, from, to, cancellationToken);
        var rows = movements
            .Select(m => (IReadOnlyList<object?>)[
                m.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                m.ItemCode,
                m.ItemNameEn,
                m.LocationCode,
                m.Type,
                m.Quantity,
                m.Reference ?? string.Empty
            ])
            .ToList();

        return new ReportResultDto(
            "stock-movements",
            "Stock Movements",
            false,
            ["At", "Item Code", "Item", "Location", "Type", "Quantity", "Reference"],
            rows);
    }

    private async Task<ReportResultDto> BuildMaterialUsageReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var usage = await reports.ListMaterialUsageForReportAsync(from, to, cancellationToken);
        var computed = MaterialUsageReportCalculator.Compute(
            usage.Select(u => new MaterialUsageInput(
                u.OrderId,
                u.OrderNo,
                u.ItemId,
                $"{u.ItemCode} - {u.ItemNameEn}",
                u.Unit,
                u.PlannedQty,
                u.IssuedQty,
                u.ReturnedQty)));

        var rows = computed
            .Select(r => (IReadOnlyList<object?>)[
                r.OrderNo,
                r.Description,
                r.Unit,
                r.PlannedQty,
                r.NetActualQty,
                r.VarianceQty
            ])
            .ToList();

        return new ReportResultDto(
            "material-usage",
            "Material Usage",
            false,
            ["Order No", "Item", "Unit", "Planned", "Net Actual", "Variance"],
            rows);
    }

    private async Task<ReportResultDto> BuildDamageReportAsync(
        string? locationCode,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var damage = await reports.ListDamageForReportAsync(locationCode, from, to, cancellationToken);
        var rows = damage
            .Select(d => (IReadOnlyList<object?>)[
                d.RequestedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                d.ItemCode,
                d.ItemNameEn,
                d.LocationCode,
                d.Quantity,
                d.Status,
                d.Reason
            ])
            .ToList();

        return new ReportResultDto(
            "damage",
            "Damage Report",
            false,
            ["Date", "Item Code", "Item", "Location", "Quantity", "Status", "Reason"],
            rows);
    }

    private async Task<ReportResultDto> BuildRevisionsReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var orders = await reports.ListOrdersForReportAsync(from, to, cancellationToken);
        var rows = orders
            .Where(o => o.DesignRevisions > 0 || o.SampleRevisions > 0)
            .OrderByDescending(o => o.DesignRevisions + o.SampleRevisions)
            .Select(o => (IReadOnlyList<object?>)[
                o.OrderNo,
                o.Title,
                o.DesignRevisions,
                o.SampleRevisions,
                o.DesignRevisions + o.SampleRevisions
            ])
            .ToList();

        return new ReportResultDto(
            "revisions",
            "Revisions Report",
            false,
            ["Order No", "Title", "Design Revisions", "Sample Revisions", "Total Revisions"],
            rows);
    }

    private async Task<ReportResultDto> BuildTurnaroundReportAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken)
    {
        var orders = await reports.ListOrdersWithHistoryAsync(from, to, cancellationToken);
        var summary = TurnaroundCalculator.CalculateAverageDaysPerPhase(orders.SelectMany(o => o.History));
        var rows = summary
            .Select(s => (IReadOnlyList<object?>)[s.Phase.ToString(), s.SampleCount, s.AverageDays])
            .ToList();

        return new ReportResultDto(
            "turnaround",
            "Turnaround Report",
            false,
            ["Phase", "Samples", "Average Days"],
            rows);
    }
}
