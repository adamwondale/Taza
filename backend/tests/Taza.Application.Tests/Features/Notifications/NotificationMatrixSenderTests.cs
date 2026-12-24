using System.Reflection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Clients;
using Taza.Application.Features.Materials;
using Taza.Application.Features.Notifications;
using Taza.Application.Features.Orders;
using Taza.Application.Features.Stock;
using Taza.Application.Features.Tickets;
using Taza.Application.Files;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Files;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Notifications;

[Trait("Phase", "P14.1")]
public sealed class NotificationMatrixSenderTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 21, 8, 0, 0, TimeSpan.FromHours(3)); // Monday EAT

    private sealed class TestFixture
    {
        public FakeTimeProvider Clock { get; } = new(BaseNow);
        public FakeOrderRepository Orders { get; } = new();
        public FakeUserRepository Users { get; } = new();
        public FakeClientRepository Clients { get; } = new();
        public FakeFileRepository Files { get; } = new();
        public FakeStockRepository Stock { get; } = new();
        public FakeMaterialRepository Materials { get; }
        public FakeTicketRepository Tickets { get; } = new();
        public FakeBillingRepository Billing { get; }
        public FakeNotificationRepository Notifications { get; } = new();
        public OutboxTests.InMemoryOutboxRepository Outbox { get; } = new();
        public OutboxTests.RecordingNotificationPusher Pusher { get; } = new();
        public FakeUnitOfWork Uow { get; } = new();
        public FakeOrderNumberGenerator OrderNumbers { get; } = new();
        public IDepositPolicy DepositPolicy { get; } = new DefaultDepositPolicy();
        public NotificationDispatcher Dispatcher { get; }
        public MaterialAllocator MaterialAllocator { get; }

        public UserRecord Sm { get; }
        public UserRecord Fm { get; }
        public UserRecord Accountant { get; }
        public UserRecord Designer { get; }
        public UserRecord PrintLead { get; }
        public UserRecord GarmentLead { get; }
        public UserRecord PrintOp { get; }
        public Client Client { get; }
        public Location Store2F { get; }
        public Location Store6F { get; }

        public TestFixture()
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

            Users.Users.AddRange([Sm, Fm, Accountant, Designer, PrintLead, GarmentLead, PrintOp]);

            var directoryUsers = Users.Users
                .Select(u => new NotificationUserInfo(u.Id, u.Role, u.Floor, u.IsActive, u.Language, null, []))
                .ToList();
            Dispatcher = new NotificationDispatcher(
                new StaticNotificationDirectory(directoryUsers),
                Notifications,
                Outbox,
                Clock);

            MaterialAllocator = new MaterialAllocator(Materials, Stock, Notifications, Dispatcher);

            Client = Client.Create("Test Client", ClientType.Company, ["0911223344"], creditLimit: 100_000m, createdAt: BaseNow).Value;
            Clients.Clients.Add(Client);
            Orders.ClientNames[Client.Id] = Client.Name;
            foreach (var u in Users.Users)
            {
                Orders.UserNames[u.Id] = u.Name;
                Stock.UserNames[u.Id] = u.Name;
            }

            Store2F = Stock.Locations.First(l => l.Code == Location.Store2F);
            Store6F = Stock.Locations.First(l => l.Code == Location.Store6F);
        }

        public Item SeedItem(string code, string nameEn, string nameAm, string unit, Location location, decimal onHand, decimal reorderLevel)
        {
            var item = Item.Create(code, nameEn, nameAm, "material", unit, 100m).Value;
            item.SetReorderLevel(location.Id, reorderLevel);
            if (onHand > 0m)
            {
                var il = item.Locations.First(l => l.LocationId == location.Id);
                StockLedger.Post(il, new StockPostRequest(
                    item.Code,
                    location.Code,
                    StockMovementType.StockIn,
                    onHand,
                    BaseNow,
                    UnitCost: 100m,
                    Reference: "SEED",
                    ApprovedBy: Sm.Id,
                    MovementDate: DateOnly.FromDateTime(BaseNow.DateTime))).IsSuccess.ShouldBeTrue();
            }

            Stock.Items.Add(item);
            return item;
        }

        public TestCurrentUser As(UserRecord user) => new()
        {
            UserId = user.Id,
            UserName = user.UserName,
            Role = user.Role,
            Floor = user.Floor,
            Permissions = PermissionMatrix.For(user.Role),
        };

        public Order SeedOrder(
            OrderLineKind kind = OrderLineKind.Print,
            decimal qty = 100m,
            decimal unitPrice = 250m,
            bool sampleRequired = true,
            DepositGate depositGate = DepositGate.BeforeProduction,
            int depositPercent = 0)
        {
            var order = new OrderBuilder()
                .WithClientId(Client.Id)
                .WithActorId(Fm.Id)
                .WithDeadline(DateOnly.FromDateTime(BaseNow.DateTime).AddDays(7))
                .WithLines(new OrderLineInput(kind, "Item line", qty, "pcs", unitPrice))
                .Build();
            order.Update(
                Client.Id,
                order.Title,
                order.Specifications,
                order.Deadline,
                order.Priority,
                order.PaymentTerms,
                depositPercent,
                depositGate,
                sampleRequired,
                [new OrderLineInput(kind, "Item line", qty, "pcs", unitPrice)],
                0m);
            Orders.Orders.Add(order);
            return order;
        }

        public StoredFile SeedFile(Guid? orderId = null, Guid? uploadedBy = null)
        {
            var file = StoredFile.Create(
                "proof.png",
                "image/png",
                1024,
                $"uploads/{Guid.CreateVersion7()}.png",
                null,
                uploadedBy ?? Designer.Id,
                BaseNow,
                orderId).Value;
            Files.Files.Add(file);
            return file;
        }

        public THandler CreateHandler<THandler>(ICurrentUser currentUser)
        {
            var deps = new object[]
            {
                currentUser,
                Orders,
                Users,
                Clients,
                Files,
                Stock,
                Materials,
                Tickets,
                Billing,
                Notifications,
                Uow,
                Clock,
                OrderNumbers,
                DepositPolicy,
                MaterialAllocator,
                Dispatcher,
                Pusher,
            };

            var ctor = typeof(THandler)
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .OrderByDescending(c => c.GetParameters().Length)
                .First();

            var parameters = ctor.GetParameters();
            var args = new object?[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                var pType = parameters[i].ParameterType;
                var match = deps.FirstOrDefault(d => pType.IsInstanceOfType(d));
                if (match is not null)
                {
                    args[i] = match;
                }
                else if (parameters[i].HasDefaultValue)
                {
                    args[i] = parameters[i].DefaultValue;
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Cannot resolve dependency '{pType.Name}' ({parameters[i].Name}) for {typeof(THandler).Name}.");
                }
            }

            return (THandler)ctor.Invoke(args);
        }

        public List<NotificationOutbox> InAppFor(string eventType) =>
            Outbox.Items
                .Where(x => x.Channel == NotificationChannels.InApp && x.EventType == eventType)
                .ToList();
    }

    private sealed class StaticNotificationDirectory(IReadOnlyList<NotificationUserInfo> users) : INotificationDirectory
    {
        public Task<IReadOnlyList<NotificationUserInfo>> ListUsersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(users);
    }

    // 1. order_created
    [Fact]
    public async Task OrderCreated_EmitsOutboxToSm()
    {
        var fx = new TestFixture();
        var handler = fx.CreateHandler<CreateOrderHandler>(fx.As(fx.Fm));

        var result = await handler.HandleAsync(new CreateOrderCommand(
            fx.Client.Id,
            "New Flyers",
            new OrderSpecificationsDto("Glossy 130gsm"),
            DateOnly.FromDateTime(BaseNow.DateTime).AddDays(5),
            OrderPriority.Normal,
            PaymentTerms.OnDelivery,
            DepositPercent: 50,
            DepositGate: DepositGate.BeforeProduction,
            SampleRequired: true,
            Lines: [new OrderLineInputDto(OrderLineKind.Print, "Flyers", 100m, "sheet", 10m)],
            Discount: 0m));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.OrderCreated);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id], ignoreOrder: true);
    }

    // 2. designer_assigned
    [Fact]
    public async Task DesignerAssigned_EmitsOutboxToAssignedDesignerWithoutPrices()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder();
        var handler = fx.CreateHandler<StartDesignHandler>(fx.As(fx.Sm));

        var result = await handler.HandleAsync(new StartDesignCommand(order.Id, fx.Designer.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.DesignerAssigned);
        rows.Select(x => x.UserId).ShouldBe([fx.Designer.Id], ignoreOrder: true);
        rows.ShouldAllBe(x => !x.Body.Contains("ETB", StringComparison.OrdinalIgnoreCase));
    }

    // 3. design_changes_requested
    [Fact]
    public async Task DesignChangesRequested_EmitsOutboxToAssignedDesignerWithoutPrices()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder();
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<LogDesignDecisionHandler>(fx.As(fx.Fm));
        var result = await handler.HandleAsync(new LogDesignDecisionCommand(
            order.Id,
            ClientDecision.ChangesRequested,
            "Client Contact",
            "Shift logo left",
            null,
            null,
            null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.DesignChangesRequested);
        rows.Select(x => x.UserId).ShouldBe([fx.Designer.Id], ignoreOrder: true);
        rows.ShouldAllBe(x => !x.Body.Contains("ETB", StringComparison.OrdinalIgnoreCase));
    }

    // 4. proof_uploaded
    [Fact]
    public async Task ProofUploaded_EmitsOutboxToFmAndSm()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder();
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);

        var handler = fx.CreateHandler<UploadProofHandler>(fx.As(fx.Designer));
        var result = await handler.HandleAsync(new UploadProofCommand(order.Id, [file.Id]));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.ProofUploaded);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id, fx.Sm.Id], ignoreOrder: true);
    }

    // 5. client_decision_logged
    [Fact]
    public async Task ClientDecisionLogged_DesignGate_EmitsOutboxToSmAndDesignerWithoutPricesForDesigner()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(sampleRequired: true);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<LogDesignDecisionHandler>(fx.As(fx.Fm));
        var result = await handler.HandleAsync(new LogDesignDecisionCommand(
            order.Id,
            ClientDecision.Approved,
            "Client Contact",
            "Looks great",
            null,
            null,
            null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.ClientDecisionLogged);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id, fx.Designer.Id], ignoreOrder: true);
        rows.Single(x => x.UserId == fx.Designer.Id).Body.ShouldNotContain("ETB", Case.Insensitive);
    }

    // 6. ticket_created
    [Fact]
    public async Task TicketCreated_AuthorizeMassProduction_EmitsOutboxToFloorLeadWithoutPrices()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, sampleRequired: false);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
        order.SetMaterialStatus(MaterialStatus.Ready);

        var handler = fx.CreateHandler<AuthorizeMassProductionHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new AuthorizeMassProductionCommand(order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.TicketCreated);
        rows.Select(x => x.UserId).ShouldBe([fx.PrintLead.Id], ignoreOrder: true);
        rows.ShouldAllBe(x => !x.Body.Contains("ETB", StringComparison.OrdinalIgnoreCase));
    }

    // 7. ticket_assigned
    [Fact]
    public async Task TicketAssigned_EmitsOutboxToFloorLeadAndWorkerWithoutPrices()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print);
        var ticket = ProductionTicket.CreateMass(order.Id, order.Lines[0].Id, 2, 100m, BaseNow).Value;
        fx.Tickets.Tickets.Add(ticket);

        var handler = fx.CreateHandler<AssignTicketHandler>(fx.As(fx.PrintLead));
        var result = await handler.HandleAsync(new AssignTicketCommand(ticket.Id, [fx.PrintOp.Id]));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.TicketAssigned);
        rows.Select(x => x.UserId).ShouldBe([fx.PrintLead.Id, fx.PrintOp.Id], ignoreOrder: true);
        rows.ShouldAllBe(x => !x.Body.Contains("ETB", StringComparison.OrdinalIgnoreCase));
    }

    // 8. sample_ready
    [Fact]
    public async Task SampleReady_EmitsOutboxToFmAndSm()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, sampleRequired: true);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var proofFile = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [proofFile.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.Apply("auto-start-sample", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow)).IsSuccess.ShouldBeTrue();

        var sampleTicket = ProductionTicket.CreateSample(order.Id, order.Lines[0].Id, 2, BaseNow, null, order.SampleRevisions).Value;
        fx.Tickets.Tickets.Add(sampleTicket);
        var samplePhoto = fx.SeedFile(order.Id, fx.PrintLead.Id);

        var handler = fx.CreateHandler<MarkSampleReadyHandler>(fx.As(fx.PrintLead));
        var result = await handler.HandleAsync(new MarkSampleReadyCommand(sampleTicket.Id, [samplePhoto.Id]));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.SampleReady);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id, fx.Sm.Id], ignoreOrder: true);
    }

    // 9. sample_approved
    [Fact]
    public async Task SampleApproved_EmitsOutboxToSm()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, sampleRequired: true);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var proofFile = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [proofFile.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.Apply("auto-start-sample", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow)).IsSuccess.ShouldBeTrue();
        order.Apply("mark-sample-ready", new OrderActionContext(Role.PrintLead, fx.PrintLead.Id, BaseNow, TicketFloor: 2, TicketHasPhoto: true, IsTicketAssignedToActor: true, AllSampleTicketsReady: true)).IsSuccess.ShouldBeTrue();
        order.Apply("mark-sample-presented", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow)).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<LogSampleDecisionHandler>(fx.As(fx.Fm));
        var result = await handler.HandleAsync(new LogSampleDecisionCommand(
            order.Id,
            ClientDecision.Approved,
            ClientContact: "Client Contact",
            Notes: "Approved sample"));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.SampleApproved);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id], ignoreOrder: true);
    }

    // 10. production_completed
    [Fact]
    public async Task ProductionCompleted_EmitsOutboxToSmFmAccountant()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, sampleRequired: false);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
        order.SetMaterialStatus(MaterialStatus.Ready);
        order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();

        var massTicket = ProductionTicket.CreateMass(order.Id, order.Lines[0].Id, 2, 100m, BaseNow).Value;
        massTicket.Assign([fx.PrintOp.Id], BaseNow);
        massTicket.ChangeStatus(ProductionTicketStatus.InProgress, null, BaseNow).IsSuccess.ShouldBeTrue();
        fx.Tickets.Tickets.Add(massTicket);
        fx.Tickets.Outputs.Add(ProductionOutput.Create(massTicket.Id, DateOnly.FromDateTime(BaseNow.DateTime), 100m, 0m, fx.PrintOp.Id, BaseNow).Value);

        var handler = fx.CreateHandler<ReportProductionCompleteHandler>(fx.As(fx.PrintLead));
        var result = await handler.HandleAsync(new ReportProductionCompleteCommand(massTicket.Id, order.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.ProductionCompleted);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id, fx.Fm.Id, fx.Accountant.Id], ignoreOrder: true);
    }

    // 11. ready_for_delivery
    [Fact]
    public async Task ReadyForDelivery_EmitsOutboxToFm()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, qty: 100m, unitPrice: 250m, sampleRequired: false);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.Apply("skip-sample", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, Reason: "No sample needed")).IsSuccess.ShouldBeTrue();
        order.SetMaterialStatus(MaterialStatus.Ready);
        order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        order.Apply("report-production-complete", new OrderActionContext(Role.PrintLead, fx.PrintLead.Id, BaseNow, TicketFloor: 2, TicketGoodQty: 100m, TicketTargetQty: 100m, AllMassTicketsCompleted: true)).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<RecordPaymentHandler>(fx.As(fx.Accountant));
        var result = await handler.HandleAsync(new RecordPaymentCommand(
            order.Id,
            25_000m,
            PaymentMethod.Cash,
            "RCPT-001",
            null,
            null,
            BaseNow,
            null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        order.Status.ShouldBe(OrderStatus.ReadyForDelivery);
        var rows = fx.InAppFor(NotificationTypes.ReadyForDelivery);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id], ignoreOrder: true);
    }

    // 12. stock.low
    [Fact]
    public async Task StockLow_EmitsOutboxToSmFmAndStoreFloorLeadWithoutPrices()
    {
        var fx = new TestFixture();
        var item = fx.SeedItem("INK-BLK", "Black Ink", "ጥቁር ቀለም", "ltr", fx.Store2F, onHand: 20m, reorderLevel: 15m);
        var photo = fx.SeedFile(uploadedBy: fx.PrintLead.Id);
        var req = DamageRequest.Create(item.Id, fx.Store2F.Id, 10m, "Spilled", photo.Id, fx.PrintLead.Id, BaseNow).Value;
        fx.Stock.DamageRequests.Add(req);

        var handler = fx.CreateHandler<DecideDamageRequestHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new DecideDamageRequestCommand(req.Id, "approve", "Confirmed"));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.StockLow);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id, fx.Fm.Id, fx.PrintLead.Id], ignoreOrder: true);
        rows.Single(x => x.UserId == fx.PrintLead.Id).Body.ShouldNotContain("ETB", Case.Insensitive);
    }

    // 13. stock.out
    [Fact]
    public async Task StockOut_EmitsOutboxToSmFmAndStoreFloorLeadWithoutPrices()
    {
        var fx = new TestFixture();
        var item = fx.SeedItem("INK-CYN", "Cyan Ink", "ሰማያዊ ቀለም", "ltr", fx.Store2F, onHand: 10m, reorderLevel: 5m);
        var photo = fx.SeedFile(uploadedBy: fx.PrintLead.Id);
        var req = DamageRequest.Create(item.Id, fx.Store2F.Id, 10m, "Leaked", photo.Id, fx.PrintLead.Id, BaseNow).Value;
        fx.Stock.DamageRequests.Add(req);

        var handler = fx.CreateHandler<DecideDamageRequestHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new DecideDamageRequestCommand(req.Id, "approve", "Confirmed"));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.StockOut);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id, fx.Fm.Id, fx.PrintLead.Id], ignoreOrder: true);
        rows.Single(x => x.UserId == fx.PrintLead.Id).Body.ShouldNotContain("ETB", Case.Insensitive);
    }

    // 14. material_shortage
    [Fact]
    public async Task MaterialShortage_EmitsOutboxToSmFmAndOrderFloorLeadWithoutPrices()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print);
        var item = fx.SeedItem("VINYL-WHT", "White Vinyl", "ነጭ ቪኒል", "sqm", fx.Store2F, onHand: 2m, reorderLevel: 1m);

        var result = await fx.MaterialAllocator.ReconcileOrderAsync(
            order,
            [new MaterialLineInput(null, order.Lines[0].Id, item.Id, "Vinyl", 10m, "sqm", MaterialSource.Taza, MaterialStage.Production)],
            fx.Fm.Id,
            BaseNow);

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.MaterialShortage);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id, fx.Fm.Id, fx.PrintLead.Id], ignoreOrder: true);
        rows.Single(x => x.UserId == fx.PrintLead.Id).Body.ShouldNotContain("ETB", Case.Insensitive);
    }

    // 15. damage_request_pending
    [Fact]
    public async Task DamageRequestPending_EmitsOutboxToSm()
    {
        var fx = new TestFixture();
        var item = fx.SeedItem("PAPER-A4", "A4 Paper", "A4 ወረቀት", "ream", fx.Store2F, onHand: 50m, reorderLevel: 10m);
        var photo = fx.SeedFile(uploadedBy: fx.PrintLead.Id);

        var handler = fx.CreateHandler<CreateDamageRequestHandler>(fx.As(fx.PrintLead));
        var result = await handler.HandleAsync(new CreateDamageRequestCommand(item.Id, Location.Store2F, 5m, "Water damage", photo.Id));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.DamageRequestPending);
        rows.Select(x => x.UserId).ShouldBe([fx.Sm.Id], ignoreOrder: true);
    }

    // 16. deadline_in_two_days
    [Fact]
    public async Task DeadlineInTwoDays_JobEmitsOutboxToFmSmAndAssignee()
    {
        var fx = new TestFixture();
        var orderId = Guid.CreateVersion7();
        var source = new StaticReminderSource
        {
            OpenOrders = [new DeadlineReminderCandidate(orderId, "TZ-2026-0001", DateOnly.FromDateTime(BaseNow.DateTime).AddDays(2), fx.Designer.Id)],
        };
        var job = new NotificationJobs(source, fx.Dispatcher, fx.Uow, fx.Clock);

        await job.RunDailyRemindersAsync();

        var rows = fx.InAppFor(NotificationTypes.DeadlineInTwoDays);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id, fx.Sm.Id, fx.Designer.Id], ignoreOrder: true);
    }

    // 17. deadline_passed
    [Fact]
    public async Task DeadlinePassed_JobEmitsOutboxToFmSmAndAssignee()
    {
        var fx = new TestFixture();
        var orderId = Guid.CreateVersion7();
        var source = new StaticReminderSource
        {
            OpenOrders = [new DeadlineReminderCandidate(orderId, "TZ-2026-0002", DateOnly.FromDateTime(BaseNow.DateTime).AddDays(-1), fx.Designer.Id)],
        };
        var job = new NotificationJobs(source, fx.Dispatcher, fx.Uow, fx.Clock);

        await job.RunDailyRemindersAsync();

        var rows = fx.InAppFor(NotificationTypes.DeadlinePassed);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id, fx.Sm.Id, fx.Designer.Id], ignoreOrder: true);
    }

    // 18. client_decision_pending
    [Fact]
    public async Task ClientDecisionPending_JobEmitsOutboxToFm()
    {
        var fx = new TestFixture();
        var orderId = Guid.CreateVersion7();
        var source = new StaticReminderSource
        {
            PendingDecisions = [new PendingDecisionCandidate(orderId, "TZ-2026-0003", BaseNow.AddDays(-3))],
        };
        var job = new NotificationJobs(source, fx.Dispatcher, fx.Uow, fx.Clock);

        await job.RunDailyRemindersAsync();

        var rows = fx.InAppFor(NotificationTypes.ClientDecisionPending);
        rows.Select(x => x.UserId).ShouldBe([fx.Fm.Id], ignoreOrder: true);
    }

    // 19. payment_received
    [Fact]
    public async Task PaymentReceived_EmitsOutboxToAccountantAndSmWithFormattedAmount()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, qty: 100m, unitPrice: 250m);
        var handler = fx.CreateHandler<RecordPaymentHandler>(fx.As(fx.Accountant));

        var result = await handler.HandleAsync(new RecordPaymentCommand(
            order.Id,
            25_000m,
            PaymentMethod.BankTransfer,
            "FT-12345",
            "CBE",
            null,
            BaseNow,
            null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.PaymentReceived);
        rows.Select(x => x.UserId).ShouldBe([fx.Accountant.Id, fx.Sm.Id], ignoreOrder: true);
        rows.Single(x => x.UserId == fx.Accountant.Id).Body.ShouldContain("25,000.00 ETB");
    }

    // 20. cheque_bounced
    [Fact]
    public async Task ChequeBounced_EmitsOutboxToAccountantAndSm()
    {
        var fx = new TestFixture();
        var order = fx.SeedOrder(OrderLineKind.Print, qty: 100m, unitPrice: 250m);
        var payment = Payment.CreateReceipt(order.Id, 10_000m, 25_000m, PaymentMethod.Cheque, "CHQ-1", "Awash", "CHQ-001", BaseNow, null, fx.Accountant.Id, BaseNow).Value;
        payment.AppendChequeEvent(ChequeStatus.Deposited, "Deposited at bank", fx.Accountant.Id, BaseNow.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        fx.Clock.SetUtcNow(BaseNow.AddMinutes(2));
        fx.Billing.Payments.Add(payment);

        var handler = fx.CreateHandler<AddChequeEventHandler>(fx.As(fx.Accountant));
        var result = await handler.HandleAsync(new AddChequeEventCommand(payment.Id, ChequeStatus.Bounced, "Insufficient funds"));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        var rows = fx.InAppFor(NotificationTypes.ChequeBounced);
        rows.Select(x => x.UserId).ShouldBe([fx.Accountant.Id, fx.Sm.Id], ignoreOrder: true);
    }

    // 21. credit_overdue
    [Fact]
    public async Task CreditOverdue_JobEmitsOutboxToAccountantAndSmOnMonday()
    {
        var fx = new TestFixture();
        var orderId = Guid.CreateVersion7();
        var source = new StaticReminderSource
        {
            OverdueCredits = [new OverdueCreditCandidate(orderId, "TZ-2026-0004", 12_500m, DateOnly.FromDateTime(BaseNow.DateTime).AddDays(-5))],
        };
        var job = new NotificationJobs(source, fx.Dispatcher, fx.Uow, fx.Clock);

        await job.RunDailyRemindersAsync();

        var rows = fx.InAppFor(NotificationTypes.CreditOverdue);
        rows.Select(x => x.UserId).ShouldBe([fx.Accountant.Id, fx.Sm.Id], ignoreOrder: true);
    }

    private sealed class StaticReminderSource : INotificationReminderSource
    {
        public IReadOnlyList<DeadlineReminderCandidate> OpenOrders { get; init; } = [];
        public IReadOnlyList<PendingDecisionCandidate> PendingDecisions { get; init; } = [];
        public IReadOnlyList<OverdueCreditCandidate> OverdueCredits { get; init; } = [];

        public Task<IReadOnlyList<DeadlineReminderCandidate>> ListOpenOrdersForDeadlineAsync(DateOnly today, CancellationToken cancellationToken = default) =>
            Task.FromResult(OpenOrders);

        public Task<IReadOnlyList<PendingDecisionCandidate>> ListPendingClientDecisionsAsync(DateTimeOffset thresholdUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PendingDecisionCandidate>>(
                PendingDecisions.Where(p => p.SharedAt <= thresholdUtc).ToList());

        public Task<IReadOnlyList<OverdueCreditCandidate>> ListOverdueCreditsAsync(DateOnly today, CancellationToken cancellationToken = default) =>
            Task.FromResult(OverdueCredits);
    }
}
