using System.Reflection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Billing;
using Taza.Application.Features.Orders;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Files;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Orders;

[Trait("Phase", "P14.1")]
public sealed class DepositPolicyResponseTests
{
    private static readonly DateTimeOffset BaseNow = new(2026, 12, 21, 8, 0, 0, TimeSpan.FromHours(3));

    private sealed class Fixture
    {
        public FakeTimeProvider Clock { get; } = new(BaseNow);
        public FakeOrderRepository Orders { get; } = new();
        public FakeFileRepository Files { get; } = new();
        public FakeTicketRepository Tickets { get; } = new();
        public FakeBillingRepository Billing { get; }
        public FakeUnitOfWork Uow { get; } = new();
        public IDepositPolicy DepositPolicy { get; } = new DefaultDepositPolicy();
        public UserRecord Fm { get; }
        public UserRecord Sm { get; }
        public UserRecord Designer { get; }
        public UserRecord Accountant { get; }
        public Client Client { get; }

        public Fixture()
        {
            Billing = new FakeBillingRepository(Orders);
            Fm = UserRecordFactory.Create("fm", Role.FirstManager, 1);
            Sm = UserRecordFactory.Create("sm", Role.SecondManager, 1);
            Designer = UserRecordFactory.Create("designer1", Role.Designer, 2);
            Accountant = UserRecordFactory.Create("accountant", Role.Accountant, 1);
            Client = Client.Create("Deposit Test Client", ClientType.Company, ["0911000011"], creditLimit: 100_000m, createdAt: BaseNow).Value;
            Orders.ClientNames[Client.Id] = Client.Name;
            Orders.UserNames[Fm.Id] = Fm.Name;
            Orders.UserNames[Sm.Id] = Sm.Name;
            Orders.UserNames[Designer.Id] = Designer.Name;
            Orders.UserNames[Accountant.Id] = Accountant.Name;
        }

        public TestCurrentUser As(UserRecord user) => new()
        {
            UserId = user.Id,
            UserName = user.UserName,
            Role = user.Role,
            Floor = user.Floor,
            Permissions = PermissionMatrix.For(user.Role),
        };

        public Order SeedOrder(DepositGate gate, int depositPercent = 50, bool sampleRequired = false)
        {
            var order = new OrderBuilder()
                .WithClientId(Client.Id)
                .WithActorId(Fm.Id)
                .WithDeadline(DateOnly.FromDateTime(BaseNow.DateTime).AddDays(7))
                .WithLines(new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "sheet", 100m)) // total 10,000
                .Build();
            order.Update(
                Client.Id,
                order.Title,
                order.Specifications,
                order.Deadline,
                order.Priority,
                PaymentTerms.Deposit,
                depositPercent,
                gate,
                sampleRequired,
                [new OrderLineInput(OrderLineKind.Print, "Flyers", 100m, "sheet", 100m)],
                0m);
            Orders.Orders.Add(order);
            return order;
        }

        public void SeedPayment(Order order, decimal amount)
        {
            var payment = Payment.CreateReceipt(
                order.Id,
                amount,
                order.TotalAmount,
                PaymentMethod.Cash,
                "RCPT-DEP",
                null,
                null,
                BaseNow,
                null,
                Accountant.Id,
                BaseNow).Value;
            Billing.Payments.Add(payment);
        }

        public StoredFile SeedFile(Guid orderId)
        {
            var file = StoredFile.Create("proof.png", "image/png", 1024, $"uploads/{Guid.CreateVersion7()}.png", null, Designer.Id, BaseNow, orderId).Value;
            Files.Files.Add(file);
            return file;
        }

        public THandler CreateHandler<THandler>(ICurrentUser currentUser)
        {
            var deps = new object[]
            {
                currentUser,
                Orders,
                Files,
                Tickets,
                Billing,
                Uow,
                Clock,
                DepositPolicy,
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
    }

    [Fact]
    public async Task BeforeDesign_UnpaidDeposit_BlocksStartDesignInMutationResponse()
    {
        var fx = new Fixture();
        var order = fx.SeedOrder(DepositGate.BeforeDesign, depositPercent: 50);
        order.Apply("hold", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Reason: "Wait")).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<ResumeOrderHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new ResumeOrderCommand(order.Id, "Resume", null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        result.Value.AllowedActions.ShouldNotContain("start-design");
        result.Value.BlockedActions.ShouldContain(b => b.Action == "start-design" && b.Code == "ORDER_DEPOSIT_NOT_RECEIVED");
    }

    [Fact]
    public async Task BeforeDesign_PaidDeposit_AllowsStartDesignInMutationResponse()
    {
        var fx = new Fixture();
        var order = fx.SeedOrder(DepositGate.BeforeDesign, depositPercent: 50);
        fx.SeedPayment(order, 5_000m);
        order.Apply("hold", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Reason: "Wait")).IsSuccess.ShouldBeTrue();

        var handler = fx.CreateHandler<ResumeOrderHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new ResumeOrderCommand(order.Id, "Resume", null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        result.Value.AllowedActions.ShouldContain("start-design");
        result.Value.BlockedActions.ShouldNotContain(b => b.Action == "start-design" && b.Code == "ORDER_DEPOSIT_NOT_RECEIVED");
    }

    [Fact]
    public async Task BeforeProduction_UnpaidDeposit_BlocksAuthorizeMassProductionInMutationResponse()
    {
        var fx = new Fixture();
        var order = fx.SeedOrder(DepositGate.BeforeProduction, depositPercent: 50, sampleRequired: false);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.SetMaterialStatus(MaterialStatus.Ready);

        var handler = fx.CreateHandler<SkipSampleHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new SkipSampleCommand(order.Id, "Skip sample", null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        result.Value.AllowedActions.ShouldNotContain("authorize-mass-production");
        result.Value.BlockedActions.ShouldContain(b => b.Action == "authorize-mass-production" && b.Code == "ORDER_DEPOSIT_NOT_RECEIVED");
    }

    [Fact]
    public async Task BeforeProduction_PaidDeposit_AllowsAuthorizeMassProductionInMutationResponse()
    {
        var fx = new Fixture();
        var order = fx.SeedOrder(DepositGate.BeforeProduction, depositPercent: 50, sampleRequired: false);
        fx.SeedPayment(order, 5_000m);
        order.Apply("start-design", new OrderActionContext(Role.SecondManager, fx.Sm.Id, BaseNow, DesignerId: fx.Designer.Id, DepositSatisfied: true)).IsSuccess.ShouldBeTrue();
        var file = fx.SeedFile(order.Id);
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, fx.Designer.Id, BaseNow, FileIds: [file.Id])).IsSuccess.ShouldBeTrue();
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, ShareChannel: ShareChannel.WhatsApp)).IsSuccess.ShouldBeTrue();
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fx.Fm.Id, BaseNow, Decision: ClientDecision.Approved, ClientContact: "Client")).IsSuccess.ShouldBeTrue();
        order.SetMaterialStatus(MaterialStatus.Ready);

        var handler = fx.CreateHandler<SkipSampleHandler>(fx.As(fx.Sm));
        var result = await handler.HandleAsync(new SkipSampleCommand(order.Id, "Skip sample", null));

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        result.Value.AllowedActions.ShouldContain("authorize-mass-production");
        result.Value.BlockedActions.ShouldNotContain(b => b.Action == "authorize-mass-production" && b.Code == "ORDER_DEPOSIT_NOT_RECEIVED");
    }
}
