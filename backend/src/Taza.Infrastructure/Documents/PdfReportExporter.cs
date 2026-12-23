using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Taza.Application.Common.Interfaces;

namespace Taza.Infrastructure.Documents;

public sealed class PdfReportExporter : IPdfReportExporter
{
    public byte[] Export(ReportExportTable table)
    {
        PdfFontRegistrar.EnsureInitialized();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontRegistrar.PreferredFontFamily).FontSize(9));

                page.Header().PaddingBottom(10).Row(row =>
                {
                    if (PdfFontRegistrar.LogoPath is not null)
                    {
                        row.ConstantItem(96).Image(PdfFontRegistrar.LogoPath).FitArea();
                    }

                    row.RelativeItem().AlignRight().Column(col =>
                    {
                        col.Item().Text(table.Title).Bold().FontSize(14);
                        col.Item().Text("Taza Printing and Advertising").FontSize(8).FontColor(Colors.Grey.Darken1);
                    });
                });

                page.Content().Table(pdfTable =>
                {
                    pdfTable.ColumnsDefinition(columns =>
                    {
                        foreach (var _ in table.Headers)
                        {
                            columns.RelativeColumn();
                        }
                    });

                    pdfTable.Header(header =>
                    {
                        foreach (var h in table.Headers)
                        {
                            header.Cell().Background(Colors.Grey.Lighten3)
                                .BorderBottom(1).BorderColor(Colors.Grey.Medium)
                                .Padding(5).Text(h).SemiBold();
                        }
                    });

                    foreach (var row in table.Rows)
                    {
                        foreach (var value in row)
                        {
                            var text = value switch
                            {
                                null => string.Empty,
                                decimal d => d.ToString("N2", CultureInfo.InvariantCulture),
                                _ => value.ToString() ?? string.Empty,
                            };
                            pdfTable.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                                .Padding(4).Text(text);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
