using Taza.Api.Errors;
using Taza.Application.Features.Notifications;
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
        group.MapPost("/telegram-link", CreateTelegramLinkAsync)
            .WithName("CreateTelegramLink")
            .Produces<TelegramLinkResponse>();
        group.MapDelete("/telegram-link", UnlinkTelegramAsync)
            .WithName("UnlinkTelegram")
            .Produces<MeDto>();
        group.MapPatch("/notification-settings", UpdateNotificationSettingsAsync)
            .WithName("UpdateNotificationSettings")
            .Produces<MeDto>()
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

    private static async Task<IResult> CreateTelegramLinkAsync(
        CreateTelegramLinkHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UnlinkTelegramAsync(
        UnlinkTelegramHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateNotificationSettingsAsync(
        UpdateNotificationSettingsRequest request,
        UpdateNotificationSettingsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }
}
