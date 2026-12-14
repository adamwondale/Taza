using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Taza.Api.Endpoints;

namespace Taza.Application.Tests.Endpoints;

[Trait("Phase", "P00")]
public sealed class TestEndpointRegistrationTests
{
    [Fact]
    public void MapTestEndpoints_InProductionEnvironment_RegistersNothing()
    {
        // UT-00-03
        var app = WebApplication.CreateBuilder().Build();
        var env = new StubHostEnvironment(Environments.Production);

        app.MapTestSupportEndpoints(env);

        var routes = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(e => e.RoutePattern.RawText ?? string.Empty)
            .ToList();

        routes.ShouldNotContain(r => r.StartsWith("/api/test", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MapTestEndpoints_InTestingEnvironment_RegistersReset()
    {
        // UT-00-04
        var app = WebApplication.CreateBuilder().Build();
        var env = new StubHostEnvironment("Testing");

        app.MapTestSupportEndpoints(env);

        var resetEndpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .FirstOrDefault(e =>
                string.Equals(e.RoutePattern.RawText, "/api/test/reset", StringComparison.OrdinalIgnoreCase));

        resetEndpoint.ShouldNotBeNull();
        var methods = resetEndpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
        methods.ShouldNotBeNull();
        methods.ShouldContain("POST");
    }

    [Fact]
    [Trait("Phase", "P01")]
    public void MapTestEndpoints_InTestingEnvironment_RegistersClock()
    {
        var app = WebApplication.CreateBuilder().Build();

        app.MapTestSupportEndpoints(new StubHostEnvironment("Testing"));

        var clock = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == "/api/test/clock");
        clock.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.ShouldContain("POST");
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "Taza.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
