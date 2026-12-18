using Taza.Domain.Clients;
using Taza.Domain.Common;

namespace Taza.Domain.Inventory;

public sealed class Supplier
{
    private Supplier()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Phone { get; private set; }

    public string? ItemsNote { get; private set; }

    public static Result<Supplier> Create(string name, string? phone = null, string? itemsNote = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<Supplier>(new DomainError("VALIDATION_FAILED", "Supplier name is required."));
        }

        string? trimmedPhone = null;
        if (!string.IsNullOrWhiteSpace(phone))
        {
            if (!PhoneNormalizer.IsValidEthiopian(phone))
            {
                return Result.Failure<Supplier>(new DomainError("VALIDATION_FAILED", "Invalid Ethiopian phone number format."));
            }

            trimmedPhone = phone.Trim();
        }

        return Result.Success(new Supplier
        {
            Id = Guid.CreateVersion7(),
            Name = name.Trim(),
            Phone = trimmedPhone,
            ItemsNote = string.IsNullOrWhiteSpace(itemsNote) ? null : itemsNote.Trim(),
        });
    }
}
