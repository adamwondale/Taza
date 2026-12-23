using Taza.Domain.Common;

namespace Taza.Domain.Audit;

public sealed class AuditLog
{
    private AuditLog()
    {
    }

    public Guid Id { get; private set; }

    public Guid? UserId { get; private set; }

    public string EntityName { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public string Action { get; private set; } = string.Empty;

    public string? OldValuesJson { get; private set; }

    public string? NewValuesJson { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static Result<AuditLog> Create(
        Guid? userId,
        string entityName,
        string entityId,
        string action,
        string? oldValuesJson,
        string? newValuesJson,
        DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(entityName))
        {
            return Result.Failure<AuditLog>(
                new DomainError("VALIDATION_FAILED", "Entity name is required."));
        }

        if (string.IsNullOrWhiteSpace(entityId))
        {
            return Result.Failure<AuditLog>(
                new DomainError("VALIDATION_FAILED", "Entity ID is required."));
        }

        if (string.IsNullOrWhiteSpace(action))
        {
            return Result.Failure<AuditLog>(
                new DomainError("VALIDATION_FAILED", "Action is required."));
        }

        return Result.Success(new AuditLog
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            EntityName = entityName.Trim(),
            EntityId = entityId.Trim(),
            Action = action.Trim(),
            OldValuesJson = string.IsNullOrWhiteSpace(oldValuesJson) ? null : oldValuesJson,
            NewValuesJson = string.IsNullOrWhiteSpace(newValuesJson) ? null : newValuesJson,
            At = at,
        });
    }
}
