using Shouldly;
using Taza.Domain.Orders;
using Taza.Domain.Reports;

namespace Taza.Domain.Tests.Reports;

[Trait("Phase", "P12")]
public sealed class SalesReportTests
{
    [Fact]
    public void SalesByCategory_ExcludesCancelledOrders()
    {
        // UT-12-03
        var clientA = Guid.CreateVersion7();
        var clientB = Guid.CreateVersion7();

        var orders = new[]
        {
            new SalesOrderInput(Guid.CreateVersion7(), clientA, "Alpha", OrderCategory.Printing, OrderStatus.DeliveredAndClosed, 1000m),
            new SalesOrderInput(Guid.CreateVersion7(), clientA, "Alpha", OrderCategory.Printing, OrderStatus.Cancelled, 5000m),
            new SalesOrderInput(Guid.CreateVersion7(), clientB, "Beta", OrderCategory.Garment, OrderStatus.MassProductionActive, 2500m),
            new SalesOrderInput(Guid.CreateVersion7(), clientB, "Beta", OrderCategory.Garment, OrderStatus.Cancelled, 900m),
        };

        var byCategory = SalesReportCalculator.ByCategory(orders);

        byCategory.Count.ShouldBe(2);
        byCategory.Single(r => r.Category == OrderCategory.Printing)
            .ShouldBe(new SalesByCategoryRow(OrderCategory.Printing, 1, 1000m));
        byCategory.Single(r => r.Category == OrderCategory.Garment)
            .ShouldBe(new SalesByCategoryRow(OrderCategory.Garment, 1, 2500m));

        var byClient = SalesReportCalculator.ByClient(orders);

        byClient.Count.ShouldBe(2);
        byClient.Single(r => r.ClientId == clientA)
            .ShouldBe(new SalesByClientRow(clientA, "Alpha", 1, 1000m));
        byClient.Single(r => r.ClientId == clientB)
            .ShouldBe(new SalesByClientRow(clientB, "Beta", 1, 2500m));
    }
}
