using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shouldly;
using Taza.Api.Serialization;
using Taza.Application.Features.Items;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Items;

[Trait("Phase", "P02")]
public sealed class ItemsHandlersTests
{
    [Fact]
    public async Task SetItemLocations_SetsReorderLevelPerStore()
    {
        // UT-02-13
        var repo = new FakeItemRepository();
        var item = Item.Create("PAPER-A3", "A3 Paper", "ወረቀት A3", "Paper", "sheet", 25m).Value;
        await repo.AddAsync(item);
        var handler = new SetItemLocationsHandler(
            TestCurrentUser.For(Role.SecondManager),
            repo,
            new FakeUnitOfWork());

        var result = await handler.HandleAsync(new SetItemLocationsCommand(
            item.Id,
            [new ItemLocationInput("STORE_2F", 100m)]));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Locations.Count.ShouldBe(1);
        result.Value.Locations[0].ReorderLevel.ShouldBe(100m);
    }

    [Fact]
    public void ItemDto_StandardCost_RedactedForPrintLead()
    {
        // UT-02-14
        var dto = new ItemDto(
            Guid.CreateVersion7(),
            "PAPER-A3",
            "A3 Paper",
            "ወረቀት A3",
            "Paper",
            "sheet",
            25m,
            true,
            []);

        var printLeadModifier = new PriceFieldJsonTypeInfoModifier(() => TestCurrentUser.For(Role.PrintLead));
        var printLeadOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { printLeadModifier.Modify } },
        };

        var smModifier = new PriceFieldJsonTypeInfoModifier(() => TestCurrentUser.For(Role.SecondManager));
        var smOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { smModifier.Modify } },
        };

        JsonSerializer.Serialize(dto, printLeadOptions).ShouldNotContain("standardCost");
        JsonSerializer.Serialize(dto, smOptions).ShouldContain("\"standardCost\"");
    }
}
