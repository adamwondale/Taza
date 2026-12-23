using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Domain.Audit;
using Taza.Domain.Clients;
using Taza.Domain.Orders;
using Taza.Infrastructure.Auth;
using Taza.Infrastructure.Persistence;
using Taza.Infrastructure.Persistence.Interceptors;

namespace Taza.Application.Tests.Features.Audit;

[Trait("Phase", "P12")]
public sealed class AuditInterceptorTests
{
    [Fact]
    public void UpdatingOrderTitle_WritesOldAndNewValues()
    {
        var actorId = Guid.CreateVersion7();
        var now = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(3));
        var fakeTime = new FakeTimeProvider(now);
        var interceptor = new AuditSaveChangesInterceptor(fakeTime, () => actorId);

        var options = new DbContextOptionsBuilder<TazaDbContext>()
            .UseNpgsql("Host=localhost;Database=taza_audit_unit_test;Username=taza;Password=taza")
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(interceptor)
            .Options;

        using var db = new TazaDbContext(options);

        var client = Client.Create("Test Client", ClientType.Company, ["0911000001"], createdAt: now).Value;
        var order = Order.Create(
            orderNo: "TZ-2026-00001",
            clientId: client.Id,
            title: "Flyers",
            specifications: new OrderSpecifications("Specs"),
            deadline: new DateOnly(2026, 12, 5),
            paymentTerms: PaymentTerms.OnDelivery,
            lines: [new OrderLineInput(OrderLineKind.Print, "Flyer", 100m, "sheet", 10m)],
            actorId: actorId,
            createdAt: now).Value;

        db.Attach(order);
        db.Entry(order).State = EntityState.Unchanged;

        order.Update(
            clientId: client.Id,
            title: "Posters",
            specifications: new OrderSpecifications("Specs"),
            deadline: new DateOnly(2026, 12, 5),
            priority: OrderPriority.Normal,
            paymentTerms: PaymentTerms.OnDelivery,
            depositPercent: 0,
            depositGate: DepositGate.BeforeDesign,
            sampleRequired: false,
            lines: [new OrderLineInput(OrderLineKind.Print, "Flyer", 100m, "sheet", 10m)],
            discount: 0m);

        var entries = interceptor.BuildAuditLogs(db.ChangeTracker, actorId, now);

        var orderEntry = entries.Where(e => e.EntityName == nameof(Order)).ShouldHaveSingleItem();
        orderEntry.Action.ShouldBe("Modified");
        orderEntry.UserId.ShouldBe(actorId);
        orderEntry.OldValuesJson.ShouldNotBeNull();
        orderEntry.NewValuesJson.ShouldNotBeNull();
        orderEntry.OldValuesJson!.ShouldContain("Flyers");
        orderEntry.NewValuesJson!.ShouldContain("Posters");
    }

    [Fact]
    public void SecretProperties_AreRedacted()
    {
        var actorId = Guid.CreateVersion7();
        var now = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(3));
        var fakeTime = new FakeTimeProvider(now);
        var interceptor = new AuditSaveChangesInterceptor(fakeTime, () => actorId);

        var options = new DbContextOptionsBuilder<TazaDbContext>()
            .UseNpgsql("Host=localhost;Database=taza_audit_unit_test;Username=taza;Password=taza")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var db = new TazaDbContext(options);
        var user = new TazaUser
        {
            Id = Guid.CreateVersion7(),
            UserName = "fm",
            Name = "First Manager",
            PasswordHash = "SUPER_SECRET_HASH",
            SecurityStamp = "STAMP_SECRET",
            ConcurrencyStamp = "CONC_SECRET",
        };
        db.Add(user);

        var entries = interceptor.BuildAuditLogs(db.ChangeTracker, actorId, now);
        var userEntry = entries.Where(e => e.EntityName == nameof(TazaUser)).ShouldHaveSingleItem();
        userEntry.NewValuesJson.ShouldNotBeNull();
        userEntry.NewValuesJson!.ShouldNotContain("SUPER_SECRET_HASH");
        userEntry.NewValuesJson!.ShouldNotContain("STAMP_SECRET");
        userEntry.NewValuesJson!.ShouldNotContain("CONC_SECRET");
        userEntry.NewValuesJson!.ShouldContain("[REDACTED]");
    }
}
