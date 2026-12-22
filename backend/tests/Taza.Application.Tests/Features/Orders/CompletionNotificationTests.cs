using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Tickets;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P08")]
public sealed class CompletionNotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 11, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [Fact]
    public async Task Complete_NotifiesSecondManagerFirstManagerAccountant()
    {
        // UT-08-17
        var timeProvider = new FakeTimeProvider(Now);
        var printLead = new TestCurrentUser
        {
            Role = Role.PrintLead,
            UserName = "printlead",
            Floor = 2,
            Permissions = Taza.Application.Common.Auth.PermissionMatrix.For(Role.PrintLead),
        };
        var secondManagerId = Guid.CreateVersion7();
        var firstManagerId = Guid.CreateVersion7();
        var accountantId = Guid.CreateVersion7();

        var orderRepo = new FakeOrderRepository();
        var materialRepo = new FakeMaterialRepository(orderRepo);
        var stockRepo = new FakeStockRepository();
        var notificationRepo = new FakeNotificationRepository();
        notificationRepo.ProductionCompletedRecipientIds.AddRange([secondManagerId, firstManagerId, accountantId]);
        var ticketRepo = new FakeTicketRepository();
        var fileRepo = new FakeFileRepository();
        var uow = new FakeUnitOfWork();
        var allocator = new MaterialAllocator(materialRepo, stockRepo, notificationRepo);

        var order = Order.Create(
            "TZ-2026-00083",
            Guid.CreateVersion7(),
            "Notification Test Order",
            new OrderSpecifications("Standard"),
            Today.AddDays(5),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "Banner", 50m, "pcs", 10m)],
            printLead.UserId!.Value,
            Now,
            priority: OrderPriority.Normal,
            depositPercent: 0,
            depositGate: DepositGate.BeforeProduction,
            sampleRequired: false,
            discount: 0m).Value;
        order.SetMaterialStatus(MaterialStatus.Ready);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, printLead.UserId.Value, Now.AddMinutes(1), DesignerId: printLead.UserId.Value)).IsSuccess.ShouldBeTrue();
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, printLead.UserId.Value, Now.AddMinutes(2), FileIds: [Guid.CreateVersion7()])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.SecondManager, printLead.UserId.Value, Now.AddMinutes(3), ShareChannel: ShareChannel.Telegram)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.SecondManager, printLead.UserId.Value, Now.AddMinutes(4), Decision: ClientDecision.Approved, ClientContact: "Ato Abebe")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, printLead.UserId.Value, Now.AddMinutes(5), Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
        order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, printLead.UserId.Value, Now.AddMinutes(6))).IsSuccess.ShouldBeTrue();
        orderRepo.Orders.Add(order);

        var ticket = ProductionTicket.CreateMass(order.Id, order.Lines[0].Id, 2, 50m, Now.AddMinutes(8)).Value;
        ticketRepo.Tickets.Add(ticket);
        await ticketRepo.AddOutputAsync(ProductionOutput.Create(ticket.Id, Today, 50m, 0m, printLead.UserId.Value, Now).Value);

        var handler = new ReportProductionCompleteHandler(
            printLead,
            ticketRepo,
            orderRepo,
            fileRepo,
            materialRepo,
            allocator,
            notificationRepo,
            uow,
            timeProvider);

        var result = await handler.HandleAsync(new ReportProductionCompleteCommand(
            TicketId: ticket.Id,
            OrderId: order.Id));

        result.IsSuccess.ShouldBeTrue();
        notificationRepo.Notifications.Count.ShouldBe(3);
        notificationRepo.Notifications.Select(n => n.UserId).ShouldBe([secondManagerId, firstManagerId, accountantId], ignoreOrder: true);
        notificationRepo.Notifications.ShouldAllBe(n =>
            n.Type == "production_completed"
            && n.Title == "Production completed"
            && n.EntityType == "order"
            && n.EntityId == order.Id);
    }
}
