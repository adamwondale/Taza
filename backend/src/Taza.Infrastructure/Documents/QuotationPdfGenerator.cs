using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Taza.Application.Common.Interfaces;
using Taza.Domain.Common;

namespace Taza.Infrastructure.Documents;

public sealed class QuotationPdfGenerator : IQuotationPdfGenerator
{
    public byte[] Generate(QuotationPdfModel model)
    {
        PdfFontRegistrar.EnsureInitialized();

        var isAmharic = string.Equals(model.Language, "am", StringComparison.OrdinalIgnoreCase);
        var issuedDate = DateOnly.FromDateTime(model.IssuedAt.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var ethIssued = EthiopianCalendar.Format(EthiopianCalendar.FromGregorian(issuedDate), isAmharic ? "am" : "en");
        var gregIssued = issuedDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

        var ethDeadline = EthiopianCalendar.Format(EthiopianCalendar.FromGregorian(model.Deadline), isAmharic ? "am" : "en");
        var gregDeadline = model.Deadline.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontRegistrar.PreferredFontFamily).FontSize(10));

                page.Header().Row(row =>
                {
                    if (PdfFontRegistrar.LogoPath is not null)
                    {
                        row.ConstantItem(120).Image(PdfFontRegistrar.LogoPath).FitArea();
                    }

                    row.RelativeItem().AlignRight().Column(col =>
                    {
                        col.Item().Text(isAmharic ? "ዋጋ ግምት / Quotation" : "Quotation").Bold().FontSize(18);
                        col.Item().Text(model.OrderNo).SemiBold().FontSize(12);
                        col.Item().Text($"{ethIssued} / {gregIssued}").FontSize(9).FontColor(Colors.Grey.Darken1);
                    });
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(info =>
                        {
                            info.Item().Text(isAmharic ? "ደንበኛ / Client" : "Client").SemiBold();
                            info.Item().Text(model.ClientName);
                            if (!string.IsNullOrWhiteSpace(model.ClientPhone))
                            {
                                info.Item().Text(model.ClientPhone).FontColor(Colors.Grey.Darken1);
                            }
                        });

                        row.RelativeItem().AlignRight().Column(meta =>
                        {
                            meta.Item().Text(isAmharic ? "ሥራ / Job" : "Job").SemiBold();
                            meta.Item().Text(model.Title);
                            meta.Item().Text($"{(isAmharic ? "ቀነ ገደብ / Deadline" : "Deadline")}: {ethDeadline} / {gregDeadline}");
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(1.2f);
                            columns.RelativeColumn(1.6f);
                            columns.RelativeColumn(1.8f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text(isAmharic ? "መግለጫ / Description" : "Description");
                            header.Cell().Element(HeaderCell).AlignRight().Text(isAmharic ? "ብዛት / Qty" : "Qty");
                            header.Cell().Element(HeaderCell).Text(isAmharic ? "መለኪያ / Unit" : "Unit");
                            header.Cell().Element(HeaderCell).AlignRight().Text(isAmharic ? "ነጠላ ዋጋ / Unit Price" : "Unit Price");
                            header.Cell().Element(HeaderCell).AlignRight().Text(isAmharic ? "ጠቅላላ / Total" : "Total");
                        });

                        foreach (var line in model.Lines)
                        {
                            table.Cell().Element(BodyCell).Text(line.Description);
                            table.Cell().Element(BodyCell).AlignRight().Text(line.Quantity.ToString("0.###", CultureInfo.InvariantCulture));
                            table.Cell().Element(BodyCell).Text(line.Unit);
                            table.Cell().Element(BodyCell).AlignRight().Text(line.UnitPrice.ToString("N2", CultureInfo.InvariantCulture));
                            table.Cell().Element(BodyCell).AlignRight().Text(line.LineTotal.ToString("N2", CultureInfo.InvariantCulture));
                        }
                    });

                    col.Item().AlignRight().Width(240).Table(totals =>
                    {
                        totals.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });

                        totals.Cell().PaddingVertical(3).Text(isAmharic ? "ንዑስ ድምር / Subtotal" : "Subtotal");
                        totals.Cell().PaddingVertical(3).AlignRight().Text($"ETB {model.Subtotal:N2}");

                        totals.Cell().PaddingVertical(3).Text(isAmharic ? "ቅናሽ / Discount" : "Discount");
                        totals.Cell().PaddingVertical(3).AlignRight().Text($"ETB {model.Discount:N2}");

                        totals.Cell().BorderTop(1).PaddingTop(4).Text(isAmharic ? "ጠቅላላ ዋጋ / Total" : "Total").Bold();
                        totals.Cell().BorderTop(1).PaddingTop(4).AlignRight().Text($"ETB {model.TotalAmount:N2}").Bold();
                    });
                });

                page.Footer().AlignCenter().Text("Taza Printing and Advertising")
                    .FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }

    private static IContainer HeaderCell(IContainer container) =>
        container.Background(Colors.Grey.Lighten3).BorderBottom(1).BorderColor(Colors.Grey.Medium)
            .PaddingVertical(6).PaddingHorizontal(6).DefaultTextStyle(x => x.SemiBold());

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(6).PaddingHorizontal(6);
}
