using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Billing;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Billing;

[Trait("Phase", "P09")]
public sealed class CreditTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static (Order Order, FakeOrderRepository Orders, FakeClientRepository Clients, FakeBillingRepository Billing, FakeUnitOfWork Uow, FakeTimeProvider Clock) Setup(
        decimal totalAmount = 50_000m,
        decimal? creditLimit = null,
        decimal paidCash = 0m)
    {
        var clock = new FakeTimeProvider(BaseTime);
        var clients = new FakeClientRepository();
        var orders = new FakeOrderRepository();
        var billing = new FakeBillingRepository(orders);
        var uow = new FakeUnitOfWork();

        var clientResult = Client.Create(
            "Abebe Printing Buyer",
            ClientType.Company,
            ["+251911000111"],
            creditLimit: creditLimit,
            createdAt: BaseTime);
        clientResult.IsSuccess.ShouldBeTrue();
        var client = clientResult.Value;
        clients.Clients.Add(client);
        orders.ClientNames[client.Id] = client.Name;

        var order = new OrderBuilder()
            .WithClientId(client.Id)
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Flyers", 1000m, "sheet", totalAmount / 1000m))
            .Build();
        orders.Orders.Add(order);

        if (paidCash > 0m)
        {
            var payment = Payment.CreateReceipt(
                order.Id,
                paidCash,
                totalAmount,
                PaymentMethod.Cash,
                "CASH-1",
                null,
                null,
                BaseTime,
                null,
                Guid.CreateVersion7(),
                BaseTime).Value;
            billing.Payments.Add(payment);
            order.SetPaymentStatus(PaymentStatus.Partial);
        }

        return (order, orders, clients, billing, uow, clock);
    }

    [Fact]
    public async Task AuthorizeCredit_ByAccountant_ReturnsForbidden()
    {
        // UT-09-21
        var (order, orders, clients, billing, uow, clock) = Setup(totalAmount: 50_000m);
        var handler = new AuthorizeCreditHandler(
            TestCurrentUser.For(Role.Accountant),
            orders,
            clients,
            billing,
            uow,
            clock);

        var result = await handler.HandleAsync(new AuthorizeCreditCommand(
            order.Id,
            25_000m,
            new DateOnly(2026, 12, 31),
            "Net 30"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
    }

    [Fact]
    public async Task Credit_AboveBalance_ReturnsExceedsBalance()
    {
        // UT-09-30
        var (order, orders, clients, billing, uow, clock) = Setup(totalAmount: 50_000m, paidCash: 25_000m);
        var handler = new AuthorizeCreditHandler(
            TestCurrentUser.For(Role.SecondManager),
            orders,
            clients,
            billing,
            uow,
            clock);

        var result = await handler.HandleAsync(new AuthorizeCreditCommand(
            order.Id,
            30_000m,
            new DateOnly(2026, 12, 31),
            "Too high"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("PAYMENT_CREDIT_EXCEEDS_BALANCE");
    }

    [Fact]
    public async Task Credit_OverClientLimit_ReturnsLimitExceeded()
    {
        // UT-09-31
        var (order, orders, clients, billing, uow, clock) = Setup(totalAmount: 50_000m, creditLimit: 100_000m);
        var client = clients.Clients[0];

        var otherOrder = new OrderBuilder()
            .WithOrderNo("TZ-2026-00002")
            .WithClientId(client.Id)
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Banners", 100m, "pc", 800m))
            .Build();
        otherOrder.SetPaymentStatus(PaymentStatus.CreditAuthorized);
        orders.Orders.Add(otherOrder);
        billing.CreditAuthorizations.Add(CreditAuthorization.Create(
            otherOrder.Id,
            80_000m,
            80_000m,
            new DateOnly(2026, 12, 31),
            "Existing credit",
            100_000m,
            0m,
            Guid.CreateVersion7(),
            BaseTime).Value);

        var handler = new AuthorizeCreditHandler(
            TestCurrentUser.For(Role.SecondManager),
            orders,
            clients,
            billing,
            uow,
            clock);

        var overLimit = await handler.HandleAsync(new AuthorizeCreditCommand(
            order.Id,
            30_000m,
            new DateOnly(2026, 12, 31),
            "Exceeds limit"));

        overLimit.IsSuccess.ShouldBeFalse();
        overLimit.Error!.Code.ShouldBe("PAYMENT_CREDIT_LIMIT_EXCEEDED");

        var withinLimit = await handler.HandleAsync(new AuthorizeCreditCommand(
            order.Id,
            20_000m,
            new DateOnly(2026, 12, 31),
            "Fits limit"));

        withinLimit.IsSuccess.ShouldBeTrue();
        order.PaymentStatus.ShouldBe(PaymentStatus.CreditAuthorized);
    }

    [Fact]
    public async Task Credit_ClientWithoutLimit_NotLimitChecked()
    {
        // UT-09-32
        var (order, orders, clients, billing, uow, clock) = Setup(totalAmount: 50_000m, creditLimit: null);
        var handler = new AuthorizeCreditHandler(
            TestCurrentUser.For(Role.SecondManager),
            orders,
            clients,
            billing,
            uow,
            clock);

        var result = await handler.HandleAsync(new AuthorizeCreditCommand(
            order.Id,
            50_000m,
            new DateOnly(2026, 12, 31),
            "No limit client"));

        result.IsSuccess.ShouldBeTrue();
        order.PaymentStatus.ShouldBe(PaymentStatus.CreditAuthorized);
    }
}
