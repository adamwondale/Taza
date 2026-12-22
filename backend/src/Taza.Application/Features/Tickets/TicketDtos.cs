using Taza.Application.Features.Files;
using Taza.Application.Features.Orders;
using Taza.Domain.Orders;

namespace Taza.Application.Features.Tickets;

public sealed record TicketUserDto(Guid Id, string Name);

public sealed record ProductionOutputDto(
    Guid Id,
    Guid TicketId,
    DateOnly Date,
    decimal GoodQty,
    decimal WasteQty,
    string? Size,
    string? Notes,
    Guid RecordedByUserId,
    DateTimeOffset CreatedAt);

public sealed record TicketSizeProgressDto(
    string Size,
    decimal TargetQty,
    decimal GoodQty,
    decimal WasteQty,
    bool IsComplete);

public sealed record TicketMaterialDto(
    Guid Id,
    string Description,
    decimal Quantity,
    string Unit,
    MaterialSource Source,
    MaterialStage Stage,
    decimal ReservedQty,
    decimal IssuedQty);

public sealed record TicketSummaryDto(
    Guid Id,
    Guid OrderId,
    Guid OrderLineId,
    ProductionTicketType Type,
    int Floor,
    decimal TargetQty,
    ProductionTicketStatus Status,
    string? PauseReason,
    string? Notes,
    int Revision,
    IReadOnlyList<TicketUserDto> AssignedUsers,
    IReadOnlyList<StoredFileSummaryDto> SamplePhotos,
    DateTimeOffset? ReadyAt,
    DateTimeOffset CreatedAt,
    int RowVersion,
    decimal GoodQty = 0m,
    decimal WasteQty = 0m,
    IReadOnlyList<TicketSizeProgressDto>? SizeProgress = null,
    IReadOnlyList<ProductionOutputDto>? Outputs = null);

/// <summary>
/// Strictly zero-money production ticket DTO for floor workflows.
/// Never include price, cost, amount, total, subtotal, discount, or credit fields.
/// </summary>
public sealed record TicketDto(
    Guid Id,
    Guid OrderId,
    Guid OrderLineId,
    string OrderNo,
    string OrderTitle,
    string ClientName,
    ProductionTicketType Type,
    int Floor,
    decimal TargetQty,
    string LineDescription,
    decimal LineQuantity,
    string LineUnit,
    IReadOnlyDictionary<string, decimal>? SizeBreakdown,
    OrderSpecificationsDto Specifications,
    DateOnly Deadline,
    OrderPriority Priority,
    ProductionTicketStatus Status,
    string? PauseReason,
    string? Notes,
    int Revision,
    IReadOnlyList<Guid> AssignedUserIds,
    IReadOnlyList<TicketUserDto> AssignedUsers,
    Guid? ApprovedProofThumbnailFileId,
    IReadOnlyList<StoredFileSummaryDto> ApprovedProofFiles,
    IReadOnlyList<StoredFileSummaryDto> SamplePhotos,
    IReadOnlyList<TicketMaterialDto> Materials,
    DateTimeOffset? ReadyAt,
    DateTimeOffset CreatedAt,
    int RowVersion,
    decimal GoodQty = 0m,
    decimal WasteQty = 0m,
    IReadOnlyList<TicketSizeProgressDto>? SizeProgress = null,
    IReadOnlyList<ProductionOutputDto>? Outputs = null);

public static class TicketDtoMapper
{
    public static TicketSummaryDto ToSummaryDto(
        ProductionTicket ticket,
        IReadOnlyDictionary<Guid, string> userNames,
        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById)
    {
        var assignedUsers = ticket.AssignedUserIds
            .Select(id => new TicketUserDto(id, userNames.TryGetValue(id, out var name) ? name : string.Empty))
            .ToList();

        var samplePhotos = ResolveFiles(ticket.PhotoFileIds, filesById);

        return new TicketSummaryDto(
            ticket.Id,
            ticket.OrderId,
            ticket.OrderLineId,
            ticket.Type,
            ticket.Floor,
            ticket.TargetQty,
            ticket.Status,
            ticket.PauseReason,
            ticket.Notes,
            ticket.Revision,
            assignedUsers,
            samplePhotos,
            ticket.ReadyAt,
            ticket.CreatedAt,
            ticket.RowVersion);
    }

    public static TicketDto ToDto(
        ProductionTicket ticket,
        Order order,
        OrderLine line,
        string clientName,
        IReadOnlyDictionary<Guid, string> userNames,
        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById,
        IReadOnlyList<MaterialRequirement> orderMaterials,
        IReadOnlyList<ProductionOutput>? outputs = null)
    {
        var assignedUsers = ticket.AssignedUserIds
            .Select(id => new TicketUserDto(id, userNames.TryGetValue(id, out var name) ? name : string.Empty))
            .ToList();

        var approvedProof = order.Proofs
            .Where(p => p.IsApproved)
            .OrderByDescending(p => p.Version)
            .FirstOrDefault();

        var approvedProofFiles = approvedProof is not null
            ? ResolveFiles(approvedProof.FileIds, filesById)
            : [];

        var approvedProofThumbnailFileId = approvedProofFiles
            .FirstOrDefault(f => f.HasThumbnail)?.Id
            ?? approvedProofFiles.FirstOrDefault()?.Id;

        var samplePhotos = ResolveFiles(ticket.PhotoFileIds, filesById);

        var ticketMaterials = orderMaterials
            .Where(m => m.OrderLineId == ticket.OrderLineId || m.OrderLineId is null)
            .Select(m => new TicketMaterialDto(
                m.Id,
                m.Description,
                m.Quantity,
                m.Unit,
                m.Source,
                m.Stage,
                m.ReservedQty,
                m.IssuedQty))
            .ToList();

        var ticketOutputs = outputs ?? [];
        var progress = ProductionOutput.ComputeProgress(ticketOutputs, line.SizeBreakdown);
        var outputDtos = ticketOutputs
            .OrderByDescending(o => o.Date)
            .ThenByDescending(o => o.CreatedAt)
            .Select(o => new ProductionOutputDto(
                o.Id,
                o.TicketId,
                o.Date,
                o.GoodQty,
                o.WasteQty,
                o.Size,
                o.Notes,
                o.RecordedByUserId,
                o.CreatedAt))
            .ToList();
        var sizeProgressDtos = progress.Sizes
            .Select(s => new TicketSizeProgressDto(
                s.Size,
                s.TargetQty,
                s.GoodQty,
                s.WasteQty,
                s.IsComplete))
            .ToList();

        return new TicketDto(
            ticket.Id,
            ticket.OrderId,
            ticket.OrderLineId,
            order.OrderNo,
            order.Title,
            clientName,
            ticket.Type,
            ticket.Floor,
            ticket.TargetQty,
            line.Description,
            line.Quantity,
            line.Unit,
            line.SizeBreakdown,
            OrderSpecificationsDto.From(order.Specifications),
            order.Deadline,
            order.Priority,
            ticket.Status,
            ticket.PauseReason,
            ticket.Notes,
            ticket.Revision,
            ticket.AssignedUserIds.ToList(),
            assignedUsers,
            approvedProofThumbnailFileId,
            approvedProofFiles,
            samplePhotos,
            ticketMaterials,
            ticket.ReadyAt,
            ticket.CreatedAt,
            ticket.RowVersion,
            progress.TotalGoodQty,
            progress.TotalWasteQty,
            sizeProgressDtos,
            outputDtos);
    }

    private static List<StoredFileSummaryDto> ResolveFiles(
        IEnumerable<Guid> fileIds,
        IReadOnlyDictionary<Guid, StoredFileSummaryDto>? filesById) =>
        fileIds
            .Select(id => filesById is not null && filesById.TryGetValue(id, out var summary)
                ? summary
                : new StoredFileSummaryDto(id, id.ToString(), "application/octet-stream", 0, false))
            .ToList();
}
