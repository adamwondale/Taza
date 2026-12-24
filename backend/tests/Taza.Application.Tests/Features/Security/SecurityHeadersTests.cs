using Microsoft.AspNetCore.Http;
using Shouldly;
using Taza.Api.Middleware;

namespace Taza.Application.Tests.Features.Security;

[Trait("Phase", "P13")]
public sealed class SecurityHeadersTests
{
    [Fact]
    public async Task Middleware_AddsCspAndNosniff()
    {
        var context = new DefaultHttpContext();
        var called = false;
        var middleware = new SecurityHeadersMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            enableHsts: false);

        await middleware.InvokeAsync(context);

        called.ShouldBeTrue();
        context.Response.Headers["X-Content-Type-Options"].ToString().ShouldBe("nosniff");
        context.Response.Headers["X-Frame-Options"].ToString().ShouldBe("DENY");
        context.Response.Headers["Referrer-Policy"].ToString().ShouldBe("strict-origin-when-cross-origin");
        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        csp.ShouldContain("frame-ancestors 'none'");
        csp.ShouldContain("style-src 'self' 'unsafe-inline'");
        csp.ShouldContain("connect-src 'self' ws: wss:");
        context.Response.Headers.ContainsKey("Strict-Transport-Security").ShouldBeFalse();
    }

    [Fact]
    public async Task Middleware_WhenHstsEnabled_AddsStrictTransportSecurityHeader()
    {
        var context = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask, enableHsts: true);

        await middleware.InvokeAsync(context);

        context.Response.Headers["Strict-Transport-Security"].ToString()
            .ShouldBe("max-age=31536000; includeSubDomains");
    }
}
