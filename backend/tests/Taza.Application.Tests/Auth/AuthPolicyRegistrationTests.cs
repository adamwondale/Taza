using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Taza.Api.Auth;
using Taza.Application.Common.Auth;

namespace Taza.Application.Tests.Auth;

[Trait("Phase", "P01")]
public sealed class AuthPolicyRegistrationTests
{
    [Fact]
    public async Task AddTazaAuth_RegistersPolicyForEveryPermissionInMatrix()
    {
        // UT-01-29
        using var services = new ServiceCollection().AddLogging().AddTazaAuth().BuildServiceProvider();
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();

        foreach (var permission in Permissions.All)
        {
            (await policies.GetPolicyAsync(permission)).ShouldNotBeNull();
        }
    }
}
