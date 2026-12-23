using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Application.Features.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Common;

namespace Taza.Application.Features.Clients;

internal static class ClientErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to access clients.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "Client was not found.");
}

public sealed class CreateClientHandler(
    ICurrentUser currentUser,
    IClientRepository clients,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    private static readonly CreateClientValidator Validator = new();

    public async Task<Result<ClientDto>> HandleAsync(
        CreateClientCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsManage))
        {
            return Result.Failure<ClientDto>(ClientErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ClientDto>(ValidationErrors.From(validation));
        }

        var created = Client.Create(
            command.Name,
            command.Type,
            command.Phones,
            command.ContactPerson,
            command.Telegram,
            command.WhatsApp,
            command.Email,
            command.Address,
            command.Tin,
            command.CreditLimit,
            command.Notes,
            timeProvider.GetUtcNow());

        if (!created.IsSuccess)
        {
            return Result.Failure<ClientDto>(created.Error!);
        }

        await unitOfWork.WithTransactionAsync(async ct =>
        {
            await clients.AddAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        return Result.Success(ClientDto.From(created.Value));
    }
}

public sealed class UpdateClientHandler(
    ICurrentUser currentUser,
    IClientRepository clients,
    IUnitOfWork unitOfWork)
{
    private static readonly UpdateClientValidator Validator = new();

    public async Task<Result<ClientDto>> HandleAsync(
        UpdateClientCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsManage))
        {
            return Result.Failure<ClientDto>(ClientErrors.Forbidden);
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<ClientDto>(ValidationErrors.From(validation));
        }

        return await unitOfWork.WithTransactionAsync(async ct =>
        {
            var client = await clients.FindByIdAsync(command.Id, ct);
            if (client is null)
            {
                return Result.Failure<ClientDto>(ClientErrors.NotFound);
            }

            var updated = client.Update(
                command.Name,
                command.Type,
                command.Phones,
                command.ContactPerson,
                command.Telegram,
                command.WhatsApp,
                command.Email,
                command.Address,
                command.Tin,
                command.CreditLimit,
                command.Notes);

            if (!updated.IsSuccess)
            {
                return Result.Failure<ClientDto>(updated.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(ClientDto.From(client));
        }, cancellationToken);
    }
}

public sealed class ListClientsHandler(ICurrentUser currentUser, IClientRepository clients)
{
    public async Task<Result<PagedResult<ClientDto>>> HandleAsync(
        ListClientsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsView))
        {
            return Result.Failure<PagedResult<ClientDto>>(ClientErrors.Forbidden);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (items, total) = await clients.ListAsync(query.Query, query.Type, page, pageSize, cancellationToken);
        return Result.Success(new PagedResult<ClientDto>(items.Select(ClientDto.From).ToList(), total));
    }
}

public sealed class GetClientHandler(
    ICurrentUser currentUser,
    IClientRepository clients,
    IBillingRepository billing)
{
    public async Task<Result<ClientDetailDto>> HandleAsync(
        GetClientQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsView))
        {
            return Result.Failure<ClientDetailDto>(ClientErrors.Forbidden);
        }

        var client = await clients.FindByIdAsync(query.Id, cancellationToken);
        if (client is null)
        {
            return Result.Failure<ClientDetailDto>(ClientErrors.NotFound);
        }

        var summary = await billing.GetClientBalanceSummaryAsync(client.Id, cancellationToken);
        return Result.Success(ClientDetailDto.From(
            client,
            totalBilled: summary.TotalBilled,
            totalPaid: summary.TotalPaid,
            outstanding: summary.Outstanding,
            creditExposure: summary.CreditExposure));
    }
}

public sealed class CheckDuplicateClientHandler(ICurrentUser currentUser, DuplicateClientChecker checker)
{
    public async Task<Result<CheckDuplicateClientResult>> HandleAsync(
        CheckDuplicateClientCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.ClientsManage))
        {
            return Result.Failure<CheckDuplicateClientResult>(ClientErrors.Forbidden);
        }

        var duplicates = await checker.CheckAsync(
            command.Phones,
            command.Tin,
            command.ExcludeClientId,
            cancellationToken);

        return Result.Success(new CheckDuplicateClientResult(duplicates));
    }
}
