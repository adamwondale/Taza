using Shouldly;
using Taza.Application.Features.Clients;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Clients;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Clients;

[Trait("Phase", "P02")]
public sealed class ClientsHandlersTests
{
    [Fact]
    public async Task CreateClient_WithoutPermission_ReturnsForbidden()
    {
        // UT-02-11
        var repo = new FakeClientRepository();
        var handler = new CreateClientHandler(
            TestCurrentUser.For(Role.Designer),
            repo,
            new FakeUnitOfWork(),
            TimeProvider.System);

        var result = await handler.HandleAsync(new CreateClientCommand(
            "Abebe Printing Buyer",
            ClientType.Company,
            ["0911000001"]));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
        repo.Clients.Count.ShouldBe(0);
    }

    [Fact]
    public async Task GetClient_WhenFound_ReturnsDetailWithEmptyOrders()
    {
        // UT-02-12
        var repo = new FakeClientRepository();
        var client = Client.Create("Abebe Printing Buyer", ClientType.Company, ["0911000001"]).Value;
        await repo.AddAsync(client);
        var handler = new GetClientHandler(
            TestCurrentUser.For(Role.FirstManager),
            repo,
            new FakeBillingRepository(new FakeOrderRepository()));

        var result = await handler.HandleAsync(new GetClientQuery(client.Id));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Abebe Printing Buyer");
        result.Value.Orders.ShouldBeEmpty();
    }
}
