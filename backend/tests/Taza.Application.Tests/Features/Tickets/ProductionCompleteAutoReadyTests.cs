using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Tickets;
using Taza.Application.Tests.Features.Notifications;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Files;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Tickets;

[Trait("Phase", "P08")]
public sealed class ProductionCompleteAutoReadyTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(3));

    private sealed class Fixture
    {
        public FakeTimeProvider Clock { get; } = new(BaseNow);
        public FakeOrderRepository Orders { get; } = new();
        public FakeFileRepository Files { get; } = new();
        public FakeStockRepository Stock { get; } = new();
        public FakeMaterialRepository Materials { get; }
        public FakeTicketRepository Tickets { get; } = new();
        public FakeBillingRepository Billing { get; }
        public FakeNotificationRepository Notifications { get; } = new();
        public OutboxTests.InMemoryOutboxRepository Outbox { get; } = new();
        public OutboxTests.RecordingNotificationPusher Pusher { get; } = new();
        public FakeUnitOfWork Uow { get; } = new();
        public NotificationDispatcher Dispatcher { get; }
        public MaterialAllocator MaterialAllocator { get; }

        public UserRecord Sm { get; }
        public UserRecord Fm { get; }
        public UserRecord Accountant { get; }
        public UserRecord Designer { get; }
        public UserRecord PrintLead { get; }
        public UserRecord GarmentLead { get; }
        public UserRecord PrintOp { get; }
        public UserRecord GarmentOp { get; }
        public Client Client { get; }

        private sealed class StaticDirectory(IReadOnlyList<NotificationUserInfo> users) : INotificationDirectory
        {
            public Task<IReadOnlyList<NotificationUserInfo>> ListUsersAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(users);
        }

        public Fixture()
        {
            Materials = new FakeMaterialRepository(Orders);
            Billing = new FakeBillingRepository(Orders);

            Sm = UserRecordFactory.Create("sm", Role.SecondManager, 1);
            Fm = UserRecordFactory.Create("fm", Role.FirstManager, 1);
            Accountant = UserRecordFactory.Create("accountant", Role.Accountant, 1);
            Designer = UserRecordFactory.Create("designer1", Role.Designer, 2);
            PrintLead = UserRecordFactory.Create("printlead", Role.PrintLead, 2);
            GarmentLead = UserRecordFactory.Create("garmentlead", Role.GarmentLead, 6);
            PrintOp = UserRecordFactory.Create("printop", Role.PrintOperator, 2);
            GarmentOp = UserRecordFactory.Create("garmentop", Role.GarmentOperator, 6);

            var allUsers = new[] { Sm, Fm, Accountant, Designer, PrintLead, GarmentLead, PrintOp, GarmentOp };
            foreach (var u in allUsers)
            {
                Orders.UserNames[u.Id] = u.Name;
            }

            Client = Client.Create("Test Client", ClientType.Company, ["0911223344"], creditLimit: 500_000m, createdAt: BaseNow).Value;
            Orders.ClientNames[Client.Id] = Client.Name;

            var directoryUsers = allUsers
                .Select(u => new NotificationUserInfo(u.Id, u.Role, u.Floor, u.IsActive, u.Language, null, []))
                .ToList();
            Dispatcher = new NotificationDispatcher(
                new StaticDirectory(directoryUsers),
                Notifications,
                Outbox,
                Clock);
            MaterialAllocator = new MaterialAllocator(Materials, Stock, Notifications, Dispatcher);
        }

        public TestCurrentUser As(UserRecord user) => new()
        {
            UserId = user.Id,
            UserName = user.UserName,
            Role = user.Role,
            Floor = user.Floor,
            Permissions = PermissionMatrix.For(user.Role),
        };

        public (Order Order, IReadOnlyList<ProductionTicket> MassTickets) SeedMassProductionOrder(
            PaymentTerms terms,
            params OrderLineInput[] lines)
        {
            var order = new OrderBuilder()
                .WithClientId(Client.Id)
                .WithActorId(Fm.Id)
                .WithDeadline(DateOnly.FromDateTime(BaseNow.DateTime).AddDays(7))
                .WithLines(lines)
                .Build();
            order.Update(
                Client.Id,
                order.Title,
                order.Specifications,
                order.Deadline,
                order.Priority,
                terms,
                terms == PaymentTerms.Deposit ? 50 : 0,
                DepositGate.BeforeProduction,
                sampleRequired: false,
                lines,
                0m);
            Orders.Orders.Add(order);

            order.Apply("start-design", new OrderActionContext(Role.SecondManager, Sm.Id, BaseNow, DesignerId: Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
            var file = StoredFile.Create("proof.png", "image/png", 1024, $"uploads/{Guid.CreateVersion7()}.png", null, Designer.Id, BaseNow, order.Id).Value;
            Files.Files.Add(file);
            order.Apply("upload-proof", new OrderActionContext(Role.Designer, Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
            order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
            order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
            order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, Sm.Id, BaseNow, Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
            order.SetMaterialStatus(MaterialStatus.Ready);
            order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, Sm.Id, BaseNow, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();

            var created = new List<ProductionTicket>();
            foreach (var line in order.Lines)
            {
                var floor = line.Kind == OrderLineKind.Garment ? 6 : 2;
                var opId = floor == 6 ? GarmentOp.Id : PrintOp.Id;
                var ticket = ProductionTicket.CreateMass(order.Id, line.Id, floor, line.Quantity, BaseNow).Value;
                ticket.Assign([opId], BaseNow);
                ticket.ChangeStatus(ProductionTicketStatus.InProgress, null, BaseNow).IsSuccess.ShouldBeTrue();
                Tickets.Tickets.Add(ticket);
                created.Add(ticket);
            }

            return (order, created);
        }

        public void RecordOutput(ProductionTicket ticket, decimal qty, Guid actorId)
        {
            Tickets.Outputs.Add(ProductionOutput.Create(ticket.Id, DateOnly.FromDateTime(BaseNow.DateTime), qty, 0m, actorId, BaseNow).Value);
        }

        public IReadOnlyList<NotificationOutbox> ReadyAlerts() =>
            Outbox.Items
                .Where(e => e.Channel == NotificationChannels.InApp && e.EventType == NotificationTypes.ReadyForDelivery)
                .ToList();

        public ReportProductionCompleteHandler CreateHandler(UserRecord actor) =>
            new(
                As(actor),
                Tickets,
                Orders,
                Files,
                Materials,
                MaterialAllocator,
                Notifications,
                Uow,
                Clock,
                Dispatcher,
                Pusher,
                Billing);
    }

    [Fact]
    public async Task FullUpfront_PaidBeforeProduction_TransitionsToReadyForDelivery_AndSendsAlertOnce()
    {
        var fx = new Fixture();
        var (order, tickets) = fx.SeedMassProductionOrder(
            PaymentTerms.FullUpfront,
            new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "pcs", 100m));
        var payment = Payment.CreateReceipt(order.Id, order.TotalAmount, order.TotalAmount, PaymentMethod.Cash, "RCPT-1", null, null, BaseNow, null, fx.Accountant.Id, BaseNow).Value;
        fx.Billing.Payments.Add(payment);
        order.SetPaymentStatus(PaymentStatus.Paid);

        fx.RecordOutput(tickets[0], 100m, fx.PrintOp.Id);

        var result = await fx.CreateHandler(fx.PrintLead)
            .HandleAsync(new ReportProductionCompleteCommand(tickets[0].Id, order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.PaymentStatus.ShouldBe(PaymentStatus.Paid);

        var readyAlerts = fx.ReadyAlerts();
        readyAlerts.Count.ShouldBe(1);
        readyAlerts[0].UserId.ShouldBe(fx.Fm.Id);
    }

    [Fact]
    public async Task CreditAuthorized_BeforeCompletion_TransitionsToReadyForDelivery_AndSendsAlertOnce()
    {
        var fx = new Fixture();
        var (order, tickets) = fx.SeedMassProductionOrder(
            PaymentTerms.OnDelivery,
            new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "pcs", 100m));
        var credit = CreditAuthorization.Create(order.Id, order.TotalAmount, order.TotalAmount, new DateOnly(2027, 1, 15), "Approved credit", 500_000m, 0m, fx.Sm.Id, BaseNow).Value;
        fx.Billing.CreditAuthorizations.Add(credit);
        order.SetPaymentStatus(PaymentStatus.CreditAuthorized);

        fx.RecordOutput(tickets[0], 100m, fx.PrintOp.Id);

        var result = await fx.CreateHandler(fx.PrintLead)
            .HandleAsync(new ReportProductionCompleteCommand(tickets[0].Id, order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        order.PaymentStatus.ShouldBe(PaymentStatus.CreditAuthorized);

        var readyAlerts = fx.ReadyAlerts();
        readyAlerts.Count.ShouldBe(1);
        readyAlerts[0].UserId.ShouldBe(fx.Fm.Id);
    }

    [Fact]
    public async Task PartlyPaid_OnCompletion_StaysProductionCompleted_AndNoReadyAlert()
    {
        var fx = new Fixture();
        var (order, tickets) = fx.SeedMassProductionOrder(
            PaymentTerms.Deposit,
            new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "pcs", 100m));
        var deposit = Payment.CreateReceipt(order.Id, order.TotalAmount / 2m, order.TotalAmount, PaymentMethod.Cash, "DEP-1", null, null, BaseNow, null, fx.Accountant.Id, BaseNow).Value;
        fx.Billing.Payments.Add(deposit);
        order.SetPaymentStatus(PaymentStatus.Partial);

        fx.RecordOutput(tickets[0], 100m, fx.PrintOp.Id);

        var result = await fx.CreateHandler(fx.PrintLead)
            .HandleAsync(new ReportProductionCompleteCommand(tickets[0].Id, order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ProductionCompleted);
        order.PaymentStatus.ShouldBe(PaymentStatus.Partial);
        fx.ReadyAlerts().ShouldBeEmpty();
    }

    [Fact]
    public async Task MixedOrder_WithOneTicketStillOpen_StaysMassProductionActive_AndNoReadyAlert()
    {
        var fx = new Fixture();
        var (order, tickets) = fx.SeedMassProductionOrder(
            PaymentTerms.FullUpfront,
            new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "pcs", 100m),
            new OrderLineInput(OrderLineKind.Garment, "T-Shirts", 50m, "pcs", 200m, new Dictionary<string, decimal> { ["M"] = 50m }));
        var payment = Payment.CreateReceipt(order.Id, order.TotalAmount, order.TotalAmount, PaymentMethod.Cash, "RCPT-2", null, null, BaseNow, null, fx.Accountant.Id, BaseNow).Value;
        fx.Billing.Payments.Add(payment);
        order.SetPaymentStatus(PaymentStatus.Paid);

        fx.RecordOutput(tickets[0], 100m, fx.PrintOp.Id);

        var result = await fx.CreateHandler(fx.PrintLead)
            .HandleAsync(new ReportProductionCompleteCommand(tickets[0].Id, order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.MassProductionActive);
        fx.ReadyAlerts().ShouldBeEmpty();
    }
}
