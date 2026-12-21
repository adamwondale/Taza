using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed class ClientMaterialReceipt
{
    public const int ConditionNoteMaxLength = 1000;

    private ClientMaterialReceipt()
    {
    }

    public Guid Id { get; private set; }

    public Guid MaterialRequirementId { get; private set; }

    public decimal QtyReceived { get; private set; }

    public Guid ReceivedBy { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public string? ConditionNote { get; private set; }

    public static Result<ClientMaterialReceipt> Create(
        Guid materialRequirementId,
        decimal qtyReceived,
        Guid receivedBy,
        DateTimeOffset receivedAt,
        string? conditionNote)
    {
        if (materialRequirementId == Guid.Empty)
        {
            return Result.Failure<ClientMaterialReceipt>(new DomainError(
                "VALIDATION_FAILED",
                "Material requirement id is required."));
        }

        if (qtyReceived <= 0m)
        {
            return Result.Failure<ClientMaterialReceipt>(new DomainError(
                "VALIDATION_FAILED",
                "Received quantity must be greater than zero."));
        }

        if (receivedBy == Guid.Empty)
        {
            return Result.Failure<ClientMaterialReceipt>(new DomainError(
                "VALIDATION_FAILED",
                "Received by user id is required."));
        }

        var normalizedNote = string.IsNullOrWhiteSpace(conditionNote)
            ? null
            : conditionNote.Trim();

        if (normalizedNote is { Length: > ConditionNoteMaxLength })
        {
            return Result.Failure<ClientMaterialReceipt>(new DomainError(
                "VALIDATION_FAILED",
                $"Condition note must not exceed {ConditionNoteMaxLength} characters."));
        }

        return Result.Success(new ClientMaterialReceipt
        {
            Id = Guid.CreateVersion7(),
            MaterialRequirementId = materialRequirementId,
            QtyReceived = qtyReceived,
            ReceivedBy = receivedBy,
            ReceivedAt = receivedAt,
            ConditionNote = normalizedNote,
        });
    }
}
