using Shouldly;
using Taza.Application.Features.Materials;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;

namespace Taza.Application.Tests.Features.Tickets;

[Trait("Phase", "P07")]
public sealed class SampleMaterialIssueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task MarkSampleReady_IssuesSampleStageTazaLinesOnly()
    {
        // UT-07-17
        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var actorId = Guid.CreateVersion7();
        var store2F = stockRepo.Locations.First(l => l.Code == Location.Store2F);

        var paper = Item.Create("PAP-ART-170", "Art Paper 170g", "አርት ወረቀት", "Paper", "sheets", 2m).Value;
        stockRepo.Items.Add(paper);

        paper.SetReorderLevel(store2F.Id, 50m);
        var itemLoc = paper.Locations.First(l => l.LocationId == store2F.Id);
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.StockIn, 1500m, Now, ApprovedBy: actorId));
        StockLedger.Post(itemLoc, new StockPostRequest(paper.Code, store2F.Code, StockMovementType.Reserve, 1010m, Now, ApprovedBy: actorId));

        var order = Order.Create(
            "TZ-2026-00012",
            Guid.CreateVersion7(),
            "Brochure Sample",
            new OrderSpecifications("Glossy"),
            Today.AddDays(7),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Brochure", 1000m, "pcs", 5m)],
            actorId,
            Now,
            priority: OrderPriority.Normal,
            depositPercent: 0,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: true,
            discount: 0m).Value;
        orderRepo.Orders.Add(order);

        var orderLineId = order.Lines[0].Id;

        var sampleLine = MaterialRequirement.Create(
            order.Id,
            orderLineId,
            paper.Id,
            store2F.Id,
            "Sample Art Paper",
            10m,
            "sheets",
            MaterialSource.Taza,
            MaterialStage.Sample).Value;
        sampleLine.ApplyReservedQty(10m);

        var productionLine = MaterialRequirement.Create(
            order.Id,
            orderLineId,
            paper.Id,
            store2F.Id,
            "Production Art Paper",
            1000m,
            "sheets",
            MaterialSource.Taza,
            MaterialStage.Production).Value;
        productionLine.ApplyReservedQty(1000m);

        var clientLine = MaterialRequirement.Create(
            order.Id,
            orderLineId,
            itemId: null,
            locationId: null,
            "Client supplied ink",
            2m,
            "L",
            MaterialSource.Client,
            MaterialStage.Sample).Value;

        materialRepo.Requirements.AddRange([sampleLine, productionLine, clientLine]);

        var result = await allocator.IssueSampleMaterialsAsync(order, orderLineId, actorId, Now);

        result.IsSuccess.ShouldBeTrue();
        stockRepo.Movements.Count.ShouldBe(1);
        stockRepo.Movements[0].Type.ShouldBe(StockMovementType.Issue);
        stockRepo.Movements[0].Quantity.ShouldBe(-10m);
        stockRepo.Movements[0].OrderId.ShouldBe(order.Id);

        sampleLine.IssuedQty.ShouldBe(10m);
        sampleLine.ReservedQty.ShouldBe(0m);
        productionLine.IssuedQty.ShouldBe(0m);
        productionLine.ReservedQty.ShouldBe(1000m);

        // Calling again must be idempotent
        var second = await allocator.IssueSampleMaterialsAsync(order, orderLineId, actorId, Now);
        second.IsSuccess.ShouldBeTrue();
        stockRepo.Movements.Count.ShouldBe(1);
    }
}
