using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P03")]
public sealed class OrderTests
{
    private static readonly Guid ClientId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ActorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset CreatedAt = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Deadline = new(2026, 12, 5);

    [Fact]
    public void Create_ValidInput_StartsPendingReviewWithDefaults()
    {
        // UT-03-01
        var lines = new[]
        {
            new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 1000m, "sheet", 12.50m),
        };

        var result = Order.Create(
            orderNo: "TZ-2026-00001",
            clientId: ClientId,
            title: "Flyers",
            specifications: new OrderSpecifications("Glossy 150gsm"),
            deadline: Deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: lines,
            actorId: ActorId,
            createdAt: CreatedAt);

        result.IsSuccess.ShouldBeTrue();
        var order = result.Value;
        order.Status.ShouldBe(OrderStatus.PendingReview);
        order.MaterialStatus.ShouldBe(MaterialStatus.NotDefined);
        order.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        order.SampleRequired.ShouldBeTrue();
        order.DepositGate.ShouldBe(DepositGate.BeforeProduction);
        order.DepositPercent.ShouldBe(50);
        order.Priority.ShouldBe(OrderPriority.Normal);
        order.RowVersion.ShouldBe(1);
    }

    [Fact]
    public void Create_WritesInitialHistoryRow()
    {
        // UT-03-02
        var lines = new[]
        {
            new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 1000m, "sheet", 12.50m),
        };

        var result = Order.Create(
            orderNo: "TZ-2026-00002",
            clientId: ClientId,
            title: "Flyers",
            specifications: null,
            deadline: Deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: lines,
            actorId: ActorId,
            createdAt: CreatedAt);

        result.IsSuccess.ShouldBeTrue();
        var order = result.Value;
        order.History.Count.ShouldBe(1);
        var entry = order.History[0];
        entry.FromStatus.ShouldBeNull();
        entry.ToStatus.ShouldBe(OrderStatus.PendingReview);
        entry.Action.ShouldBe("create");
        entry.UserId.ShouldBe(ActorId);
        entry.At.ShouldBe(CreatedAt);
    }

    [Fact]
    public void Category_DerivedFromLines()
    {
        // UT-03-25
        var printLine = new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 1500m);
        var garmentLine = new OrderLineInput(
            OrderLineKind.Garment,
            "T-shirt",
            100m,
            "pcs",
            350m,
            new Dictionary<string, decimal> { ["S"] = 50m, ["M"] = 50m });
        var serviceLine = new OrderLineInput(OrderLineKind.Service, "Design fee", 1m, "job", 2000m);

        var printOnly = Order.Create(
            "TZ-2026-00003", ClientId, "Print", null, Deadline, PaymentTerms.OnDelivery,
            [printLine], ActorId, CreatedAt);
        var garmentOnly = Order.Create(
            "TZ-2026-00004", ClientId, "Garment", null, Deadline, PaymentTerms.OnDelivery,
            [garmentLine], ActorId, CreatedAt);
        var printAndGarment = Order.Create(
            "TZ-2026-00005", ClientId, "Mixed", null, Deadline, PaymentTerms.OnDelivery,
            [printLine, garmentLine], ActorId, CreatedAt);
        var printGarmentService = Order.Create(
            "TZ-2026-00006", ClientId, "Mixed+Service", null, Deadline, PaymentTerms.OnDelivery,
            [printLine, garmentLine, serviceLine], ActorId, CreatedAt);

        printOnly.IsSuccess.ShouldBeTrue();
        printOnly.Value.Category.ShouldBe(OrderCategory.Printing);

        garmentOnly.IsSuccess.ShouldBeTrue();
        garmentOnly.Value.Category.ShouldBe(OrderCategory.Garment);

        printAndGarment.IsSuccess.ShouldBeTrue();
        printAndGarment.Value.Category.ShouldBe(OrderCategory.Mixed);

        printGarmentService.IsSuccess.ShouldBeTrue();
        printGarmentService.Value.Category.ShouldBe(OrderCategory.Mixed);
    }
}
