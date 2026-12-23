using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Interfaces;
using Taza.Infrastructure.Documents;
using UglyToad.PdfPig;

namespace Taza.Application.Tests.Features.Reports;

[Trait("Phase", "P12")]
public sealed class QuotationPdfTests
{
    [Fact]
    public void Pdf_ContainsOrderNumberAndBothDates()
    {
        // 28 Nov 2026 == ኅዳር 19, 2019 in Ethiopian calendar
        var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(3)));
        var generator = new QuotationPdfGenerator();

        var model = new QuotationPdfModel(
            OrderNo: "TZ-2026-00001",
            ClientName: "Abebe Printing Buyer",
            ClientPhone: "0911000001",
            Title: "A4 Flyers",
            IssuedAt: fakeTime.GetUtcNow(),
            Deadline: new DateOnly(2026, 12, 5),
            Language: "am",
            Lines:
            [
                new QuotationPdfLine("A4 full color flyer", 1000m, "sheet", 12.50m, 12500m),
            ],
            Subtotal: 12500m,
            Discount: 500m,
            TotalAmount: 12000m);

        var bytes = generator.Generate(model);
        bytes.Length.ShouldBeGreaterThan(0);

        using var stream = new MemoryStream(bytes);
        using var document = PdfDocument.Open(stream);
        var text = string.Join("\n", document.GetPages().Select(p => p.Text));

        text.ShouldContain("TZ-2026-00001");
        text.ShouldContain("ኅዳር 19, 2019");
        text.ShouldContain("28 Nov 2026");
    }
}
