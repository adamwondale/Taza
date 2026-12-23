using Shouldly;
using Taza.Domain.Notifications;

namespace Taza.Domain.Tests.Notifications;

public sealed class TemplateTests
{
    private static readonly Guid OrderId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TicketId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    [Trait("Phase", "P11")]
    public void PaymentReceived_ForAccountant_ContainsAmount()
    {
        // UT-11-05
        var rendered = NotificationTemplates.Render(
            NotificationTypes.PaymentReceived,
            language: "en",
            canViewPrices: true,
            new NotificationTemplateContext(
                OrderId: OrderId,
                OrderNo: "TZ-2026-0042",
                Amount: 25_000m));

        rendered.Body.ShouldContain("25,000.00 ETB");
        rendered.TelegramText.ShouldContain("25,000.00 ETB");
        rendered.Body.ShouldEndWith($"/orders/{OrderId}");
        rendered.TelegramText.ShouldEndWith($"/orders/{OrderId}");
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void TicketAssigned_ForOperator_ContainsNoAmount()
    {
        // UT-11-06
        var rendered = NotificationTemplates.Render(
            NotificationTypes.TicketAssigned,
            language: "en",
            canViewPrices: false,
            new NotificationTemplateContext(
                OrderId: OrderId,
                OrderNo: "TZ-2026-0042",
                TicketId: TicketId,
                TicketNo: "TK-010",
                Amount: 25_000m));

        rendered.Title.ShouldNotContain("ETB");
        rendered.Body.ShouldNotContain("ETB");
        rendered.TelegramText.ShouldNotContain("ETB");
        rendered.Body.ShouldEndWith($"/floor/tickets/{TicketId}");
        rendered.TelegramText.ShouldEndWith($"/floor/tickets/{TicketId}");
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void AmharicUser_GetsAmharicTemplate()
    {
        // UT-11-07
        var rendered = NotificationTemplates.Render(
            NotificationTypes.ProductionCompleted,
            language: "am",
            canViewPrices: false,
            new NotificationTemplateContext(
                OrderId: OrderId,
                OrderNo: "TZ-2026-0042"));

        rendered.Title.Any(ch => ch is >= '\u1200' and <= '\u137F').ShouldBeTrue();
        rendered.Body.Any(ch => ch is >= '\u1200' and <= '\u137F').ShouldBeTrue();
        rendered.Body.ShouldEndWith($"/orders/{OrderId}");
        rendered.TelegramText.ShouldEndWith($"/orders/{OrderId}");
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void ExistingP05ToP09EnglishTitles_PreservedExact()
    {
        NotificationTemplates.Render(NotificationTypes.StockLow, "en", false, new(ItemCode: "PAPER-A4-80"))
            .Title.ShouldBe("Low stock PAPER-A4-80");
        NotificationTemplates.Render(NotificationTypes.StockOut, "en", false, new(ItemCode: "PAPER-A4-80"))
            .Title.ShouldBe("Out of stock PAPER-A4-80");
        NotificationTemplates.Render(NotificationTypes.StockRecovered, "en", false, new(ItemCode: "PAPER-A4-80"))
            .Title.ShouldBe("Stock recovered PAPER-A4-80");
        NotificationTemplates.Render(NotificationTypes.MaterialShortage, "en", false, new(ItemCode: "INK-BLK", OrderId: OrderId, OrderNo: "TZ-1"))
            .Title.ShouldBe("Shortage INK-BLK");
        NotificationTemplates.Render(NotificationTypes.SampleReady, "en", false, new(OrderId: OrderId, OrderNo: "TZ-1"))
            .Title.ShouldBe("Sample ready");
        NotificationTemplates.Render(NotificationTypes.ProductionCompleted, "en", false, new(OrderId: OrderId, OrderNo: "TZ-1"))
            .Title.ShouldBe("Production completed");
        NotificationTemplates.Render(NotificationTypes.ChequeBounced, "en", true, new(OrderId: OrderId, OrderNo: "TZ-1", Amount: 5_000m))
            .Title.ShouldBe("Cheque bounced");
    }

    [Fact]
    [Trait("Phase", "P11")]
    public void ChequeBounced_WithoutPricePermission_OmitsEtb()
    {
        var rendered = NotificationTemplates.Render(
            NotificationTypes.ChequeBounced,
            language: "en",
            canViewPrices: false,
            new NotificationTemplateContext(
                OrderId: OrderId,
                OrderNo: "TZ-2026-0099",
                Amount: 15_000m));

        rendered.Body.ShouldNotContain("ETB");
        rendered.TelegramText.ShouldNotContain("ETB");
        rendered.Body.ShouldEndWith($"/orders/{OrderId}");
    }
}
