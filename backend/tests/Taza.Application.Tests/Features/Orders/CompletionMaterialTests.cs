using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Tickets;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P08")]
public sealed class CompletionMaterialTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    private static (Order Order, ProductionTicket Ticket, MaterialRequirement Requirement, ItemLocation ItemLoc) SetupActiveOrder(
        FakeOrderRepository orderRepo,
        FakeMaterialRepository materialRepo,
        FakeStockRepository stockRepo,
        FakeTicketRepository ticketRepo,
        Guid actorId,
        decimal onHandAfterAuthorize,
        decimal initialIssued)
    {
        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var paper = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4", "Paper", "sheets", 50m).Value;
        stockRepo.Items.Add(paper);
        paper.SetReorderLevel(store2F.Id, 50m);
        var itemLoc = paper.Locations.First(l => l.LocationId == store2F.Id);
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, onHandAfterAuthorize, Now, ApprovedBy: actorId));

        var order = Order.Create(
            "TZ-2026-00082",
            Guid.CreateVersion7(),
            "Completion Test Order",
            new OrderSpecifications("Standard"),
            Today.AddDays(5),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Flyer A4", 1000m, "pcs", 5m)],
            actorId,
            Now,
            priority: OrderPriority.Normal,
            depositPercent: 0,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: false,
            discount: 0m).Value;
        order.SetMaterialStatus(MaterialStatus.Ready);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(1), DesignerId: actorId)).IsSuccess.ShouldBeTrue();
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, actorId, Now.AddMinutes(2), FileIds: [Guid.CreateVersion7()])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(3), ShareChannel: ShareChannel.Telegram)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(4), Decision: ClientDecision.Approved, ClientContact: "Ato Abebe")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(5), Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
        order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(6))).IsSuccess.ShouldBeTrue();
        orderRepo.Orders.Add(order);

        var ticket = ProductionTicket.CreateMass(order.Id, order.Lines[0].Id, 2, 1000m, Now.AddMinutes(8)).Value;
        ticketRepo.Tickets.Add(ticket);

        var req = MaterialRequirement.Create(
            order.Id,
            order.Lines[0].Id,
            paper.Id,
            store2F.Id,
            "A4 Paper 80gsm",
            1000m,
            "sheets",
            MaterialSource.Taza,
            MaterialStage.Production).Value;
        req.ApplyIssuedQty(initialIssued, 0m);
        materialRepo.Requirements.Add(req);

        return (order, ticket, req, itemLoc);
    }

    [Fact]
    public async Task Complete_WithExtraAndReturn_PostsIssueAndReturn()
    {
        // UT-08-15
        var timeProvider = new FakeTimeProvider(Now);
        var printLead = new TestCurrentUser
        {
            Role = Role.PrintLead,
            UserName = "printlead",
            Floor = 2,
            Permissions = Taza.Application.Common.Auth.PermissionMatrix.For(Role.PrintLead),
        };
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var ticketRepo = new FakeTicketRepository();
        var fileRepo = new FakeFileRepository();
        var uow = new FakeUnitOfWork();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var (order, ticket, req, itemLoc) = SetupActiveOrder(
            orderRepo,
            materialRepo,
            stockRepo,
            ticketRepo,
            printLead.UserId!.Value,
            onHandAfterAuthorize: 200m,
            initialIssued: 1000m);

        var output = ProductionOutput.Create(ticket.Id, Today, 1000m, 0m, printLead.UserId.Value, Now).Value;
        await ticketRepo.AddOutputAsync(output);

        var handler = new ReportProductionCompleteHandler(
            printLead,
            ticketRepo,
            orderRepo,
            fileRepo,
            materialRepo,
            allocator,
            notificationRepo,
            uow,
            timeProvider);

        var result = await handler.HandleAsync(new ReportProductionCompleteCommand(
            TicketId: ticket.Id,
            OrderId: order.Id,
            ExtraIssued: [new MaterialAdjustmentInput(req.Id, 20m, "Extra spoilage")],
            Returned: [new MaterialAdjustmentInput(req.Id, 50m, "Leftover sheets")]));

        result.IsSuccess.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        ticket.Status.ShouldBe(ProductionTicketStatus.Completed);

        itemLoc.OnHand.ShouldBe(230m);
        req.IssuedQty.ShouldBe(1020m);
        req.ReturnedQty.ShouldBe(50m);

        stockRepo.Movements.Count.ShouldBe(2);
        stockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Issue && m.Quantity == -20m && m.OrderId == order.Id);
        stockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Return && m.Quantity == 50m && m.OrderId == order.Id);
    }

    [Fact]
    public async Task Usage_NetUsedIsIssuedMinusReturned()
    {
        // UT-08-16
        var viewer = TestCurrentUser.For(Role.SecondManager);
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var ticketRepo = new FakeTicketRepository();

        var (_, _, req, _) = SetupActiveOrder(
            orderRepo,
            materialRepo,
            stockRepo,
            ticketRepo,
            viewer.UserId!.Value,
            onHandAfterAuthorize: 200m,
            initialIssued: 1020m);
        req.ApplyReturnedQty(50m);

        var handler = new GetOrderMaterialUsageHandler(viewer, orderRepo, materialRepo, stockRepo);

        var result = await handler.HandleAsync(new GetOrderMaterialUsageQuery(req.OrderId));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lines.Count.ShouldBe(1);
        result.Value.Lines[0].PlannedQty.ShouldBe(1000m);
        result.Value.Lines[0].IssuedQty.ShouldBe(1020m);
        result.Value.Lines[0].ReturnedQty.ShouldBe(50m);
        result.Value.Lines[0].NetUsedQty.ShouldBe(970m);
    }
}
