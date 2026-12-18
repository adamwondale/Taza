using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Shouldly;
using Taza.Api.Serialization;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P03")]
public sealed class OrderDtoMapperTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    private static (Order Order, IReadOnlyDictionary<Guid, string> ActorNames) CreateSampleOrder()
    {
        var actorId = Guid.CreateVersion7();
        var order = new OrderBuilder()
            .WithActorId(actorId)
            .WithDiscount(500m)
            .WithLines(
                new OrderLineInput(OrderLineKind.Print, "A4 flyer", 1000m, "sheet", 12.50m),
                new OrderLineInput(OrderLineKind.Service, "Design fee", 1m, "job", 1500m))
            .Build();

        return (order, new Dictionary<Guid, string> { [actorId] = "Abebe FM" });
    }

    private static JsonSerializerOptions CreateOptions(ICurrentUser currentUser)
    {
        var modifier = new PriceFieldJsonTypeInfoModifier(() => currentUser);
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { modifier.Modify },
            },
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    [Fact]
    public void Map_ForDesigner_OmitsAllMoneyFields()
    {
        // UT-03-21
        var (order, actorNames) = CreateSampleOrder();
        var dto = OrderDtoMapper.ToDetailDto(order, "Acme Printing", actorNames, Role.Designer, Today);
        var listDto = OrderDtoMapper.ToDto(order, "Acme Printing", Today);
        var options = CreateOptions(TestCurrentUser.For(Role.Designer));

        var detailJson = JsonSerializer.Serialize(dto, options);
        var listJson = JsonSerializer.Serialize(listDto, options);

        foreach (var json in new[] { detailJson, listJson })
        {
            json.ShouldNotContain("\"unitPrice\"");
            json.ShouldNotContain("\"lineTotal\"");
            json.ShouldNotContain("\"subtotal\"");
            json.ShouldNotContain("\"discount\"");
            json.ShouldNotContain("\"totalAmount\"");
        }
    }

    [Fact]
    public void Map_ForAccountant_IncludesMoneyFields()
    {
        // UT-03-22
        var (order, actorNames) = CreateSampleOrder();
        var dto = OrderDtoMapper.ToDetailDto(order, "Acme Printing", actorNames, Role.Accountant, Today);
        var options = CreateOptions(TestCurrentUser.For(Role.Accountant));

        var json = JsonSerializer.Serialize(dto, options);

        json.ShouldContain("\"unitPrice\"");
        json.ShouldContain("\"lineTotal\"");
        json.ShouldContain("\"subtotal\"");
        json.ShouldContain("\"discount\"");
        json.ShouldContain("\"totalAmount\"");
    }
}
