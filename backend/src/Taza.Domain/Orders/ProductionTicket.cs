using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Domain.Orders;

public sealed class ProductionTicket
{
    public const int PauseReasonMaxLength = 512;
    public const int NotesMaxLength = 1024;

    private ProductionTicket()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid OrderLineId { get; private set; }

    public ProductionTicketType Type { get; private set; }

    public int Floor { get; private set; }

    public decimal TargetQty { get; private set; }

    public ProductionTicketStatus Status { get; private set; }

    public string? PauseReason { get; private set; }

    public List<Guid> AssignedUserIds { get; private set; } = [];

    public List<Guid> PhotoFileIds { get; private set; } = [];

    public string? Notes { get; private set; }

    public int Revision { get; private set; }

    public DateTimeOffset? ReadyAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int RowVersion { get; private set; }

    public static Result<ProductionTicket> CreateSample(
        Guid orderId,
        Guid orderLineId,
        int floor,
        DateTimeOffset at,
        string? notes = null,
        int revision = 0)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (orderLineId == Guid.Empty)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Order line id is required."));
        }

        if (floor is not (2 or 6))
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Production ticket floor must be 2 or 6."));
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes is not null && normalizedNotes.Length > NotesMaxLength)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                $"Notes must not exceed {NotesMaxLength} characters."));
        }

        return Result.Success(new ProductionTicket
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            OrderLineId = orderLineId,
            Type = ProductionTicketType.Sample,
            Floor = floor,
            TargetQty = 1m,
            Status = ProductionTicketStatus.Queued,
            PauseReason = null,
            AssignedUserIds = [],
            PhotoFileIds = [],
            Notes = normalizedNotes,
            Revision = revision,
            ReadyAt = null,
            CreatedAt = at,
            UpdatedAt = at,
            RowVersion = 1,
        });
    }

    public static Result<ProductionTicket> CreateMass(
        Guid orderId,
        Guid orderLineId,
        int floor,
        decimal targetQty,
        DateTimeOffset at,
        string? notes = null)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (orderLineId == Guid.Empty)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Order line id is required."));
        }

        if (floor is not (2 or 6))
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Production ticket floor must be 2 or 6."));
        }

        if (targetQty <= 0m)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                "Target quantity must be greater than zero."));
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes is not null && normalizedNotes.Length > NotesMaxLength)
        {
            return Result.Failure<ProductionTicket>(new DomainError(
                "VALIDATION_FAILED",
                $"Notes must not exceed {NotesMaxLength} characters."));
        }

        return Result.Success(new ProductionTicket
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            OrderLineId = orderLineId,
            Type = ProductionTicketType.Mass,
            Floor = floor,
            TargetQty = targetQty,
            Status = ProductionTicketStatus.Queued,
            PauseReason = null,
            AssignedUserIds = [],
            PhotoFileIds = [],
            Notes = normalizedNotes,
            Revision = 0,
            ReadyAt = null,
            CreatedAt = at,
            UpdatedAt = at,
            RowVersion = 1,
        });
    }

    public Result Assign(IReadOnlyList<Guid> userIds, DateTimeOffset at)
    {
        if (Status is ProductionTicketStatus.Ready or ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Cannot assign workers to a finished or closed ticket."));
        }

        AssignedUserIds = userIds?
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList() ?? [];
        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result ChangeStatus(ProductionTicketStatus newStatus, string? pauseReason, DateTimeOffset at)
    {
        if (Status is ProductionTicketStatus.Ready or ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Cannot change status of a finished or closed ticket."));
        }

        if (newStatus is ProductionTicketStatus.Ready or ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Use MarkReady, MarkComplete, or CloseOnCancel to finish or close a production ticket."));
        }

        if (newStatus == ProductionTicketStatus.Paused)
        {
            var normalizedReason = pauseReason?.Trim() ?? string.Empty;
            if (normalizedReason.Length == 0)
            {
                return Result.Failure(new DomainError(
                    "ORDER_REASON_REQUIRED",
                    "A reason is required to pause a production ticket."));
            }

            if (normalizedReason.Length > PauseReasonMaxLength)
            {
                return Result.Failure(new DomainError(
                    "VALIDATION_FAILED",
                    $"Pause reason must not exceed {PauseReasonMaxLength} characters."));
            }

            PauseReason = normalizedReason;
        }
        else
        {
            PauseReason = null;
        }

        Status = newStatus;
        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result AddPhotos(IReadOnlyList<Guid> fileIds, DateTimeOffset at)
    {
        if (Status is ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Cannot add photos to a completed or closed ticket."));
        }

        var validIds = fileIds?
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList() ?? [];

        if (validIds.Count == 0)
        {
            return Result.Failure(new DomainError(
                "VALIDATION_FAILED",
                "At least one photo file id is required."));
        }

        foreach (var id in validIds)
        {
            if (!PhotoFileIds.Contains(id))
            {
                PhotoFileIds.Add(id);
            }
        }

        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result MarkReady(DateTimeOffset at)
    {
        if (Status is ProductionTicketStatus.Ready or ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Production ticket is already finished or closed."));
        }

        if (PhotoFileIds.Count == 0)
        {
            return Result.Failure(new DomainError(
                "ORDER_SAMPLE_PHOTO_REQUIRED",
                "At least one sample photo is required before marking the ticket ready."));
        }

        Status = ProductionTicketStatus.Ready;
        PauseReason = null;
        ReadyAt = at;
        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result MarkComplete(DateTimeOffset at)
    {
        if (Type != ProductionTicketType.Mass || Status is ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Only an active mass production ticket can be marked complete."));
        }

        Status = ProductionTicketStatus.Completed;
        PauseReason = null;
        ReadyAt = at;
        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result CloseOnCancel(DateTimeOffset at, string? reason = null)
    {
        if (Status is ProductionTicketStatus.Ready or ProductionTicketStatus.Completed or ProductionTicketStatus.Closed)
        {
            return Result.Success();
        }

        Status = ProductionTicketStatus.Closed;
        PauseReason = string.IsNullOrWhiteSpace(reason) ? "Order cancelled" : reason.Trim();
        UpdatedAt = at;
        RowVersion++;
        return Result.Success();
    }

    public Result EnsureCanComplete(Role role, int? userFloor) => role switch
    {
        Role.SecondManager => Result.Success(),
        Role.PrintLead when Floor == 2 && (userFloor is null || userFloor == 2) => Result.Success(),
        Role.GarmentLead when Floor == 6 && (userFloor is null || userFloor == 6) => Result.Success(),
        _ => Result.Failure(new DomainError(
            "AUTH_FORBIDDEN",
            "User is not permitted to complete this production ticket.")),
    };

    public Result EnsureCanWork(Role role, Guid userId, int? userFloor) => role switch
    {
        Role.SecondManager => Result.Success(),
        Role.PrintLead when Floor == 2 && (userFloor is null || userFloor == 2) => Result.Success(),
        Role.GarmentLead when Floor == 6 && (userFloor is null || userFloor == 6) => Result.Success(),
        Role.PrintOperator when Floor == 2
            && (userFloor is null || userFloor == 2)
            && AssignedUserIds.Contains(userId) => Result.Success(),
        Role.GarmentOperator when Floor == 6
            && (userFloor is null || userFloor == 6)
            && AssignedUserIds.Contains(userId) => Result.Success(),
        _ => Result.Failure(new DomainError(
            "AUTH_FORBIDDEN",
            "User is not permitted to work on this production ticket.")),
    };
}
