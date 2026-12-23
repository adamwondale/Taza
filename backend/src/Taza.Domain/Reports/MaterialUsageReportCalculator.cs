namespace Taza.Domain.Reports;

public sealed record MaterialUsageInput(
    Guid OrderId,
    string OrderNo,
    Guid? ItemId,
    string Description,
    string Unit,
    decimal PlannedQty,
    decimal IssuedQty,
    decimal ReturnedQty);

public sealed record MaterialUsageRow(
    Guid OrderId,
    string OrderNo,
    Guid? ItemId,
    string Description,
    string Unit,
    decimal PlannedQty,
    decimal NetActualQty,
    decimal VarianceQty);

public static class MaterialUsageReportCalculator
{
    public static IReadOnlyList<MaterialUsageRow> Compute(IEnumerable<MaterialUsageInput> rows) =>
        rows
            .Select(r =>
            {
                var netActual = r.IssuedQty - r.ReturnedQty;
                return new MaterialUsageRow(
                    r.OrderId,
                    r.OrderNo,
                    r.ItemId,
                    r.Description,
                    r.Unit,
                    r.PlannedQty,
                    netActual,
                    netActual - r.PlannedQty);
            })
            .ToList();
}
