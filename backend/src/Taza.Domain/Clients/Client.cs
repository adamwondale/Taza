using Taza.Domain.Common;

namespace Taza.Domain.Clients;

public sealed class Client
{
    private Client()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public ClientType Type { get; private set; }

    public string? ContactPerson { get; private set; }

    public List<string> Phones { get; private set; } = [];

    public List<string> NormalizedPhones { get; private set; } = [];

    public string PhonesSearch { get; private set; } = string.Empty;

    public string? Telegram { get; private set; }

    public string? WhatsApp { get; private set; }

    public string? Email { get; private set; }

    public string? Address { get; private set; }

    public string? Tin { get; private set; }

    public decimal? CreditLimit { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<Client> Create(
        string name,
        ClientType type,
        IReadOnlyList<string> phones,
        string? contactPerson = null,
        string? telegram = null,
        string? whatsApp = null,
        string? email = null,
        string? address = null,
        string? tin = null,
        decimal? creditLimit = null,
        string? notes = null,
        DateTimeOffset? createdAt = null)
    {
        var client = new Client
        {
            Id = Guid.CreateVersion7(),
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
        };

        var apply = client.Apply(
            name, type, phones, contactPerson, telegram, whatsApp, email, address, tin, creditLimit, notes);
        return apply.IsSuccess ? Result.Success(client) : Result.Failure<Client>(apply.Error!);
    }

    public Result Update(
        string name,
        ClientType type,
        IReadOnlyList<string> phones,
        string? contactPerson = null,
        string? telegram = null,
        string? whatsApp = null,
        string? email = null,
        string? address = null,
        string? tin = null,
        decimal? creditLimit = null,
        string? notes = null) =>
        Apply(name, type, phones, contactPerson, telegram, whatsApp, email, address, tin, creditLimit, notes);

    private Result Apply(
        string name,
        ClientType type,
        IReadOnlyList<string> phones,
        string? contactPerson,
        string? telegram,
        string? whatsApp,
        string? email,
        string? address,
        string? tin,
        decimal? creditLimit,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Client name is required."));
        }

        if (phones.Count == 0)
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "At least one phone number is required."));
        }

        var rawPhones = new List<string>(phones.Count);
        var normalizedPhones = new List<string>(phones.Count);
        foreach (var raw in phones)
        {
            var normalized = PhoneNormalizer.Normalize(raw);
            if (normalized is null)
            {
                return Result.Failure(new DomainError("VALIDATION_FAILED", "Invalid Ethiopian phone number format."));
            }

            rawPhones.Add(raw.Trim());
            if (!normalizedPhones.Contains(normalized, StringComparer.Ordinal))
            {
                normalizedPhones.Add(normalized);
            }
        }

        if (creditLimit is < 0m)
        {
            return Result.Failure(new DomainError("VALIDATION_FAILED", "Credit limit cannot be negative."));
        }

        Name = name.Trim();
        Type = type;
        ContactPerson = NormalizeOptional(contactPerson);
        Phones = rawPhones;
        NormalizedPhones = normalizedPhones;
        PhonesSearch = string.Join(' ', rawPhones.Concat(normalizedPhones).Distinct(StringComparer.Ordinal));
        Telegram = NormalizeOptional(telegram);
        WhatsApp = NormalizeOptional(whatsApp);
        Email = NormalizeOptional(email);
        Address = NormalizeOptional(address);
        Tin = NormalizeOptional(tin);
        CreditLimit = creditLimit;
        Notes = NormalizeOptional(notes);

        return Result.Success();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
