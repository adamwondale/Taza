using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Stock;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Materials;

[Trait("Phase", "P06")]
public sealed class MaterialAllocatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task Allocate_EnoughStock_ReservesFullQuantity()
    {
        // UT-06-06
        var ctx = CreateContext(printingAvailable: 1200m);
        var order = ctx.CreatePrintingOrder(deadlineDays: 7);

        var result = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(
                    Id: null,
                    OrderLineId: null,
                    ItemId: ctx.Paper.Id,
                    Description: ctx.Paper.NameEn,
                    Quantity: 1000m,
                    Unit: ctx.Paper.Unit,
                    Source: MaterialSource.Taza,
                    Stage: MaterialStage.Production),
            ]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.MaterialStatus.ShouldBe(nameof(MaterialStatus.Ready));
        result.Value.Lines.Count.ShouldBe(1);
        result.Value.Lines[0].ReservedQty.ShouldBe(1000m);

        var location = ctx.StockRepo.GetBalance(ctx.Paper.Id, ctx.Store2F.Id);
        location.OnHand.ShouldBe(1200m);
        location.Reserved.ShouldBe(1000m);
        location.Available.ShouldBe(200m);
    }

    [Fact]
    public async Task Allocate_PartialStock_ReservesAvailableAndFlagsShortage()
    {
        // UT-06-07
        var ctx = CreateContext(printingAvailable: 500m);
        var order = ctx.CreatePrintingOrder(deadlineDays: 7);

        var result = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(
                    Id: null,
                    OrderLineId: null,
                    ItemId: ctx.Paper.Id,
                    Description: ctx.Paper.NameEn,
                    Quantity: 1000m,
                    Unit: ctx.Paper.Unit,
                    Source: MaterialSource.Taza,
                    Stage: MaterialStage.Production),
            ]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.MaterialStatus.ShouldBe(nameof(MaterialStatus.Shortage));
        result.Value.Lines[0].ReservedQty.ShouldBe(500m);

        var shortageNotifications = ctx.NotificationRepo.Notifications
            .Where(n => n.Type == "material_shortage")
            .ToList();
        shortageNotifications.Count.ShouldBe(2);
        shortageNotifications.Select(n => n.UserId).ShouldBe([ctx.SecondManagerId, ctx.FirstManagerId], ignoreOrder: true);
        shortageNotifications.ShouldAllBe(n => n.Title.Contains("Shortage") && n.Body.Contains("500"));
    }

    [Fact]
    public async Task Allocate_GarmentOrder_UsesStore6F()
    {
        // UT-06-08
        var ctx = CreateContext(garmentAvailable: 300m);
        var order = ctx.CreateGarmentOrder(deadlineDays: 7);

        var result = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(
                    Id: null,
                    OrderLineId: null,
                    ItemId: ctx.Fabric.Id,
                    Description: ctx.Fabric.NameEn,
                    Quantity: 100m,
                    Unit: ctx.Fabric.Unit,
                    Source: MaterialSource.Taza,
                    Stage: MaterialStage.Production),
            ]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Lines[0].LocationCode.ShouldBe(Location.Store6F);
        result.Value.Lines[0].ReservedQty.ShouldBe(100m);
        ctx.StockRepo.GetBalance(ctx.Fabric.Id, ctx.Store6F.Id).Reserved.ShouldBe(100m);
    }

    [Fact]
    public async Task Reallocate_QuantityReduced_ReleasesDifference()
    {
        // UT-06-09
        var ctx = CreateContext(printingAvailable: 1200m);
        var order = ctx.CreatePrintingOrder(deadlineDays: 7);

        var initial = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(null, null, ctx.Paper.Id, ctx.Paper.NameEn, 1000m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production),
            ]));
        var lineId = initial.Value.Lines[0].Id;

        var reduced = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(lineId, null, ctx.Paper.Id, ctx.Paper.NameEn, 600m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production),
            ]));

        reduced.IsSuccess.ShouldBeTrue();
        reduced.Value.Lines[0].ReservedQty.ShouldBe(600m);
        ctx.StockRepo.GetBalance(ctx.Paper.Id, ctx.Store2F.Id).Reserved.ShouldBe(600m);
        ctx.StockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Release && m.Quantity == -400m && m.OrderId == order.Id);
    }

    [Fact]
    public async Task Reallocate_LineRemoved_ReleasesAll()
    {
        // UT-06-10
        var ctx = CreateContext(printingAvailable: 1200m);
        var order = ctx.CreatePrintingOrder(deadlineDays: 7);

        await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(null, null, ctx.Paper.Id, ctx.Paper.NameEn, 800m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production),
            ]));

        var cleared = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(order.Id, []));

        cleared.IsSuccess.ShouldBeTrue();
        cleared.Value.MaterialStatus.ShouldBe(nameof(MaterialStatus.NotDefined));
        ctx.StockRepo.GetBalance(ctx.Paper.Id, ctx.Store2F.Id).Reserved.ShouldBe(0m);
        ctx.StockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Release && m.Quantity == -800m && m.OrderId == order.Id);
    }

    [Fact]
    public async Task ClientLines_NeverPostStockMovements()
    {
        // UT-06-11
        var ctx = CreateContext(garmentAvailable: 100m);
        var order = ctx.CreateGarmentOrder(deadlineDays: 7);

        var result = await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [
                new MaterialLineInput(null, null, null, "Client fabric", 50m, "meter", MaterialSource.Client, MaterialStage.Production),
            ]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.MaterialStatus.ShouldBe(nameof(MaterialStatus.AwaitingClientMaterial));
        ctx.StockRepo.Movements.ShouldBeEmpty();
        ctx.StockRepo.LockCalls.ShouldBe(0);
    }

    [Fact]
    public async Task AfterStockIn_ShortageOrdersCompletedOldestDeadlineFirst()
    {
        // UT-06-12
        var ctx = CreateContext(printingAvailable: 0m);
        var laterOrder = ctx.CreatePrintingOrder(deadlineDays: 5);
        var soonerOrder = ctx.CreatePrintingOrder(deadlineDays: 2);

        await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            laterOrder.Id,
            [new MaterialLineInput(null, null, ctx.Paper.Id, ctx.Paper.NameEn, 300m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production)]));

        await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            soonerOrder.Id,
            [new MaterialLineInput(null, null, ctx.Paper.Id, ctx.Paper.NameEn, 300m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production)]));

        var alertsBefore = ctx.NotificationRepo.Notifications.Count(n => n.Type == "material_shortage");

        var stockIn = await ctx.StockInHandler.HandleAsync(new StockInCommand(
            ctx.Paper.Id,
            Location.Store2F,
            Quantity: 300m,
            UnitCost: 2.5m,
            SupplierId: null,
            Reference: "INV-AUTO",
            Date: Today));

        stockIn.IsSuccess.ShouldBeTrue();
        soonerOrder.MaterialStatus.ShouldBe(MaterialStatus.Ready);
        laterOrder.MaterialStatus.ShouldBe(MaterialStatus.Shortage);
        ctx.NotificationRepo.Notifications.Count(n => n.Type == "material_shortage").ShouldBe(alertsBefore);
    }

    [Fact]
    public async Task Cancel_ReleasesAllReservations()
    {
        // UT-06-13
        var ctx = CreateContext(printingAvailable: 1200m);
        var order = ctx.CreatePrintingOrder(deadlineDays: 7);

        await ctx.ReplaceHandler.HandleAsync(new ReplaceOrderMaterialsCommand(
            order.Id,
            [new MaterialLineInput(null, null, ctx.Paper.Id, ctx.Paper.NameEn, 700m, ctx.Paper.Unit, MaterialSource.Taza, MaterialStage.Production)]));

        ctx.StockRepo.GetBalance(ctx.Paper.Id, ctx.Store2F.Id).Reserved.ShouldBe(700m);

        var cancelResult = await ctx.CancelHandler.HandleAsync(new CancelOrderCommand(order.Id, "Client cancelled", null));

        cancelResult.IsSuccess.ShouldBeTrue();
        ctx.StockRepo.GetBalance(ctx.Paper.Id, ctx.Store2F.Id).Reserved.ShouldBe(0m);
        ctx.StockRepo.Movements.ShouldContain(m => m.Type == StockMovementType.Release && m.Quantity == -700m && m.OrderId == order.Id);
    }

    private static TestContext CreateContext(decimal printingAvailable = 0m, decimal garmentAvailable = 0m)
    {
        var smId = Guid.CreateVersion7();
        var fmId = Guid.CreateVersion7();
        var timeProvider = new FakeTimeProvider(Now);

        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        notificationRepo.ManagerRecipientIds.AddRange([smId, fmId]);

        var orderRepo = new FakeOrderRepository();
        var fileRepo = new FakeFileRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var uow = new FakeUnitOfWork();

        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);
        var store6F = stockRepo.Locations.First(l => l.Code == Location.Store6F);

        var paper = Item.Create("PAPER-A4-80", "A4 Paper 80gsm", "A4 ወረቀት", "Paper", "sheet", 2.5m).Value;
        var fabric = Item.Create("FABRIC-COTTON", "Cotton Fabric", "ጥጥ ጨርቅ", "Fabric", "meter", 120m).Value;
        stockRepo.Items.Add(paper);
        stockRepo.Items.Add(fabric);

        if (printingAvailable > 0m)
        {
            paper.SetReorderLevel(store2F.Id, 200m);
            var il = paper.Locations.First(l => l.LocationId == store2F.Id);
            StockLedger.Post(il, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, printingAvailable, Now, ApprovedBy: smId));
        }

        if (garmentAvailable > 0m)
        {
            fabric.SetReorderLevel(store6F.Id, 50m);
            var il = fabric.Locations.First(l => l.LocationId == store6F.Id);
            StockLedger.Post(il, new StockPostRequest(fabric.Code, store6F.Code, StockMovementType.StockIn, garmentAvailable, Now, ApprovedBy: smId));
        }

        var sm = new TestCurrentUser
        {
            UserId = smId,
            Role = Role.SecondManager,
            Floor = FloorRules.DefaultFloorFor(Role.SecondManager),
            UserName = "sm",
            Permissions = PermissionMatrix.For(Role.SecondManager),
        };

        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);
        var replaceHandler = new ReplaceOrderMaterialsHandler(sm, orderRepo, stockRepo, allocator, uow, timeProvider);
        var stockInHandler = new StockInHandler(sm, stockRepo, notificationRepo, allocator, uow, timeProvider);
        var cancelHandler = new CancelOrderHandler(sm, orderRepo, fileRepo, new FakeTicketRepository(), new DefaultDepositPolicy(), new FakeBillingRepository(orderRepo), allocator, uow, timeProvider);

        return new TestContext(smId, fmId, store2F, store6F, paper, fabric, stockRepo, notificationRepo, orderRepo, materialRepo, replaceHandler, stockInHandler, cancelHandler, timeProvider);
    }

    private sealed record TestContext(
        Guid SecondManagerId,
        Guid FirstManagerId,
        Location Store2F,
        Location Store6F,
        Item Paper,
        Item Fabric,
        FakeStockRepository StockRepo,
        FakeNotificationRepository NotificationRepo,
        FakeOrderRepository OrderRepo,
        FakeMaterialRepository MaterialRepo,
        ReplaceOrderMaterialsHandler ReplaceHandler,
        StockInHandler StockInHandler,
        CancelOrderHandler CancelHandler,
        FakeTimeProvider TimeProvider)
    {
        private int _seq;

        public Order CreatePrintingOrder(int deadlineDays)
        {
            var order = Order.Create(
                $"TZ-2026-{++_seq:00000}",
                Guid.CreateVersion7(),
                $"Printing Job {_seq}",
                new OrderSpecifications(),
                Today.AddDays(deadlineDays),
                PaymentTerms.OnDelivery,
                [new OrderLineInput(OrderLineKind.Print, "Flyers", 1000m, "sheet", 10m)],
                FirstManagerId,
                Now).Value;
            OrderRepo.Orders.Add(order);
            return order;
        }

        public Order CreateGarmentOrder(int deadlineDays)
        {
            var order = Order.Create(
                $"TZ-2026-{++_seq:00000}",
                Guid.CreateVersion7(),
                $"Garment Job {_seq}",
                new OrderSpecifications(),
                Today.AddDays(deadlineDays),
                PaymentTerms.OnDelivery,
                [new OrderLineInput(OrderLineKind.Garment, "Polo", 50m, "pcs", 250m, new Dictionary<string, decimal> { ["M"] = 50m })],
                FirstManagerId,
                Now).Value;
            OrderRepo.Orders.Add(order);
            return order;
        }
    }
}
