using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed partial class OrderStateMachineTests
{
    private static readonly Guid DeliveryPhotoId = Guid.Parse("01950000-0000-7000-8000-000000000901");

    private static Order CreateReadyForDeliveryOrder(
        PaymentStatus paymentStatus = PaymentStatus.Paid,
        IReadOnlyList<OrderLineInput>? lines = null)
    {
        var orderLines = lines ?? [new OrderLineInput(OrderLineKind.Print, "Flyer", 1000m, "pcs", 2m)];
        var order = CreateMassProductionActiveOrder(lines: orderLines);

        var productionLines = order.Lines
            .Where(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment)
            .ToList();

        for (var i = 0; i < productionLines.Count; i++)
        {
            var line = productionLines[i];
            var floor = line.Kind == OrderLineKind.Print ? 2 : 6;
            var role = line.Kind == OrderLineKind.Print ? Role.PrintLead : Role.GarmentLead;
            var actorId = line.Kind == OrderLineKind.Print ? PrintLeadId : GarmentLeadId;

            order.Apply(
                "report-production-complete",
                new OrderActionContext(
                    role,
                    actorId,
                    ActionAt.AddHours(2).AddMinutes(i * 10),
                    TicketFloor: floor,
                    TicketGoodQty: line.Quantity,
                    TicketTargetQty: line.Quantity,
                    AllMassTicketsCompleted: i == productionLines.Count - 1))
                .IsSuccess.ShouldBeTrue();
        }

        order.SetPaymentStatus(PaymentStatus.Paid);
        order.Apply(
            "auto-ready-for-delivery",
            new OrderActionContext(Role.SecondManager, SecondManagerId, ActionAt.AddHours(3)))
            .IsSuccess.ShouldBeTrue();

        if (paymentStatus != PaymentStatus.Paid)
        {
            order.SetPaymentStatus(paymentStatus);
        }

        return order;
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_FullQuantity_ClosesOrder()
    {
        // UT-10-01
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        var result = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 1000m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001",
                DeliveredAt: ActionAt.AddHours(4),
                DeliveryPhotoId: DeliveryPhotoId,
                Notes: "Signed delivery note"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DeliveredAndClosed);
        order.Deliveries.Count.ShouldBe(1);
        var delivery = order.Deliveries[0];
        delivery.ReceiverName.ShouldBe("Ato Kebede");
        delivery.ReceiverPhone.ShouldBe("+251911000001");
        delivery.PhotoId.ShouldBe(DeliveryPhotoId);
        delivery.Notes.ShouldBe("Signed delivery note");
        delivery.RecordedByUserId.ShouldBe(FirstManagerId);
        delivery.Lines.Count.ShouldBe(1);
        delivery.Lines[0].OrderLineId.ShouldBe(line.Id);
        delivery.Lines[0].Quantity.ShouldBe(1000m);
        order.GetDeliveredQtyForLine(line.Id).ShouldBe(1000m);
        order.AreAllProductionLinesFullyDelivered().ShouldBeTrue();
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_Partial_StaysReadyForDelivery()
    {
        // UT-10-02
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        var result = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 600m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.GetDeliveredQtyForLine(line.Id).ShouldBe(600m);
        order.AreAllProductionLinesFullyDelivered().ShouldBeFalse();
        order.Deliveries.Count.ShouldBe(1);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_SecondPartialCompletes_Closes()
    {
        // UT-10-03
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 600m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"))
            .IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);

        var secondResult = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddHours(5),
                DeliveryLines: [new DeliveryLineInput(line.Id, 400m)],
                ReceiverName: "W/ro Almaz",
                ReceiverPhone: "+251911000002"));

        secondResult.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DeliveredAndClosed);
        order.Deliveries.Count.ShouldBe(2);
        order.GetDeliveredQtyForLine(line.Id).ShouldBe(1000m);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_WithoutReceiver_ReturnsDetailsRequired()
    {
        // UT-10-04
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        var missingName = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 1000m)],
                ReceiverName: "   ",
                ReceiverPhone: "+251911000001"));

        missingName.IsSuccess.ShouldBeFalse();
        missingName.Error!.Code.ShouldBe("ORDER_DELIVERY_DETAILS_REQUIRED");

        var missingPhone = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 1000m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: ""));

        missingPhone.IsSuccess.ShouldBeFalse();
        missingPhone.Error!.Code.ShouldBe("ORDER_DELIVERY_DETAILS_REQUIRED");
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.Deliveries.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_UnpaidNoCredit_ReturnsDeliveryNotAllowed()
    {
        // UT-10-05
        var order = CreateReadyForDeliveryOrder(paymentStatus: PaymentStatus.Unpaid);
        var line = order.Lines[0];

        var result = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 1000m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("ORDER_DELIVERY_NOT_ALLOWED");
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.Deliveries.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void CloseEarly_BySecondManagerWithReason_Closes()
    {
        // UT-10-06
        var order = CreateReadyForDeliveryOrder();

        var fmResult = order.Apply(
            "close-order",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                Reason: "Client accepted partial"));

        fmResult.IsSuccess.ShouldBeFalse();
        fmResult.Error!.Code.ShouldBe("AUTH_FORBIDDEN");

        var blankReason = order.Apply(
            "close-order",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddHours(4),
                Reason: "  "));

        blankReason.IsSuccess.ShouldBeFalse();
        blankReason.Error!.Code.ShouldBe("ORDER_REASON_REQUIRED");

        var smResult = order.Apply(
            "close-order",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddHours(4),
                Reason: "Client accepted 600"));

        smResult.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DeliveredAndClosed);
        order.History[^1].Note.ShouldBe("Client accepted 600");
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void CancelDelivered_ReturnsInvalidTransition()
    {
        // UT-10-11
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 1000m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"))
            .IsSuccess.ShouldBeTrue();

        var cancelResult = order.Apply(
            "cancel",
            new OrderActionContext(
                Role.SecondManager,
                SecondManagerId,
                ActionAt.AddHours(5),
                Reason: "Too late"));

        cancelResult.IsSuccess.ShouldBeFalse();
        cancelResult.Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        order.Status.ShouldBe(OrderStatus.DeliveredAndClosed);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_MixedOrder_ClosesOnlyWhenEveryLineDelivered()
    {
        // UT-10-12
        var order = CreateReadyForDeliveryOrder(
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    50m,
                    SizeBreakdown: new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
                new OrderLineInput(OrderLineKind.Service, "Delivery fee", 1m, "job", 200m),
            ]);

        var bannerLine = order.Lines.Single(l => l.Kind == OrderLineKind.Print);
        var tshirtLine = order.Lines.Single(l => l.Kind == OrderLineKind.Garment);

        var firstDelivery = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(bannerLine.Id, 2m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        firstDelivery.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.GetDeliveredQtyForLine(bannerLine.Id).ShouldBe(2m);
        order.GetDeliveredQtyForLine(tshirtLine.Id).ShouldBe(0m);

        var secondDelivery = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(5),
                DeliveryLines: [new DeliveryLineInput(tshirtLine.Id, 100m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        secondDelivery.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.DeliveredAndClosed);
        order.AreAllProductionLinesFullyDelivered().ShouldBeTrue();
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_QtyAboveUndelivered_Fails()
    {
        // UT-10-13
        var order = CreateReadyForDeliveryOrder();
        var line = order.Lines[0];

        order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(line.Id, 600m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"))
            .IsSuccess.ShouldBeTrue();

        var overDelivery = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(5),
                DeliveryLines: [new DeliveryLineInput(line.Id, 500m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        overDelivery.IsSuccess.ShouldBeFalse();
        overDelivery.Error!.Code.ShouldBe("VALIDATION_FAILED");
        order.GetDeliveredQtyForLine(line.Id).ShouldBe(600m);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
    }

    [Fact]
    [Trait("Phase", "P10")]
    public void RecordDelivery_ServiceLine_Fails()
    {
        // UT-10-14
        var order = CreateReadyForDeliveryOrder(
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(OrderLineKind.Service, "Design fee", 1m, "job", 500m),
            ]);

        var serviceLine = order.Lines.Single(l => l.Kind == OrderLineKind.Service);

        var result = order.Apply(
            "record-delivery",
            new OrderActionContext(
                Role.FirstManager,
                FirstManagerId,
                ActionAt.AddHours(4),
                DeliveryLines: [new DeliveryLineInput(serviceLine.Id, 1m)],
                ReceiverName: "Ato Kebede",
                ReceiverPhone: "+251911000001"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
        order.Deliveries.ShouldBeEmpty();
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
    }
}
