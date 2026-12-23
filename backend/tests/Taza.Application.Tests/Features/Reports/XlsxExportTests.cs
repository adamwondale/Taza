using ClosedXML.Excel;
using Shouldly;
using Taza.Application.Common.Interfaces;
using Taza.Infrastructure.Documents;

namespace Taza.Application.Tests.Features.Reports;

[Trait("Phase", "P12")]
public sealed class XlsxExportTests
{
    [Fact]
    public void OrdersReport_HeaderRowAndRowCount()
    {
        var exporter = new XlsxReportExporter();
        var table = new ReportExportTable(
            Title: "Orders Report",
            SheetName: "orders",
            Headers: ["Order No", "Title", "Status", "Total"],
            Rows:
            [
                ["TZ-2026-00001", "A4 Flyers", "pending", 12500m],
                ["TZ-2026-00002", "Polo Shirts", "inProduction", 32000m],
            ]);

        var bytes = exporter.Export(table);
        bytes.Length.ShouldBeGreaterThan(0);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.First();
        var usedRows = sheet.RowsUsed().ToList();

        usedRows.Count.ShouldBe(3); // 1 header + 2 data rows
        sheet.Cell(1, 1).GetString().ShouldBe("Order No");
        sheet.Cell(2, 1).GetString().ShouldBe("TZ-2026-00001");
        sheet.Cell(3, 1).GetString().ShouldBe("TZ-2026-00002");
    }
}
