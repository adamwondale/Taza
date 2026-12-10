namespace Taza.Api.Endpoints;

public static class TestSupportEndpoints
{
    public static IEndpointRouteBuilder MapTestSupportEndpoints(
        this IEndpointRouteBuilder endpoints,
        IHostEnvironment environment)
    {
        if (!environment.IsEnvironment("Testing"))
        {
            return endpoints;
        }

        var group = endpoints.MapGroup("/api/test")
            .ExcludeFromDescription()
            .AllowAnonymous();

        group.MapPost("/reset", () => Results.NoContent());

        return endpoints;
    }
}
