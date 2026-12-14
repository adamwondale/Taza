using Taza.Api.Errors;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Models;
using Taza.Application.Features.Users;
using Taza.Domain.Users;

namespace Taza.Api.Endpoints;

public static class UsersEndpoints
{
    public static IEndpointRouteBuilder MapUsersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/users").RequireAuthorization(Permissions.UsersManage);
        group.MapGet("", ListAsync)
            .WithName("ListUsers")
            .Produces<PagedResult<UserDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPost("", CreateAsync)
            .WithName("CreateUser")
            .Produces<UserDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPatch("/{id:guid}", UpdateAsync)
            .WithName("UpdateUser")
            .Produces<UserDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/{id:guid}/deactivate", DeactivateAsync)
            .WithName("DeactivateUser")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/{id:guid}/reset-password", ResetPasswordAsync)
            .WithName("ResetUserPassword")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> ListAsync(
        ListUsersHandler handler,
        CancellationToken cancellationToken,
        string? q = null,
        Role? role = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = 25)
    {
        var result = await handler.HandleAsync(new ListUsersQuery(q, role, isActive, page, pageSize), cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> CreateAsync(
        CreateUserCommand command,
        CreateUserHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess
            ? Results.Created($"/api/users/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        UpdateUserHandler handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateUserCommand(id, request.Name, request.Role, request.Floor, request.Phone, request.IsActive);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsSuccess ? Results.Ok(result.Value) : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> DeactivateAsync(Guid id, DeactivateUserHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new DeactivateUserCommand(id), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> ResetPasswordAsync(
        Guid id,
        ResetPasswordRequest request,
        ResetPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ResetPasswordCommand(id, request.NewPassword), cancellationToken);
        return result.IsSuccess ? Results.NoContent() : ProblemDetailsMapper.ToResult(result.Error!);
    }

    public sealed record UpdateUserRequest(
        string? Name = null,
        Role? Role = null,
        int? Floor = null,
        string? Phone = null,
        bool? IsActive = null);

    public sealed record ResetPasswordRequest(string NewPassword);
}
