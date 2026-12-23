using Taza.Application.Common.Auth;
using Taza.Domain.Clients;

namespace Taza.Application.Features.Clients;

public sealed record ClientDto(
    Guid Id,
    string Name,
    ClientType Type,
    string? ContactPerson,
    IReadOnlyList<string> Phones,
    string? Telegram,
    string? WhatsApp,
    string? Email,
    string? Address,
    string? Tin,
    [property: PriceField] decimal? CreditLimit,
    string? Notes,
    DateTimeOffset CreatedAt)
{
    public static ClientDto From(Client client) => new(
        client.Id,
        client.Name,
        client.Type,
        client.ContactPerson,
        client.Phones,
        client.Telegram,
        client.WhatsApp,
        client.Email,
        client.Address,
        client.Tin,
        client.CreditLimit,
        client.Notes,
        client.CreatedAt);
}

public sealed record ClientOrderSummaryDto(
    Guid Id,
    string OrderNo,
    string Title,
    string Status,
    DateOnly Deadline);

public sealed record ClientDetailDto(
    Guid Id,
    string Name,
    ClientType Type,
    string? ContactPerson,
    IReadOnlyList<string> Phones,
    string? Telegram,
    string? WhatsApp,
    string? Email,
    string? Address,
    string? Tin,
    [property: PriceField] decimal? CreditLimit,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ClientOrderSummaryDto> Orders,
    [property: PriceField] decimal? TotalBilled = null,
    [property: PriceField] decimal? TotalPaid = null,
    [property: PriceField] decimal? Outstanding = null,
    [property: PriceField] decimal? CreditExposure = null)
{
    public static ClientDetailDto From(
        Client client,
        IReadOnlyList<ClientOrderSummaryDto>? orders = null,
        decimal? totalBilled = null,
        decimal? totalPaid = null,
        decimal? outstanding = null,
        decimal? creditExposure = null) => new(
        client.Id,
        client.Name,
        client.Type,
        client.ContactPerson,
        client.Phones,
        client.Telegram,
        client.WhatsApp,
        client.Email,
        client.Address,
        client.Tin,
        client.CreditLimit,
        client.Notes,
        client.CreatedAt,
        orders ?? [],
        totalBilled,
        totalPaid,
        outstanding,
        creditExposure);
}

public sealed record DuplicateClientMatch(Guid Id, string Name, string MatchedOn);

public sealed record CheckDuplicateClientResult(IReadOnlyList<DuplicateClientMatch> Duplicates);
