using Taza.Application.Common.Auth;
using Taza.Application.Common.Interfaces;
using Taza.Application.Common.Models;
using Taza.Domain.Common;

namespace Taza.Application.Features.Audit;

public sealed record ListAuditLogsQuery(
    string? EntityName = null,
    string? EntityId = null,
    Guid? UserId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int Page = 1,
    int PageSize = 50);

public sealed class ListAuditLogsHandler(
    IAuditRepository auditRepository,
    ICurrentUser currentUser)
{
    public async Task<Result<PagedResult<AuditLogDto>>> HandleAsync(
        ListAuditLogsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(Permissions.AuditView))
        {
            return Result.Failure<PagedResult<AuditLogDto>>(new DomainError(
                "AUTH_FORBIDDEN",
                "Only Second Manager can view the audit log."));
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var (items, total) = await auditRepository.ListAsync(
            new AuditLogFilter(
                query.EntityName,
                query.EntityId,
                query.UserId,
                query.From,
                query.To,
                page,
                pageSize),
            cancellationToken);

        return Result.Success(new PagedResult<AuditLogDto>(items, total));
    }
}
