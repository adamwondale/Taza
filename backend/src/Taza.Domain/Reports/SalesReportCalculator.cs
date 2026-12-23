using Taza.Domain.Orders;

namespace Taza.Domain.Reports;

public sealed record SalesOrderInput(
    Guid OrderId,
    Guid ClientId,
    string ClientName,
    OrderCategory Category,
    OrderStatus Status,
    decimal TotalAmount);

public sealed record SalesByClientRow(
    Guid ClientId,
    string ClientName,
    int OrderCount,
    decimal TotalAmount);

public sealed record SalesByCategoryRow(
    OrderCategory Category,
    int OrderCount,
    decimal TotalAmount);

public static class SalesReportCalculator
{
    public static IReadOnlyList<SalesByClientRow> ByClient(IEnumerable<SalesOrderInput> orders) =>
        orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.ClientId)
            .Select(g => new SalesByClientRow(
                g.Key,
                g.First().ClientName,
                g.Count(),
                g.Sum(o => o.TotalAmount)))
            .OrderByDescending(r => r.TotalAmount)
            .ThenBy(r => r.ClientName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static IReadOnlyList<SalesByCategoryRow> ByCategory(IEnumerable<SalesOrderInput> orders) =>
        orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.Category)
            .Select(g => new SalesByCategoryRow(
                g.Key,
                g.Count(),
                g.Sum(o => o.TotalAmount)))
            .OrderBy(r => r.Category)
            .ToList();
}
