using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Tickets;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Tickets;

[Trait("Phase", "P07")]
public sealed class TicketQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task FloorRole_SeesOnlyOwnFloorTickets()
    {
        // UT-07-14
        var clientId = Guid.CreateVersion7();
        var orders = new FakeOrderRepository();
        orders.ClientNames[clientId] = "Abebe Corp";

        var mixedOrder = Order.Create(
            "TZ-2026-00010",
            clientId,
            "Mixed Banner and T-shirt",
            new OrderSpecifications("Specs"),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 100m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    250m,
                    new Dictionary<string, decimal> { ["M"] = 50m, ["L"] = 50m }),
            ],
            Guid.CreateVersion7(),
            Now,
            priority: OrderPriority.Normal,
            depositPercent: 0,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: true,
            discount: 0m).Value;
        orders.Orders.Add(mixedOrder);

        var printTicket = ProductionTicket.CreateSample(mixedOrder.Id, mixedOrder.Lines[0].Id, floor: 2, Now).Value;
        var garmentTicket = ProductionTicket.CreateSample(mixedOrder.Id, mixedOrder.Lines[1].Id, floor: 6, Now).Value;

        var ticketRepo = new FakeTicketRepository();
        ticketRepo.Tickets.AddRange([printTicket, garmentTicket]);

        var files = new FakeFileRepository();
        var materials = new FakeMaterialRepository(orders);

        var printOpUser = new TestCurrentUser
        {
            Role = Role.PrintOperator,
            Floor = 2,
            UserName = "printop",
            Permissions = PermissionMatrix.For(Role.PrintOperator),
        };

        var handler = new ListTicketsHandler(printOpUser, ticketRepo, orders, files, materials);

        // Even when explicitly requesting floor 6, PrintOperator must only receive floor 2 tickets
        var result = await handler.HandleAsync(new ListTicketsQuery(Floor: 6));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(1);
        result.Value[0].Id.ShouldBe(printTicket.Id);
        result.Value[0].Floor.ShouldBe(2);
    }
}
