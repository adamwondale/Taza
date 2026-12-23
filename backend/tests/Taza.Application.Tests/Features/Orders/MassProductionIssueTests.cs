using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P08")]
public sealed class MassProductionIssueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    private static Order CreateSampleApprovedOrder(
        Guid actorId,
        OrderLineInput line,
        MaterialStatus materialStatus,
        bool sampleRequired = true)
    {
        var order = Order.Create(
            "TZ-2026-00081",
            Guid.CreateVersion7(),
            "Mass Production Order",
            new OrderSpecifications("Standard"),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [line],
            actorId,
            Now,
            priority: OrderPriority.Normal,
            depositPercent: 0,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: false,
            discount: 0m).Value;

        order.SetMaterialStatus(materialStatus);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(1), DesignerId: actorId)).IsSuccess.ShouldBeTrue();
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, actorId, Now.AddMinutes(2), FileIds: [Guid.CreateVersion7()])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(3), ShareChannel: ShareChannel.Telegram)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(4), Decision: ClientDecision.Approved, ClientContact: "Ato Abebe")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, actorId, Now.AddMinutes(5), Reason: "No sample needed")).IsSuccess.ShouldBeTrue();

        order.Status.ShouldBe(OrderStatus.SampleApproved);
        return order;
    }

    [Fact]
    public async Task Authorize_ConvertsReservationsToIssue()
    {
        // UT-08-07 (AT-06)
        var timeProvider = new FakeTimeProvider(Now);
        var sm = TestCurrentUser.For(Role.SecondManager);
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var ticketRepo = new FakeTicketRepository();
        var fileRepo = new FakeFileRepository();
        var uow = new FakeUnitOfWork();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var paper = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4", "Paper", "sheets", 100m).Value;
        stockRepo.Items.Add(paper);
        paper.SetReorderLevel(store2F.Id, 100m);
        var itemLoc = paper.Locations.First(l => l.LocationId == store2F.Id);
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, 1200m, Now, ApprovedBy: sm.UserId));
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.Reserve, 1000m, Now, ApprovedBy: sm.UserId));

        var order = CreateSampleApprovedOrder(
            sm.UserId!.Value,
            new OrderLineInput(OrderLineKind.Print, "Flyer A4", 1000m, "pcs", 5m),
            MaterialStatus.Ready);
        orderRepo.Orders.Add(order);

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
        req.ApplyReservedQty(1000m);
        materialRepo.Requirements.Add(req);

        var handler = new AuthorizeMassProductionHandler(
            sm,
            orderRepo,
            fileRepo,
            ticketRepo,
            materialRepo,
            stockRepo,
            allocator,
            new DefaultDepositPolicy(),
            new FakeBillingRepository(orderRepo),
            uow,
            timeProvider);

        var result = await handler.HandleAsync(new AuthorizeMassProductionCommand(order.Id));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(OrderStatus.MassProductionActive);
        itemLoc.OnHand.ShouldBe(200m);
        itemLoc.Reserved.ShouldBe(0m);
        stockRepo.Movements.Count.ShouldBe(1);
        stockRepo.Movements[0].Type.ShouldBe(StockMovementType.Issue);
        stockRepo.Movements[0].Quantity.ShouldBe(-1000m);
        stockRepo.Movements[0].OrderId.ShouldBe(order.Id);
        req.IssuedQty.ShouldBe(1000m);
        req.ReservedQty.ShouldBe(0m);
        ticketRepo.Tickets.Count.ShouldBe(1);
        ticketRepo.Tickets[0].Type.ShouldBe(ProductionTicketType.Mass);
        ticketRepo.Tickets[0].TargetQty.ShouldBe(1000m);
        ticketRepo.Tickets[0].Floor.ShouldBe(2);
        uow.SaveCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Authorize_ClientMaterialOrder_PostsNoMovements()
    {
        // UT-08-08 (AT-07)
        var timeProvider = new FakeTimeProvider(Now);
        var sm = TestCurrentUser.For(Role.SecondManager);
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var ticketRepo = new FakeTicketRepository();
        var fileRepo = new FakeFileRepository();
        var uow = new FakeUnitOfWork();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var order = CreateSampleApprovedOrder(
            sm.UserId!.Value,
            new OrderLineInput(
                OrderLineKind.Garment,
                "T-shirt Print",
                100m,
                "pcs",
                120m,
                new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
            MaterialStatus.External);
        orderRepo.Orders.Add(order);

        var clientReq = MaterialRequirement.Create(
            order.Id,
            order.Lines[0].Id,
            itemId: null,
            locationId: null,
            "Client supplied cotton t-shirts",
            100m,
            "pcs",
            MaterialSource.Client,
            MaterialStage.Production).Value;
        materialRepo.Requirements.Add(clientReq);

        var handler = new AuthorizeMassProductionHandler(
            sm,
            orderRepo,
            fileRepo,
            ticketRepo,
            materialRepo,
            stockRepo,
            allocator,
            new DefaultDepositPolicy(),
            new FakeBillingRepository(orderRepo),
            uow,
            timeProvider);

        var result = await handler.HandleAsync(new AuthorizeMassProductionCommand(order.Id));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(OrderStatus.MassProductionActive);
        stockRepo.Movements.ShouldBeEmpty();
        ticketRepo.Tickets.Count.ShouldBe(1);
        ticketRepo.Tickets[0].Type.ShouldBe(ProductionTicketType.Mass);
        ticketRepo.Tickets[0].Floor.ShouldBe(6);
        uow.SaveCalls.ShouldBe(1);
    }

    [Fact]
    public async Task Authorize_IssueFails_StatusUnchanged()
    {
        // UT-08-18
        var timeProvider = new FakeTimeProvider(Now);
        var sm = TestCurrentUser.For(Role.SecondManager);
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var ticketRepo = new FakeTicketRepository();
        var fileRepo = new FakeFileRepository();
        var uow = new RollbackFakeUnitOfWork();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var paper = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "ወረቀት A4", "Paper", "sheets", 100m).Value;
        stockRepo.Items.Add(paper);
        paper.SetReorderLevel(store2F.Id, 100m);
        var itemLoc = paper.Locations.First(l => l.LocationId == store2F.Id);
        // Intentionally leave on-hand BELOW reserved requirement so StockLedger.Post(Issue) fails.
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, 500m, Now, ApprovedBy: sm.UserId));
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.Reserve, 500m, Now, ApprovedBy: sm.UserId));

        var order = CreateSampleApprovedOrder(
            sm.UserId!.Value,
            new OrderLineInput(OrderLineKind.Print, "Flyer A4", 1000m, "pcs", 5m),
            MaterialStatus.Ready);
        orderRepo.Orders.Add(order);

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
        req.ApplyReservedQty(1000m);
        materialRepo.Requirements.Add(req);

        // Snapshot persisted status before transaction
        var persistedStatus = order.Status;
        uow.OnRollback = () => persistedStatus = OrderStatus.SampleApproved;

        var handler = new AuthorizeMassProductionHandler(
            sm,
            orderRepo,
            fileRepo,
            ticketRepo,
            materialRepo,
            stockRepo,
            allocator,
            new DefaultDepositPolicy(),
            new FakeBillingRepository(orderRepo),
            uow,
            timeProvider);

        var result = await handler.HandleAsync(new AuthorizeMassProductionCommand(order.Id));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("STOCK_NEGATIVE_NOT_ALLOWED");
        uow.SaveCalls.ShouldBe(0);
        uow.RollbackCalls.ShouldBe(1);
        persistedStatus.ShouldBe(OrderStatus.SampleApproved);
        ticketRepo.Tickets.ShouldBeEmpty();
        stockRepo.Movements.ShouldBeEmpty();
    }
}
