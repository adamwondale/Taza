using Taza.Domain.Common;

namespace Taza.Domain.Orders;

public sealed record ProductionSizeProgress(
    string Size,
    decimal TargetQty,
    decimal GoodQty,
    decimal WasteQty,
    bool IsComplete);

public sealed record ProductionOutputProgress(
    decimal TotalGoodQty,
    decimal TotalWasteQty,
    IReadOnlyList<ProductionSizeProgress> Sizes);

public sealed class ProductionOutput
{
    public const int SizeMaxLength = 32;
    public const int NotesMaxLength = 512;

    private ProductionOutput()
    {
    }

    public Guid Id { get; private set; }

    public Guid TicketId { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal GoodQty { get; private set; }

    public decimal WasteQty { get; private set; }

    public string? Size { get; private set; }

    public string? Notes { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<ProductionOutput> Create(
        Guid ticketId,
        DateOnly date,
        decimal goodQty,
        decimal wasteQty,
        Guid recordedByUserId,
        DateTimeOffset createdAt,
        string? size = null,
        string? notes = null)
    {
        if (ticketId == Guid.Empty)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                "Ticket id is required."));
        }

        if (recordedByUserId == Guid.Empty)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                "Recorded by user id is required."));
        }

        if (goodQty < 0m)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                "Good quantity cannot be negative."));
        }

        if (wasteQty < 0m)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                "Waste quantity cannot be negative."));
        }

        var normalizedSize = string.IsNullOrWhiteSpace(size) ? null : size.Trim();
        if (normalizedSize is not null && normalizedSize.Length > SizeMaxLength)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                $"Size must not exceed {SizeMaxLength} characters."));
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalizedNotes is not null && normalizedNotes.Length > NotesMaxLength)
        {
            return Result.Failure<ProductionOutput>(new DomainError(
                "VALIDATION_FAILED",
                $"Notes must not exceed {NotesMaxLength} characters."));
        }

        return Result.Success(new ProductionOutput
        {
            Id = Guid.CreateVersion7(),
            TicketId = ticketId,
            Date = date,
            GoodQty = goodQty,
            WasteQty = wasteQty,
            Size = normalizedSize,
            Notes = normalizedNotes,
            RecordedByUserId = recordedByUserId,
            CreatedAt = createdAt,
        });
    }

    public static ProductionOutputProgress ComputeProgress(
        IReadOnlyList<ProductionOutput> outputs,
        IReadOnlyDictionary<string, decimal>? sizeBreakdown)
    {
        var totalGood = outputs.Sum(o => o.GoodQty);
        var totalWaste = outputs.Sum(o => o.WasteQty);

        if (sizeBreakdown is null || sizeBreakdown.Count == 0)
        {
            return new ProductionOutputProgress(totalGood, totalWaste, []);
        }

        var grouped = outputs
            .Where(o => !string.IsNullOrWhiteSpace(o.Size))
            .GroupBy(o => o.Size!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (Good: g.Sum(o => o.GoodQty), Waste: g.Sum(o => o.WasteQty)),
                StringComparer.OrdinalIgnoreCase);

        var sizes = sizeBreakdown
            .Select(entry =>
            {
                var (good, waste) = grouped.GetValueOrDefault(entry.Key, (0m, 0m));
                return new ProductionSizeProgress(
                    entry.Key,
                    entry.Value,
                    good,
                    waste,
                    good >= entry.Value);
            })
            .ToList();

        return new ProductionOutputProgress(totalGood, totalWaste, sizes);
    }
}
