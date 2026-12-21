using System.Text.Json;
using System.Text.Json.Serialization;
using Shouldly;
using Taza.Application.Features.Files;
using Taza.Application.Features.Tickets;
using Taza.Domain.Orders;

namespace Taza.Application.Tests.Features.Tickets;

[Trait("Phase", "P07")]
public sealed class TicketDtoMapperTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    private static readonly string[] ForbiddenKeyFragments =
    [
        "price",
        "cost",
        "amount",
        "total",
        "subtotal",
        "discount",
        "creditlimit",
        "unitprice",
        "linetotal",
    ];

    [Fact]
    public void Map_ContainsNoMoneyFields()
    {
        // UT-07-16
        var order = Order.Create(
            "TZ-2026-00011",
            Guid.CreateVersion7(),
            "Banner Order",
            new OrderSpecifications("Large vinyl banner"),
            Today.AddDays(5),
            PaymentTerms.Deposit,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 10m, "pcs", 500m)],
            Guid.CreateVersion7(),
            Now,
            priority: OrderPriority.Urgent,
            depositPercent: 50,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: true,
            discount: 100m).Value;

        var line = order.Lines[0];
        var ticket = ProductionTicket.CreateSample(order.Id, line.Id, floor: 2, Now, notes: "Sharp colors").Value;
        var material = MaterialRequirement.Create(
            order.Id,
            line.Id,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "Vinyl roll",
            10m,
            "m",
            MaterialSource.Taza,
            MaterialStage.Sample).Value;

        var dto = TicketDtoMapper.ToDto(
            ticket,
            order,
            line,
            clientName: "Selam Ads",
            userNames: new Dictionary<Guid, string>(),
            filesById: new Dictionary<Guid, StoredFileSummaryDto>(),
            orderMaterials: [material]);

        var json = JsonSerializer.Serialize(dto, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        });

        using var doc = JsonDocument.Parse(json);
        var keys = CollectPropertyNames(doc.RootElement);

        foreach (var key in keys)
        {
            var lower = key.ToLowerInvariant();
            ForbiddenKeyFragments.ShouldNotContain(
                fragment => lower.Contains(fragment, StringComparison.Ordinal),
                $"TicketDto JSON exposed forbidden money key '{key}'.");
        }
    }

    private static List<string> CollectPropertyNames(JsonElement element)
    {
        var names = new List<string>();
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    names.Add(prop.Name);
                    names.AddRange(CollectPropertyNames(prop.Value));
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    names.AddRange(CollectPropertyNames(item));
                }
                break;
        }

        return names;
    }
}
