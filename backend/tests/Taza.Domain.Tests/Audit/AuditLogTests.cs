using System.Reflection;
using Shouldly;
using Taza.Domain.Audit;

namespace Taza.Domain.Tests.Audit;

[Trait("Phase", "P12")]
public sealed class AuditLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Create_AssignsUuidV7_AndPreservesFields()
    {
        var userId = Guid.CreateVersion7();

        var result = AuditLog.Create(
            userId,
            " Order ",
            " 123 ",
            " Modified ",
            """{"title":"Flyers"}""",
            """{"title":"Posters"}""",
            Now);

        result.IsSuccess.ShouldBeTrue();
        var log = result.Value;
        log.Id.ShouldNotBe(Guid.Empty);
        log.Id.Version.ShouldBe(7);
        log.UserId.ShouldBe(userId);
        log.EntityName.ShouldBe("Order");
        log.EntityId.ShouldBe("123");
        log.Action.ShouldBe("Modified");
        log.OldValuesJson.ShouldBe("""{"title":"Flyers"}""");
        log.NewValuesJson.ShouldBe("""{"title":"Posters"}""");
        log.At.ShouldBe(Now);
    }

    [Theory]
    [InlineData("", "1", "Added")]
    [InlineData(" ", "1", "Added")]
    [InlineData("Order", "", "Added")]
    [InlineData("Order", "1", "")]
    [InlineData("Order", "1", "   ")]
    public void Create_RejectsBlankRequiredFields(string entityName, string entityId, string action)
    {
        var result = AuditLog.Create(null, entityName, entityId, action, null, null, Now);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    public void AuditLog_IsSealedAndHasNoPublicSettersOrMutatorMethods()
    {
        var type = typeof(AuditLog);
        type.IsSealed.ShouldBeTrue();

        var publicSetters = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is not null && p.SetMethod.IsPublic)
            .ToList();
        publicSetters.ShouldBeEmpty();

        var publicInstanceMethods = type
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .ToList();
        publicInstanceMethods.ShouldBeEmpty();
    }
}
