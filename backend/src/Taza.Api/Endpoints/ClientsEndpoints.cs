using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Clients;
using Taza.Domain.Clients;

namespace Taza.Api.Endpoints;

public static class ClientsEndpoints
{
    public static IEndpointRouteBuilder MapClientsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/clients");

        group.MapGet("", ListAsync)
            .RequireAuthorization(Permissions.ClientsView)
            .WithName("ListClients")
            .Produces<PagedResult<ClientDto>>();

        group.MapGet("/{id:guid}", GetAsync)
            .RequireAuthorization(Permissions.ClientsView)
            .WithName("GetClient")
            .Produces<ClientDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("", CreateAsync)
            .RequireAuthorization(Permissions.ClientsManage)
            .WithName("CreateClient")
            .Produces<ClientDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .RequireAuthorization(Permissions.ClientsManage)
            .WithName("UpdateClient")
            .Produces<ClientDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/check-duplicate", CheckDuplicateAsync)
            .RequireAuthorization(Permissions.ClientsManage)
            .WithName("CheckDuplicateClient")
            .Produces<CheckDuplicateClientResult>();

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListClientsHandler handler,
        CancellationToken cancellationToken,
        string? q = null,
        ClientType? type = null,
        int page = 1,
        int pageSize = 20)
    {
        var result = await handler.HandleAsync(new ListClientsQuery(q, type, page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> GetAsync(
        Guid id,
        GetClientHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetClientQuery(id), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateAsync(
        CreateClientCommand command,
        CreateClientHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/clients/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateClientRequest request,
        UpdateClientHandler handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateClientCommand(
            id,
            request.Name,
            request.Type,
            request.Phones,
            request.ContactPerson,
            request.Telegram,
            request.WhatsApp,
            request.Email,
            request.Address,
            request.Tin,
            request.CreditLimit,
            request.Notes);

        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CheckDuplicateAsync(
        CheckDuplicateClientCommand command,
        CheckDuplicateClientHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record UpdateClientRequest(
        string Name,
        ClientType Type,
        IReadOnlyList<string> Phones,
        string? ContactPerson = null,
        string? Telegram = null,
        string? WhatsApp = null,
        string? Email = null,
        string? Address = null,
        string? Tin = null,
        decimal? CreditLimit = null,
        string? Notes = null);
}
