using Taza.Domain.Clients;

namespace Taza.Application.Features.Clients;

public sealed record CreateClientCommand(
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

public sealed record UpdateClientCommand(
    Guid Id,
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

public sealed record ListClientsQuery(
    string? Query = null,
    ClientType? Type = null,
    int Page = 1,
    int PageSize = 20);

public sealed record GetClientQuery(Guid Id);

public sealed record CheckDuplicateClientCommand(
    IReadOnlyList<string>? Phones = null,
    string? Tin = null,
    Guid? ExcludeClientId = null);
