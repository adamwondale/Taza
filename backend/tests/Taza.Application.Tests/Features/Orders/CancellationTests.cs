using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P10")]
public sealed class CancellationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task CancelDuringMassProduction_ClosesTicketsAndKeepsIssuedStock()
    {
        // UT-10-09
        var sm = TestCurrentUser.For(Role.SecondManager);
        var smId = sm.UserId!.Value;
        var clock = new FakeTimeProvider(Now);

        var orderRepo = new FakeOrderRepository();
        var fileRepo = new FakeFileRepository();
        var ticketRepo = new FakeTicketRepository();
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var billingRepo = new FakeBillingRepository(orderRepo);
        var uow = new FakeUnitOfWork();

        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var paper = Item.Create("PAPER-CANCEL-1", "A4 Paper", "A4 ወረቀት", "Paper", "sheet", 2.5m).Value;
        stockRepo.Items.Add(paper);
        paper.SetReorderLevel(store2F.Id, 100m);
        var itemLocation = paper.Locations.First(l => l.LocationId == store2F.Id);
        StockLedger.Post(itemLocation, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, 1000m, Now, ApprovedBy: smId));

        var order = Order.Create(
            "TZ-2026-00201",
            Guid.CreateVersion7(),
            "Mass Production Cancel Test",
            new OrderSpecifications(),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Flyers", 500m, "sheet", 10m)],
            smId,
            Now).Value;
        SetStatus(order, OrderStatus.MassProductionActive);
        orderRepo.Orders.Add(order);

        var issueResult = StockLedger.Post(
            itemLocation,
            new StockPostRequest(paper.Code, store2F.Code, StockMovementType.Issue, 400m, Now, OrderId: order.Id, ApprovedBy: smId));
        issueResult.IsSuccess.ShouldBeTrue();
        stockRepo.Movements.Add(issueResult.Value.Movement);

        var onHandBeforeCancel = stockRepo.GetBalance(paper.Id, store2F.Id).OnHand;

        var openTicket = ProductionTicket.CreateMass(
            order.Id,
            order.Lines[0].Id,
            2,
            500m,
            Now).Value;
        openTicket.ChangeStatus(ProductionTicketStatus.InProgress, null, Now).IsSuccess.ShouldBeTrue();
        ticketRepo.Tickets.Add(openTicket);

        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);
        var handler = new CancelOrderHandler(
            sm,
            orderRepo,
            fileRepo,
            ticketRepo,
            new DefaultDepositPolicy(),
            billingRepo,
            allocator,
            uow,
            clock);

        var result = await handler.HandleAsync(new CancelOrderCommand(order.Id, "Client stopped project"));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(OrderStatus.Cancelled);
        openTicket.Status.ShouldBe(ProductionTicketStatus.Closed);
        stockRepo.Movements.ShouldNotContain(m => m.Type == StockMovementType.Return);
        stockRepo.GetBalance(paper.Id, store2F.Id).OnHand.ShouldBe(onHandBeforeCancel);
    }

    [Fact]
    public async Task CancelWithReservations_ReleasesAll()
    {
        // UT-10-10
        var sm = TestCurrentUser.For(Role.SecondManager);
        var smId = sm.UserId!.Value;
        var clock = new FakeTimeProvider(Now);

        var orderRepo = new FakeOrderRepository();
        var fileRepo = new FakeFileRepository();
        var ticketRepo = new FakeTicketRepository();
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var billingRepo = new FakeBillingRepository(orderRepo);
        var uow = new FakeUnitOfWork();

        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var paper = Item.Create("PAPER-RES-1", "A4 Paper", "A4 ወረቀት", "Paper", "sheet", 2.5m).Value;
        stockRepo.Items.Add(paper);
        paper.SetReorderLevel(store2F.Id, 100m);
        var itemLocation = paper.Locations.First(l => l.LocationId == store2F.Id);
        StockLedger.Post(itemLocation, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, 1200m, Now, ApprovedBy: smId));

        var order = Order.Create(
            "TZ-2026-00202",
            Guid.CreateVersion7(),
            "Reservation Cancel Test",
            new OrderSpecifications(),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Flyers", 1000m, "sheet", 10m)],
            smId,
            Now).Value;
        SetStatus(order, OrderStatus.SampleApproved);
        orderRepo.Orders.Add(order);

        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);
        var replaceHandler = new ReplaceOrderMaterialsHandler(sm, orderRepo, stockRepo, allocator, uow, clock);
        var replaceResult = await replaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [new MaterialLineInput(null, null, paper.Id, paper.NameEn, 1000m, paper.Unit, MaterialSource.Taza, MaterialStage.Production)]));
        replaceResult.IsSuccess.ShouldBeTrue();
        stockRepo.GetBalance(paper.Id, store2F.Id).Reserved.ShouldBe(1000m);

        var cancelHandler = new CancelOrderHandler(
            sm,
            orderRepo,
            fileRepo,
            ticketRepo,
            new DefaultDepositPolicy(),
            billingRepo,
            allocator,
            uow,
            clock);

        var cancelResult = await cancelHandler.HandleAsync(new CancelOrderCommand(order.Id, "AT-13 cancel"));

        cancelResult.IsSuccess.ShouldBeTrue();
        cancelResult.Value.Status.ShouldBe(OrderStatus.Cancelled);
        stockRepo.GetBalance(paper.Id, store2F.Id).Reserved.ShouldBe(0m);
        stockRepo.GetBalance(paper.Id, store2F.Id).Available.ShouldBe(1200m);
        stockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Release && m.Quantity == -1000m && m.OrderId == order.Id);
    }

    private static void SetStatus(Order order, OrderStatus status) =>
        typeof(Order).GetProperty(nameof(Order.Status))!.SetValue(order, status);
}
