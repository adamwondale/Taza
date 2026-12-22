using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Orders;

public sealed class ProductionOutputTests
{
    private static readonly Guid OrderId = Guid.Parse("77777777-7777-7777-7777-777777777701");
    private static readonly Guid OrderLineId = Guid.Parse("77777777-7777-7777-7777-777777777702");
    private static readonly Guid TicketId = Guid.Parse("77777777-7777-7777-7777-777777777703");
    private static readonly Guid UserId = Guid.Parse("77777777-7777-7777-7777-777777777704");
    private static readonly Guid ItemId = Guid.Parse("77777777-7777-7777-7777-777777777705");
    private static readonly Guid LocationId = Guid.Parse("77777777-7777-7777-7777-777777777706");
    private static readonly Guid PhotoId = Guid.Parse("77777777-7777-7777-7777-777777777707");
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Fact]
    [Trait("Phase", "P08")]
    public void Outputs_AccumulateGoodQuantity()
    {
        // UT-08-09
        var first = ProductionOutput.Create(TicketId, Today, 300m, 5m, UserId, Now);
        var second = ProductionOutput.Create(TicketId, Today, 200m, 2m, UserId, Now.AddMinutes(30));

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();

        var progress = ProductionOutput.ComputeProgress([first.Value, second.Value], sizeBreakdown: null);

        progress.TotalGoodQty.ShouldBe(500m);
        progress.TotalWasteQty.ShouldBe(7m);
        progress.Sizes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(-10, -5)]
    [Trait("Phase", "P08")]
    public void Output_NegativeQuantity_Fails(int goodQty, int wasteQty)
    {
        // UT-08-10
        var result = ProductionOutput.Create(TicketId, Today, goodQty, wasteQty, UserId, Now);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void GarmentOutput_PerSizeProgress()
    {
        // UT-08-11
        var sizeBreakdown = new Dictionary<string, decimal>
        {
            ["S"] = 40m,
            ["M"] = 60m,
        };
        var smallOutput = ProductionOutput.Create(TicketId, Today, 40m, 0m, UserId, Now, size: " S ");
        var mediumOutput = ProductionOutput.Create(TicketId, Today, 30m, 2m, UserId, Now.AddMinutes(15), size: "M");

        smallOutput.IsSuccess.ShouldBeTrue();
        mediumOutput.IsSuccess.ShouldBeTrue();
        smallOutput.Value.Size.ShouldBe("S");

        var progress = ProductionOutput.ComputeProgress([smallOutput.Value, mediumOutput.Value], sizeBreakdown);

        progress.TotalGoodQty.ShouldBe(70m);
        progress.TotalWasteQty.ShouldBe(2m);
        progress.Sizes.Count.ShouldBe(2);

        var s = progress.Sizes.Single(p => p.Size == "S");
        s.TargetQty.ShouldBe(40m);
        s.GoodQty.ShouldBe(40m);
        s.WasteQty.ShouldBe(0m);
        s.IsComplete.ShouldBeTrue();

        var m = progress.Sizes.Single(p => p.Size == "M");
        m.TargetQty.ShouldBe(60m);
        m.GoodQty.ShouldBe(30m);
        m.WasteQty.ShouldBe(2m);
        m.IsComplete.ShouldBeFalse();
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void ProductionTicket_CreateMass_AndMarkComplete_GuardsTerminalState()
    {
        var ticketResult = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 500m, Now, notes: "Print batch");
        ticketResult.IsSuccess.ShouldBeTrue();

        var ticket = ticketResult.Value;
        ticket.Type.ShouldBe(ProductionTicketType.Mass);
        ticket.Floor.ShouldBe(2);
        ticket.TargetQty.ShouldBe(500m);
        ticket.Status.ShouldBe(ProductionTicketStatus.Queued);
        ticket.Revision.ShouldBe(0);
        ticket.RowVersion.ShouldBe(1);
        ticket.Notes.ShouldBe("Print batch");

        ticket.MarkComplete(Now.AddHours(1)).IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.Completed);
        ticket.ReadyAt.ShouldBe(Now.AddHours(1));
        ticket.RowVersion.ShouldBe(2);

        ticket.MarkComplete(Now.AddHours(2)).Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        ticket.Assign([UserId], Now.AddHours(2)).Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, Now.AddHours(2)).Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        ticket.AddPhotos([PhotoId], Now.AddHours(2)).Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
        ticket.MarkReady(Now.AddHours(2)).Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void ProductionTicket_EnsureCanComplete_EnforcesFloorAndRole()
    {
        var printTicket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 2, targetQty: 100m, Now).Value;
        var garmentTicket = ProductionTicket.CreateMass(OrderId, OrderLineId, floor: 6, targetQty: 100m, Now).Value;

        printTicket.EnsureCanComplete(Role.SecondManager, null).IsSuccess.ShouldBeTrue();
        printTicket.EnsureCanComplete(Role.PrintLead, 2).IsSuccess.ShouldBeTrue();
        printTicket.EnsureCanComplete(Role.GarmentLead, 6).Error!.Code.ShouldBe("AUTH_FORBIDDEN");
        printTicket.EnsureCanComplete(Role.PrintOperator, 2).Error!.Code.ShouldBe("AUTH_FORBIDDEN");

        garmentTicket.EnsureCanComplete(Role.SecondManager, null).IsSuccess.ShouldBeTrue();
        garmentTicket.EnsureCanComplete(Role.GarmentLead, 6).IsSuccess.ShouldBeTrue();
        garmentTicket.EnsureCanComplete(Role.PrintLead, 2).Error!.Code.ShouldBe("AUTH_FORBIDDEN");
        garmentTicket.EnsureCanComplete(Role.GarmentOperator, 6).Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }

    [Fact]
    [Trait("Phase", "P08")]
    public void MaterialRequirement_ApplyReturnedQty_RejectsNegative()
    {
        var requirement = MaterialRequirement.Create(
            OrderId,
            OrderLineId,
            ItemId,
            LocationId,
            "PAPER-A4-80",
            1000m,
            "sheets",
            MaterialSource.Taza,
            MaterialStage.Production).Value;

        requirement.ApplyReturnedQty(-5m).Error!.Code.ShouldBe("STOCK_NEGATIVE_NOT_ALLOWED");
        requirement.ApplyReturnedQty(50m).IsSuccess.ShouldBeTrue();
        requirement.ReturnedQty.ShouldBe(50m);
    }
}
