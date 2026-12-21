using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P06")]
public sealed class ClientReceiptTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    private static Order CreateOrderAtStatus(OrderStatus status)
    {
        var order = Order.Create(
            "TZ-2026-00600",
            Guid.CreateVersion7(),
            "Client Material Order",
            null,
            new DateOnly(2026, 12, 30),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "A4 Flyer", 50m, "sheet", 100m)],
            Guid.CreateVersion7(),
            Now).Value;

        if (status != OrderStatus.PendingReview)
        {
            typeof(Order).GetProperty(nameof(Order.Status))!.SetValue(order, status);
        }

        return order;
    }

    [Fact]
    public void Receipts_SumToNeeded_LineReceived()
    {
        // UT-06-16
        var clientLine = MaterialRequirement.Create(
            orderId: Guid.CreateVersion7(),
            orderLineId: null,
            itemId: null,
            locationId: null,
            description: "Client cotton fabric",
            quantity: 50m,
            unit: "m",
            source: MaterialSource.Client,
            stage: MaterialStage.Production).Value;

        var invalidQty = clientLine.AddReceipt(0m, Guid.CreateVersion7(), Now, "zero qty");
        invalidQty.IsSuccess.ShouldBeFalse();
        invalidQty.Error!.Code.ShouldBe("VALIDATION_FAILED");

        var firstReceipt = clientLine.AddReceipt(30m, Guid.CreateVersion7(), Now, "First batch");
        firstReceipt.IsSuccess.ShouldBeTrue();
        clientLine.ReceivedQty.ShouldBe(30m);
        clientLine.IsFullyReceived.ShouldBeFalse();
        MaterialStatusCalculator.Compute([clientLine]).ShouldBe(MaterialStatus.AwaitingClientMaterial);

        var secondReceipt = clientLine.AddReceipt(20m, Guid.CreateVersion7(), Now.AddHours(1), "Second batch");
        secondReceipt.IsSuccess.ShouldBeTrue();
        clientLine.ReceivedQty.ShouldBe(50m);
        clientLine.IsFullyReceived.ShouldBeTrue();
        clientLine.Receipts.Count.ShouldBe(2);
        MaterialStatusCalculator.Compute([clientLine]).ShouldBe(MaterialStatus.External);

        var tazaLine = MaterialRequirement.Create(
            orderId: Guid.CreateVersion7(),
            orderLineId: null,
            itemId: Guid.CreateVersion7(),
            locationId: Guid.CreateVersion7(),
            description: "Ink",
            quantity: 10m,
            unit: "L",
            source: MaterialSource.Taza,
            stage: MaterialStage.Production).Value;

        var receiptOnTaza = tazaLine.AddReceipt(5m, Guid.CreateVersion7(), Now, "wrong source");
        receiptOnTaza.IsSuccess.ShouldBeFalse();
        receiptOnTaza.Error!.Code.ShouldBe("VALIDATION_FAILED");

        var editableStatuses = new[]
        {
            OrderStatus.PendingReview,
            OrderStatus.DesignInProgress,
            OrderStatus.ProofUploaded,
            OrderStatus.AwaitingDesignApproval,
            OrderStatus.DesignApproved,
            OrderStatus.SampleInProduction,
            OrderStatus.SampleReady,
            OrderStatus.AwaitingSampleApproval,
            OrderStatus.SampleApproved,
            OrderStatus.OnHold,
        };

        foreach (var status in editableStatuses)
        {
            CreateOrderAtStatus(status).CanEditMaterials().ShouldBeTrue();
        }

        var lockedStatuses = new[]
        {
            OrderStatus.MassProductionActive,
            OrderStatus.ProductionCompleted,
            OrderStatus.ReadyForDelivery,
            OrderStatus.DeliveredAndClosed,
            OrderStatus.Cancelled,
        };

        foreach (var status in lockedStatuses)
        {
            CreateOrderAtStatus(status).CanEditMaterials().ShouldBeFalse();
        }

        var order = CreateOrderAtStatus(OrderStatus.PendingReview);
        order.MaterialStatus.ShouldBe(MaterialStatus.NotDefined);
        order.SetMaterialStatus(MaterialStatus.External);
        order.MaterialStatus.ShouldBe(MaterialStatus.External);
        order.SetMaterialStatus(MaterialStatus.External);
        order.MaterialStatus.ShouldBe(MaterialStatus.External);
    }
}
