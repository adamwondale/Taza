using Taza.Domain.Orders;

namespace Taza.Application.Features.Orders;

public sealed record OrderLineInputDto(
    OrderLineKind Kind,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    IReadOnlyDictionary<string, decimal>? SizeBreakdown = null);

public sealed record OrderSpecificationsDto(
    string? Description = null,
    IReadOnlyList<Guid>? AttachmentIds = null)
{
    public OrderSpecifications ToDomain() => new(Description, AttachmentIds);

    public static OrderSpecificationsDto From(OrderSpecifications specifications) =>
        new(specifications.Description, specifications.AttachmentIds);
}

public interface IOrderWriteCommand
{
    Guid ClientId { get; }
    string Title { get; }
    OrderSpecificationsDto? Specifications { get; }
    DateOnly Deadline { get; }
    OrderPriority Priority { get; }
    PaymentTerms PaymentTerms { get; }
    int DepositPercent { get; }
    DepositGate DepositGate { get; }
    bool SampleRequired { get; }
    decimal Discount { get; }
    IReadOnlyList<OrderLineInputDto>? Lines { get; }
}

public sealed record CreateOrderCommand(
    Guid ClientId,
    string Title,
    OrderSpecificationsDto? Specifications,
    DateOnly Deadline,
    OrderPriority Priority = OrderPriority.Normal,
    PaymentTerms PaymentTerms = PaymentTerms.OnDelivery,
    int DepositPercent = 50,
    DepositGate DepositGate = DepositGate.BeforeProduction,
    bool SampleRequired = true,
    decimal Discount = 0m,
    IReadOnlyList<OrderLineInputDto>? Lines = null) : IOrderWriteCommand;

public sealed record UpdateOrderCommand(
    Guid Id,
    Guid ClientId,
    string Title,
    OrderSpecificationsDto? Specifications,
    DateOnly Deadline,
    OrderPriority Priority,
    PaymentTerms PaymentTerms,
    int DepositPercent,
    DepositGate DepositGate,
    bool SampleRequired,
    decimal Discount,
    IReadOnlyList<OrderLineInputDto>? Lines,
    int? RowVersion = null) : IOrderWriteCommand;

public sealed record ListOrdersQuery(
    OrderStatus? Status = null,
    OrderCategory? Category = null,
    Guid? ClientId = null,
    bool? Overdue = null,
    string? Query = null,
    int Page = 1,
    int PageSize = 20);

public sealed record GetOrderQuery(Guid Id);

public sealed record HoldOrderCommand(Guid Id, string? Reason, int? RowVersion = null);

public sealed record ResumeOrderCommand(Guid Id, string? Reason = null, int? RowVersion = null);

public sealed record CancelOrderCommand(Guid Id, string? Reason, int? RowVersion = null);

public sealed record DuplicateOrderCommand(Guid Id);

public sealed record StartDesignCommand(Guid Id, Guid? DesignerId = null, int? RowVersion = null);

public sealed record UploadProofCommand(Guid Id, IReadOnlyList<Guid>? FileIds = null, int? RowVersion = null);

public sealed record MarkProofSharedCommand(Guid Id, ShareChannel? Channel = null, int? RowVersion = null);

public sealed record LogDesignDecisionCommand(
    Guid Id,
    ClientDecision? Decision = null,
    string? ClientContact = null,
    string? Notes = null,
    string? Reason = null,
    Guid? EvidenceFileId = null,
    DesignRejectOutcome? Outcome = null,
    int? RowVersion = null);

public sealed record SelfAssignOrderCommand(Guid Id, int? RowVersion = null);

public sealed record ListDesignQueueQuery(string? Assignee = "me");

public sealed record SkipSampleCommand(Guid Id, string? Reason = null, int? RowVersion = null);

public sealed record MarkSamplePresentedCommand(Guid Id, int? RowVersion = null);

public sealed record LogSampleDecisionCommand(
    Guid Id,
    ClientDecision? Decision = null,
    SampleChangeScope? Scope = null,
    IReadOnlyList<Guid>? LineIds = null,
    string? ClientContact = null,
    string? Notes = null,
    string? Reason = null,
    Guid? EvidenceFileId = null,
    DesignRejectOutcome? Outcome = null,
    int? RowVersion = null);

public sealed record UpdateSampleRequiredCommand(
    Guid Id,
    bool SampleRequired = true,
    int? RowVersion = null);

public sealed record AuthorizeMassProductionCommand(Guid Id, int? RowVersion = null);

public sealed record GetAuthorizationPreviewQuery(Guid Id);

public sealed record RecordDeliveryCommand(
    Guid Id,
    IReadOnlyList<DeliveryLineInput>? Lines = null,
    string? ReceiverName = null,
    string? ReceiverPhone = null,
    DateTimeOffset? DeliveredAt = null,
    Guid? PhotoId = null,
    string? Notes = null,
    int? RowVersion = null);

public sealed record CloseOrderCommand(
    Guid Id,
    string? Reason = null,
    int? RowVersion = null);
