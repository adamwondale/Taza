using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Domain.Tests.Tickets;

public sealed class TicketStatusTests
{
    private static readonly Guid OrderId = Guid.Parse("77777777-7777-7777-7777-777777777771");
    private static readonly Guid OrderLineId = Guid.Parse("77777777-7777-7777-7777-777777777772");
    private static readonly Guid PhotoId = Guid.Parse("77777777-7777-7777-7777-777777777773");
    private static readonly Guid PrintOpId = Guid.Parse("77777777-7777-7777-7777-777777777774");
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [Trait("Phase", "P07")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Pause_WithoutReason_Fails(string? reason)
    {
        // UT-07-15
        var ticket = ProductionTicket.CreateSample(OrderId, OrderLineId, floor: 2, at: Now).Value;

        var result = ticket.ChangeStatus(ProductionTicketStatus.Paused, reason, Now.AddMinutes(5));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("ORDER_REASON_REQUIRED");
        ticket.Status.ShouldBe(ProductionTicketStatus.Queued);
    }

    [Fact]
    [Trait("Phase", "P07")]
    public void PauseAndResume_ClearsPauseReason_AndReadyLocksTicket()
    {
        var ticket = ProductionTicket.CreateSample(OrderId, OrderLineId, floor: 2, at: Now).Value;
        ticket.Assign([PrintOpId], Now.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        ticket.EnsureCanWork(Role.PrintOperator, PrintOpId, 2).IsSuccess.ShouldBeTrue();
        ticket.EnsureCanWork(Role.GarmentLead, PrintOpId, 6).IsSuccess.ShouldBeFalse();

        ticket.ChangeStatus(ProductionTicketStatus.Paused, "Machine breakdown", Now.AddMinutes(2))
            .IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.Paused);
        ticket.PauseReason.ShouldBe("Machine breakdown");

        ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, Now.AddMinutes(10))
            .IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.InProgress);
        ticket.PauseReason.ShouldBeNull();

        ticket.MarkReady(Now.AddMinutes(12)).Error!.Code.ShouldBe("ORDER_SAMPLE_PHOTO_REQUIRED");
        ticket.AddPhotos([PhotoId], Now.AddMinutes(13)).IsSuccess.ShouldBeTrue();
        ticket.MarkReady(Now.AddMinutes(14)).IsSuccess.ShouldBeTrue();
        ticket.Status.ShouldBe(ProductionTicketStatus.Ready);
        ticket.ReadyAt.ShouldBe(Now.AddMinutes(14));

        ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, Now.AddMinutes(15))
            .Error!.Code.ShouldBe("ORDER_INVALID_TRANSITION");
    }
}
