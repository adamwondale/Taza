using Shouldly;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Orders;

[Trait("Phase", "P06")]
public sealed class MaterialStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    private static MaterialRequirement CreateTazaLine(decimal quantity, decimal reservedQty)
    {
        var result = MaterialRequirement.Create(
            orderId: Guid.CreateVersion7(),
            orderLineId: null,
            itemId: Guid.CreateVersion7(),
            locationId: Guid.CreateVersion7(),
            description: "Paper A4 80gsm",
            quantity: quantity,
            unit: "sheet",
            source: MaterialSource.Taza,
            stage: MaterialStage.Production);

        result.IsSuccess.ShouldBeTrue();
        var line = result.Value;

        var reserveResult = line.ApplyReservedQty(reservedQty);
        reserveResult.IsSuccess.ShouldBeTrue();
        return line;
    }

    private static MaterialRequirement CreateClientLine(decimal quantity, decimal receivedQty)
    {
        var result = MaterialRequirement.Create(
            orderId: Guid.CreateVersion7(),
            orderLineId: null,
            itemId: null,
            locationId: null,
            description: "Client fabric",
            quantity: quantity,
            unit: "m",
            source: MaterialSource.Client,
            stage: MaterialStage.Production);

        result.IsSuccess.ShouldBeTrue();
        var line = result.Value;

        if (receivedQty > 0m)
        {
            var receiptResult = line.AddReceipt(receivedQty, Guid.CreateVersion7(), Now, "Received in good condition");
            receiptResult.IsSuccess.ShouldBeTrue();
        }

        return line;
    }

    [Fact]
    public void NoLines_IsNotDefined()
    {
        // UT-06-01
        var status = MaterialStatusCalculator.Compute([]);

        status.ShouldBe(MaterialStatus.NotDefined);
    }

    [Fact]
    public void AllClientLinesReceived_IsExternal()
    {
        // UT-06-02
        var lines = new[]
        {
            CreateClientLine(quantity: 50m, receivedQty: 50m),
            CreateClientLine(quantity: 10m, receivedQty: 12m),
        };

        var status = MaterialStatusCalculator.Compute(lines);

        status.ShouldBe(MaterialStatus.External);
    }

    [Fact]
    public void ClientLineNotReceived_IsAwaitingClientMaterial()
    {
        // UT-06-03
        var lines = new[]
        {
            CreateTazaLine(quantity: 100m, reservedQty: 100m),
            CreateClientLine(quantity: 50m, receivedQty: 20m),
        };

        var status = MaterialStatusCalculator.Compute(lines);

        status.ShouldBe(MaterialStatus.AwaitingClientMaterial);
    }

    [Fact]
    public void TazaLineShort_IsShortage_EvenIfClientMissing()
    {
        // UT-06-04
        var lines = new[]
        {
            CreateTazaLine(quantity: 1000m, reservedQty: 500m),
            CreateClientLine(quantity: 50m, receivedQty: 0m),
        };

        var status = MaterialStatusCalculator.Compute(lines);

        status.ShouldBe(MaterialStatus.Shortage);
    }

    [Fact]
    public void AllTazaReservedAndClientReceived_IsReady()
    {
        // UT-06-05
        var lines = new[]
        {
            CreateTazaLine(quantity: 1000m, reservedQty: 1000m),
            CreateClientLine(quantity: 50m, receivedQty: 50m),
        };

        var status = MaterialStatusCalculator.Compute(lines);

        status.ShouldBe(MaterialStatus.Ready);
    }
}
