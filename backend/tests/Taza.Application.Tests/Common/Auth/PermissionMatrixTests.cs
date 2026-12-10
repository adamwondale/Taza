using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Common.Auth;

[Trait("Phase", "P01")]
public sealed class PermissionMatrixTests
{
    [Fact]
    public void SecondManager_HasAuthorizeProductionPermission()
    {
        // UT-01-01
        PermissionMatrix.HasPermission(Role.SecondManager, Permissions.OrdersAuthorizeProduction)
            .ShouldBeTrue();
    }

    [Fact]
    public void FirstManager_LacksAuthorizeProductionPermission()
    {
        // UT-01-02
        PermissionMatrix.HasPermission(Role.FirstManager, Permissions.OrdersAuthorizeProduction)
            .ShouldBeFalse();
    }

    [Fact]
    public void FloorAndDesignerRoles_LackPricesView()
    {
        // UT-01-03
        var roles = new[]
        {
            Role.Designer,
            Role.PrintLead,
            Role.PrintOperator,
            Role.GarmentLead,
            Role.GarmentOperator,
            Role.SystemAdmin,
        };

        foreach (var role in roles)
        {
            PermissionMatrix.HasPermission(role, Permissions.PricesView)
                .ShouldBeFalse($"{role} must not see prices");
        }
    }

    [Fact]
    public void Accountant_HasPaymentsRecordAndPricesView()
    {
        // UT-01-04
        PermissionMatrix.HasPermission(Role.Accountant, Permissions.PaymentsRecord).ShouldBeTrue();
        PermissionMatrix.HasPermission(Role.Accountant, Permissions.PricesView).ShouldBeTrue();
    }

    [Fact]
    public void OnlySecondManagerAndAdmin_HaveUsersManage()
    {
        // UT-01-05
        var rolesWithManage = PermissionMatrix.RolesWith(Permissions.UsersManage);

        rolesWithManage.SetEquals(new[] { Role.SecondManager, Role.SystemAdmin }).ShouldBeTrue();
    }

    [Fact]
    public void EveryRole_HasAtLeastOnePermission()
    {
        // UT-01-06
        foreach (var role in Enum.GetValues<Role>())
        {
            PermissionMatrix.For(role).Count.ShouldBeGreaterThanOrEqualTo(1, $"{role} needs at least one permission");
        }
    }

    [Fact]
    public void All_ContainsEveryPermissionStringExactlyOnce()
    {
        Permissions.All.Count.ShouldBe(38);
        Permissions.All.Distinct(StringComparer.Ordinal).Count().ShouldBe(Permissions.All.Count);
    }
}
