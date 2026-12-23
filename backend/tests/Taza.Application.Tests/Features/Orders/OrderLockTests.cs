using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P10")]
public sealed class OrderLockTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task EditClosedOrder_ReturnsLocked()
    {
        // UT-10-07
        var fm = TestCurrentUser.For(Role.FirstManager);
        var orderRepo = new FakeOrderRepository();
        var clientId = Guid.CreateVersion7();
        orderRepo.ClientNames[clientId] = "Locked Client";

        var deliveredOrder = Order.Create(
            "TZ-2026-00101",
            clientId,
            "Delivered Banner",
            new OrderSpecifications("Initial spec"),
            Today.AddDays(5),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 10m, "piece", 100m)],
            fm.UserId!.Value,
            Now).Value;
        SetStatus(deliveredOrder, OrderStatus.DeliveredAndClosed);
        orderRepo.Orders.Add(deliveredOrder);

        var cancelledOrder = Order.Create(
            "TZ-2026-00102",
            clientId,
            "Cancelled Banner",
            new OrderSpecifications("Initial spec"),
            Today.AddDays(5),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 10m, "piece", 100m)],
            fm.UserId!.Value,
            Now).Value;
        SetStatus(cancelledOrder, OrderStatus.Cancelled);
        orderRepo.Orders.Add(cancelledOrder);

        var handler = new UpdateOrderHandler(
            fm,
            orderRepo,
            new FakeFileRepository(),
            new DefaultDepositPolicy(),
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now));

        var deliveredPatch = await handler.HandleAsync(new UpdateOrderCommand(
            deliveredOrder.Id,
            clientId,
            "Attempted Rename",
            new OrderSpecificationsDto("Changed"),
            Today.AddDays(5),
            OrderPriority.Normal,
            PaymentTerms.OnDelivery,
            50,
            DepositGate.BeforeProduction,
            false,
            0m,
            [new OrderLineInputDto(OrderLineKind.Print, "Banner", 10m, "piece", 100m)],
            deliveredOrder.RowVersion));

        deliveredPatch.IsSuccess.ShouldBeFalse();
        deliveredPatch.Error!.Code.ShouldBe("ORDER_LOCKED");

        var cancelledPatch = await handler.HandleAsync(new UpdateOrderCommand(
            cancelledOrder.Id,
            clientId,
            "Attempted Rename",
            new OrderSpecificationsDto("Changed"),
            Today.AddDays(5),
            OrderPriority.Normal,
            PaymentTerms.OnDelivery,
            50,
            DepositGate.BeforeProduction,
            false,
            0m,
            [new OrderLineInputDto(OrderLineKind.Print, "Banner", 10m, "piece", 100m)],
            cancelledOrder.RowVersion));

        cancelledPatch.IsSuccess.ShouldBeFalse();
        cancelledPatch.Error!.Code.ShouldBe("ORDER_LOCKED");
    }

    [Fact]
    public async Task PaymentOnClosedCreditOrder_Allowed()
    {
        // UT-10-08
        var accountant = TestCurrentUser.For(Role.Accountant);
        var smId = Guid.CreateVersion7();
        var clock = new FakeTimeProvider(Now);
        var orderRepo = new FakeOrderRepository();
        var billing = new FakeBillingRepository(orderRepo);
        var uow = new FakeUnitOfWork();

        var closedCreditOrder = new OrderBuilder()
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Catalogs", 1000m, "piece", 50m))
            .Build();
        SetStatus(closedCreditOrder, OrderStatus.DeliveredAndClosed);
        closedCreditOrder.SetPaymentStatus(PaymentStatus.CreditAuthorized);
        orderRepo.Orders.Add(closedCreditOrder);

        var credit = CreditAuthorization.Create(
            closedCreditOrder.Id,
            50_000m,
            50_000m,
            Today.AddDays(30),
            "Approved corporate credit",
            100_000m,
            0m,
            smId,
            Now).Value;
        await billing.AddCreditAsync(credit);

        var cancelledOrder = new OrderBuilder()
            .WithLines(new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "sheet", 10m))
            .Build();
        SetStatus(cancelledOrder, OrderStatus.Cancelled);
        orderRepo.Orders.Add(cancelledOrder);

        var handler = new RecordPaymentHandler(accountant, orderRepo, billing, uow, clock);

        var closedResult = await handler.HandleAsync(new RecordPaymentCommand(
            closedCreditOrder.Id,
            20_000m,
            PaymentMethod.BankTransfer,
            "TXN-CREDIT-1",
            "CBE",
            null,
            Now,
            null));

        closedResult.IsSuccess.ShouldBeTrue();
        closedResult.Value.Paid.ShouldBe(20_000m);
        closedResult.Value.Balance.ShouldBe(30_000m);

        var cancelledResult = await handler.HandleAsync(new RecordPaymentCommand(
            cancelledOrder.Id,
            500m,
            PaymentMethod.Cash,
            "CASH-CANCEL-1",
            null,
            null,
            Now,
            null));

        cancelledResult.IsSuccess.ShouldBeFalse();
        cancelledResult.Error!.Code.ShouldBe("ORDER_LOCKED");
    }

    private static void SetStatus(Order order, OrderStatus status) =>
        typeof(Order).GetProperty(nameof(Order.Status))!.SetValue(order, status);
}
