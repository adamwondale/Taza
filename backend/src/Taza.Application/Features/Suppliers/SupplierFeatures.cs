using FluentValidation;
using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Common.Models;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Inventory;

namespace Taza.Application.Features.Suppliers;

public sealed record SupplierDto(
    Guid Id,
    string Name,
    string? Phone,
    string? ItemsNote)
{
    public static SupplierDto From(Supplier supplier) => new(
        supplier.Id,
        supplier.Name,
        supplier.Phone,
        supplier.ItemsNote);
}

public interface ISupplierRepository
{
    Task<(IReadOnlyList<Supplier> Items, int Total)> ListAsync(
        string? query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(Supplier supplier, CancellationToken cancellationToken = default);
}

public sealed record CreateSupplierCommand(
    string Name,
    string? Phone = null,
    string? ItemsNote = null);

public sealed record ListSuppliersQuery(
    string? Query = null,
    int Page = 1,
    int PageSize = 20);

public sealed class CreateSupplierValidator : AbstractValidator<CreateSupplierCommand>
{
    public CreateSupplierValidator()
    {
        RuleFor(s => s.Name).NotEmpty().MaximumLength(256);
        RuleFor(s => s.Phone)
            .Must(PhoneNormalizer.IsValidEthiopian)
            .When(s => !string.IsNullOrWhiteSpace(s.Phone))
            .WithMessage("Enter a valid Ethiopian phone number.");
        RuleFor(s => s.ItemsNote).MaximumLength(1000);
    }
}

public sealed class CreateSupplierHandler(
    ICurrentUser currentUser,
    ISupplierRepository suppliers,
    IUnitOfWork unitOfWork)
{
    private static readonly CreateSupplierValidator Validator = new();

    public async Task<Result<SupplierDto>> HandleAsync(
        CreateSupplierCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.SuppliersManage))
        {
            return Result.Failure<SupplierDto>(new DomainError("AUTH_FORBIDDEN", "You do not have permission to manage suppliers."));
        }

        var validation = Validator.Validate(command);
        if (!validation.IsValid)
        {
            return Result.Failure<SupplierDto>(ValidationErrors.From(validation));
        }

        var created = Supplier.Create(command.Name, command.Phone, command.ItemsNote);
        if (!created.IsSuccess)
        {
            return Result.Failure<SupplierDto>(created.Error!);
        }

        await unitOfWork.WithTransactionAsync(async ct =>
        {
            await suppliers.AddAsync(created.Value, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        return Result.Success(SupplierDto.From(created.Value));
    }
}

public sealed class ListSuppliersHandler(
    ICurrentUser currentUser,
    ISupplierRepository suppliers)
{
    public async Task<Result<PagedResult<SupplierDto>>> HandleAsync(
        ListSuppliersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.SuppliersManage))
        {
            return Result.Failure<PagedResult<SupplierDto>>(new DomainError("AUTH_FORBIDDEN", "You do not have permission to manage suppliers."));
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var (items, total) = await suppliers.ListAsync(query.Query, page, pageSize, cancellationToken);
        return Result.Success(new PagedResult<SupplierDto>(items.Select(SupplierDto.From).ToList(), total));
    }
}
