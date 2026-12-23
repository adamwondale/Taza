using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Taza.Application.Common.Interfaces;
using Taza.Domain.Common;

namespace Taza.Infrastructure.Documents;

public sealed class DeliveryNotePdfGenerator : IDeliveryNotePdfGenerator
{
    public byte[] Generate(DeliveryNotePdfModel model)
    {
        PdfFontRegistrar.EnsureInitialized();

        var isAmharic = string.Equals(model.Language, "am", StringComparison.OrdinalIgnoreCase);
        var deliveredDate = DateOnly.FromDateTime(model.DeliveredAt.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var ethDate = EthiopianCalendar.Format(EthiopianCalendar.FromGregorian(deliveredDate), isAmharic ? "am" : "en");
        var gregDate = deliveredDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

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
                        col.Item().Text(isAmharic ? "የርክክብ ሰነድ / Delivery Note" : "Delivery Note").Bold().FontSize(18);
                        col.Item().Text(model.OrderNo).SemiBold().FontSize(12);
                        col.Item().Text($"{ethDate} / {gregDate}").FontSize(9).FontColor(Colors.Grey.Darken1);
                    });
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(client =>
                        {
                            client.Item().Text(isAmharic ? "ደንበኛ / Client" : "Client").SemiBold();
                            client.Item().Text(model.ClientName);
                        });

                        row.RelativeItem().AlignRight().Column(receiver =>
                        {
                            receiver.Item().Text(isAmharic ? "ተቀባይ / Receiver" : "Receiver").SemiBold();
                            receiver.Item().Text(model.ReceiverName);
                            receiver.Item().Text(model.ReceiverPhone).FontColor(Colors.Grey.Darken1);
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(36);
                            columns.RelativeColumn(5);
                            columns.RelativeColumn(1.5f);
                            columns.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("#");
                            header.Cell().Element(HeaderCell).Text(isAmharic ? "መግለጫ / Description" : "Description");
                            header.Cell().Element(HeaderCell).AlignRight().Text(isAmharic ? "ብዛት / Qty" : "Qty");
                            header.Cell().Element(HeaderCell).Text(isAmharic ? "መለኪያ / Unit" : "Unit");
                        });

                        foreach (var line in model.Lines)
                        {
                            table.Cell().Element(BodyCell).Text(line.LineNo.ToString(CultureInfo.InvariantCulture));
                            table.Cell().Element(BodyCell).Text(line.Description);
                            table.Cell().Element(BodyCell).AlignRight().Text(line.Quantity.ToString("0.###", CultureInfo.InvariantCulture));
                            table.Cell().Element(BodyCell).Text(line.Unit);
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(model.Notes))
                    {
                        col.Item().Column(notes =>
                        {
                            notes.Item().Text(isAmharic ? "ማስታወሻ / Notes" : "Notes").SemiBold();
                            notes.Item().Text(model.Notes);
                        });
                    }

                    col.Item().PaddingTop(36).Row(row =>
                    {
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Medium).Padding(12).Height(72).Column(sig =>
                        {
                            sig.Item().Text(isAmharic ? "የተቀባይ ፊርማ / Receiver Signature" : "Receiver Signature").SemiBold().FontSize(9);
                            sig.Item().PaddingTop(28).LineHorizontal(1).LineColor(Colors.Grey.Darken1);
                            sig.Item().PaddingTop(2).Text($"{model.ReceiverName} ({model.ReceiverPhone})").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });

                        row.ConstantItem(24);

                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Medium).Padding(12).Height(72).Column(sig =>
                        {
                            sig.Item().Text(isAmharic ? "የአስረካቢ ፊርማ / Delivered By" : "Delivered By").SemiBold().FontSize(9);
                            sig.Item().PaddingTop(28).LineHorizontal(1).LineColor(Colors.Grey.Darken1);
                            sig.Item().PaddingTop(2).Text("Taza Printing and Advertising").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });

                page.Footer().AlignCenter().Text($"Delivery ID: {model.DeliveryId}")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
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
