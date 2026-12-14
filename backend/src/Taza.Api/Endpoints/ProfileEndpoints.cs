using Taza.Api.Errors;
using Taza.Application.Features.Profile;

namespace Taza.Api.Endpoints;

public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/me").RequireAuthorization();
        group.MapGet("", GetAsync).WithName("GetMe").Produces<MeDto>();
        group.MapPatch("", UpdateAsync).WithName("UpdateMe").Produces<MeDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return endpoints;
    }

    private static async Task<IResult> GetAsync(GetMeHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetMeQuery(), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateAsync(
        UpdateMeCommand command,
        UpdateMeHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
