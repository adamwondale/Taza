namespace Taza.Application.Common.Interfaces;

public sealed record AuditLogFilter(
    string? EntityName = null,
    string? EntityId = null,
    Guid? UserId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = 50);

public sealed record AuditLogDto(
    Guid Id,
    Guid? UserId,
    string? UserName,
    string EntityName,
    string EntityId,
    string Action,
    string? OldValuesJson,
    string? NewValuesJson,
    DateTimeOffset At);

public interface IAuditRepository
{
    Task<(IReadOnlyList<AuditLogDto> Items, int Total)> ListAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken = default);
}
