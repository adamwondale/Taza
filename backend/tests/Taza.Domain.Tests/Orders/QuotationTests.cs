using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P03")]
public sealed class QuotationTests
{
    private static readonly Guid ClientId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ActorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 5);

    [Fact]
    public void LineTotal_IsQuantityTimesUnitPrice()
    {
        // UT-03-03
        var lineTotal = OrderLine.CalculateLineTotal(1000m, 12.50m);

        lineTotal.ShouldBe(12500.00m);
    }

    [Fact]
    public void LineTotal_RoundsHalfAwayFromZero()
    {
        // UT-03-04
        var lineTotal = OrderLine.CalculateLineTotal(3m, 0.005m);

        lineTotal.ShouldBe(0.02m);
    }

    [Fact]
    public void Total_IsSubtotalMinusDiscount()
    {
        // UT-03-05
        var lines = new[]
        {
            new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 1000m, "sheet", 12.50m),
            new OrderLineInput(OrderLineKind.Service, "Design fee", 1m, "job", 2500m),
        };

        var result = Order.Create(
            "TZ-2026-00010",
            ClientId,
            "Flyers",
            null,
            Deadline,
            PaymentTerms.OnDelivery,
            lines,
            ActorId,
            CreatedAt,
            discount: 1000m);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Subtotal.ShouldBe(15000m);
        result.Value.Discount.ShouldBe(1000m);
        result.Value.TotalAmount.ShouldBe(14000m);
    }

    [Fact]
    public void Discount_GreaterThanSubtotal_Fails()
    {
        // UT-03-06
        var lines = new[]
        {
            new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 100m, "sheet", 10m),
        };

        var result = Order.Create(
            "TZ-2026-00011",
            ClientId,
            "Flyers",
            null,
            Deadline,
            PaymentTerms.OnDelivery,
            lines,
            ActorId,
            CreatedAt,
            discount: 1001m);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("VALIDATION_FAILED");
    }
}
