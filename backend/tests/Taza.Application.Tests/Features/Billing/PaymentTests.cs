using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Clients;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Billing;

[Trait("Phase", "P09")]
public sealed class PaymentTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Payment_AboveCollectable_ReturnsExceedsBalance()
    {
        // UT-09-23
        var clock = new FakeTimeProvider(BaseTime);
        var orders = new FakeOrderRepository();
        var billing = new FakeBillingRepository(orders);
        var uow = new FakeUnitOfWork();

        var order = new OrderBuilder()
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Flyers", 1000m, "sheet", 50m))
            .Build();
        orders.Orders.Add(order);

        var accountant = TestCurrentUser.For(Role.Accountant);
        var handler = new RecordPaymentHandler(accountant, orders, billing, uow, clock);

        var chequeResult = await handler.HandleAsync(new RecordPaymentCommand(
            order.Id,
            30_000m,
            PaymentMethod.Cheque,
            "CHQ-001",
            "CBE",
            "123456",
            BaseTime,
            null));
        chequeResult.IsSuccess.ShouldBeTrue();

        var cashResult = await handler.HandleAsync(new RecordPaymentCommand(
            order.Id,
            25_000m,
            PaymentMethod.Cash,
            "CASH-001",
            null,
            null,
            BaseTime,
            null));

        cashResult.IsSuccess.ShouldBeFalse();
        cashResult.Error!.Code.ShouldBe("PAYMENT_EXCEEDS_BALANCE");
    }

    [Fact]
    public async Task BouncedCheque_CreatesNotificationsForAccountantAndSecondManager()
    {
        var clock = new FakeTimeProvider(BaseTime);
        var orders = new FakeOrderRepository();
        var billing = new FakeBillingRepository(orders);
        var notifications = new FakeNotificationRepository();
        var uow = new FakeUnitOfWork();

        var accountantId = Guid.CreateVersion7();
        var smId = Guid.CreateVersion7();
        notifications.ChequeBouncedRecipientIds.AddRange([accountantId, smId]);

        var order = new OrderBuilder()
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Flyers", 1000m, "sheet", 50m))
            .Build();
        orders.Orders.Add(order);

        var accountant = TestCurrentUser.For(Role.Accountant);
        var recordHandler = new RecordPaymentHandler(accountant, orders, billing, uow, clock);
        var chequeHandler = new AddChequeEventHandler(accountant, orders, billing, notifications, uow, clock);

        var recorded = await recordHandler.HandleAsync(new RecordPaymentCommand(
            order.Id,
            25_000m,
            PaymentMethod.Cheque,
            "CHQ-002",
            "Awash",
            "998877",
            BaseTime,
            null));
        recorded.IsSuccess.ShouldBeTrue();

        var paymentId = recorded.Value.Payments[0].Id;

        var deposited = await chequeHandler.HandleAsync(new AddChequeEventCommand(
            paymentId,
            ChequeStatus.Deposited,
            null));
        deposited.IsSuccess.ShouldBeTrue();

        var bounced = await chequeHandler.HandleAsync(new AddChequeEventCommand(
            paymentId,
            ChequeStatus.Bounced,
            "Insufficient funds"));
        bounced.IsSuccess.ShouldBeTrue();

        notifications.Notifications.Count.ShouldBe(2);
        notifications.Notifications.Select(n => n.UserId).ShouldBe([accountantId, smId], ignoreOrder: true);
        notifications.Notifications.ShouldAllBe(n => n.Title == "Cheque bounced");
    }

    [Fact]
    public async Task GetClientHandler_PopulatesBalanceAndCreditExposure()
    {
        var clients = new FakeClientRepository();
        var orders = new FakeOrderRepository();
        var billing = new FakeBillingRepository(orders);

        var client = Client.Create(
            "Balance Client",
            ClientType.Company,
            ["+251911222333"],
            creditLimit: 100_000m,
            createdAt: BaseTime).Value;
        clients.Clients.Add(client);

        var order = new OrderBuilder()
            .WithClientId(client.Id)
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Posters", 1000m, "sheet", 50m))
            .Build();
        order.SetPaymentStatus(PaymentStatus.CreditAuthorized);
        orders.Orders.Add(order);

        billing.Invoices.Add(Invoice.Create(
            order.Id,
            OrderStatus.PendingReview,
            50_000m,
            [],
            InvoiceType.Deposit,
            25_000m,
            0m,
            0m,
            "FS-100",
            Guid.CreateVersion7(),
            BaseTime).Value);

        billing.Payments.Add(Payment.CreateReceipt(
            order.Id,
            20_000m,
            50_000m,
            PaymentMethod.Cash,
            "CASH-10",
            null,
            null,
            BaseTime,
            null,
            Guid.CreateVersion7(),
            BaseTime).Value);

        var handler = new GetClientHandler(TestCurrentUser.For(Role.Accountant), clients, billing);
        var result = await handler.HandleAsync(new GetClientQuery(client.Id));

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalBilled.ShouldBe(25_000m);
        result.Value.TotalPaid.ShouldBe(20_000m);
        result.Value.Outstanding.ShouldBe(5_000m);
        result.Value.CreditExposure.ShouldBe(30_000m);
    }
}
