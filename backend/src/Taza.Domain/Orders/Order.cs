using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Domain.Orders;

public sealed class Order
{
    private Order()
    {
    }

    public Guid Id { get; private set; }

    public string OrderNo { get; private set; } = string.Empty;

    public Guid ClientId { get; private set; }

    public OrderCategory Category { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public OrderSpecifications Specifications { get; private set; } = new();

    public DateOnly Deadline { get; private set; }

    public OrderPriority Priority { get; private set; }

    public OrderStatus Status { get; private set; }

    public OrderStatus? PreviousStatus { get; private set; }

    public MaterialStatus MaterialStatus { get; private set; }

    public PaymentTerms PaymentTerms { get; private set; }

    public int DepositPercent { get; private set; }

    public DepositGate DepositGate { get; private set; }

    public PaymentStatus PaymentStatus { get; private set; }

    public bool SampleRequired { get; private set; }

    public int DesignRevisions { get; private set; }

    public int SampleRevisions { get; private set; }

    public Guid? AssignedDesignerId { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal Discount { get; private set; }

    public decimal TotalAmount { get; private set; }

    public int RowVersion { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public List<OrderLine> Lines { get; private set; } = [];

    public List<OrderStatusHistory> History { get; private set; } = [];

    public List<Proof> Proofs { get; private set; } = [];

    public List<ApprovalLog> ApprovalLogs { get; private set; } = [];

    public List<Delivery> Deliveries { get; private set; } = [];

    public static Result<Order> Create(
        string orderNo,
        Guid clientId,
        string title,
        OrderSpecifications? specifications,
        DateOnly deadline,
        PaymentTerms paymentTerms,
        IReadOnlyList<OrderLineInput> lines,
        Guid actorId,
        DateTimeOffset createdAt,
        OrderPriority? priority = null,
        bool? sampleRequired = null,
        int? depositPercent = null,
        DepositGate? depositGate = null,
        decimal discount = 0m)
    {
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return Result.Failure<Order>(new DomainError(
                "VALIDATION_FAILED",
                "Order number is required."));
        }

        var orderId = Guid.CreateVersion7();
        var validated = ValidateHeaderAndLines(orderId, clientId, title, paymentTerms, depositPercent, lines, discount);
        if (!validated.IsSuccess)
        {
            return Result.Failure<Order>(validated.Error!);
        }

        var (builtLines, category, subtotal, effectiveDepositPercent) = validated.Value;

        var order = new Order
        {
            Id = orderId,
            OrderNo = orderNo.Trim(),
            ClientId = clientId,
            Category = category,
            Title = title.Trim(),
            Specifications = (specifications ?? new OrderSpecifications()).Normalize(),
            Deadline = deadline,
            Priority = priority ?? OrderPriority.Normal,
            Status = OrderStatus.PendingReview,
            PreviousStatus = null,
            MaterialStatus = MaterialStatus.NotDefined,
            PaymentTerms = paymentTerms,
            DepositPercent = effectiveDepositPercent,
            DepositGate = depositGate ?? DepositGate.BeforeProduction,
            PaymentStatus = PaymentStatus.Unpaid,
            SampleRequired = sampleRequired ?? true,
            DesignRevisions = 0,
            SampleRevisions = 0,
            AssignedDesignerId = null,
            Subtotal = subtotal,
            Discount = discount,
            TotalAmount = subtotal - discount,
            RowVersion = 1,
            CreatedAt = createdAt,
            Lines = builtLines,
            History =
            [
                OrderStatusHistory.Create(
                    orderId,
                    fromStatus: null,
                    toStatus: OrderStatus.PendingReview,
                    action: "create",
                    userId: actorId,
                    note: null,
                    at: createdAt),
            ],
        };

        return Result.Success(order);
    }

    public Result Update(
        Guid clientId,
        string title,
        OrderSpecifications? specifications,
        DateOnly deadline,
        OrderPriority priority,
        PaymentTerms paymentTerms,
        int depositPercent,
        DepositGate depositGate,
        bool sampleRequired,
        IReadOnlyList<OrderLineInput> lines,
        decimal discount)
    {
        if (Status != OrderStatus.PendingReview)
        {
            return Result.Failure(new DomainError(
                "ORDER_LOCKED",
                "Order can only be edited while pending review."));
        }

        var validated = ValidateHeaderAndLines(Id, clientId, title, paymentTerms, depositPercent, lines, discount);
        if (!validated.IsSuccess)
        {
            return Result.Failure(validated.Error!);
        }

        var (builtLines, category, subtotal, effectiveDepositPercent) = validated.Value;

        ClientId = clientId;
        Category = category;
        Title = title.Trim();
        Specifications = (specifications ?? new OrderSpecifications()).Normalize();
        Deadline = deadline;
        Priority = priority;
        PaymentTerms = paymentTerms;
        DepositPercent = effectiveDepositPercent;
        DepositGate = depositGate;
        SampleRequired = sampleRequired;
        Subtotal = subtotal;
        Discount = discount;
        TotalAmount = subtotal - discount;
        Lines.Clear();
        Lines.AddRange(builtLines);
        RowVersion++;

        return Result.Success();
    }

    public Result<IReadOnlyList<OrderDomainEvent>> Apply(string action, OrderActionContext context) =>
        OrderStateMachine.Apply(this, action, context);

    public Result<Proof> AddProof(Guid uploadedBy, IReadOnlyList<Guid> fileIds, DateTimeOffset createdAt)
    {
        var validFileIds = fileIds?.Where(id => id != Guid.Empty).Distinct().ToArray() ?? [];
        if (validFileIds.Length == 0)
        {
            return Result.Failure<Proof>(new DomainError(
                "ORDER_PROOF_FILE_REQUIRED",
                "At least one proof file is required."));
        }

        var nextVersion = Proofs.Count == 0 ? 1 : Proofs.Max(p => p.Version) + 1;
        var proof = Proof.Create(Id, nextVersion, uploadedBy, validFileIds, createdAt);
        Proofs.Add(proof);
        return Result.Success(proof);
    }

    public Result<ApprovalLog> MarkProofShared(ShareChannel channel, Guid userId, DateTimeOffset at)
    {
        var latestProof = Proofs.OrderByDescending(p => p.Version).FirstOrDefault();
        if (latestProof is null)
        {
            return Result.Failure<ApprovalLog>(new DomainError(
                "ORDER_PROOF_FILE_REQUIRED",
                "At least one proof must be uploaded before marking as shared."));
        }

        var log = ApprovalLog.CreateShare(Id, ApprovalGate.Design, latestProof.Id, channel, userId, at);
        ApprovalLogs.Add(log);
        return Result.Success(log);
    }

    public Result<Proof> ApproveLatestSharedProof()
    {
        var sharedProofIds = ApprovalLogs
            .Where(l => l.Gate == ApprovalGate.Design && l.SharedAt is not null && l.ProofId is not null)
            .Select(l => l.ProofId!.Value)
            .ToHashSet();

        var latestSharedProof = Proofs
            .Where(p => sharedProofIds.Contains(p.Id))
            .OrderByDescending(p => p.Version)
            .FirstOrDefault();

        if (latestSharedProof is null)
        {
            return Result.Failure<Proof>(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "No shared proof is available to approve."));
        }

        foreach (var proof in Proofs)
        {
            proof.ClearApproval();
        }

        latestSharedProof.MarkApproved();
        return Result.Success(latestSharedProof);
    }

    public Result DeleteProof(Guid proofId)
    {
        var proof = Proofs.FirstOrDefault(p => p.Id == proofId);
        if (proof is null)
        {
            return Result.Failure(new DomainError("NOT_FOUND", "Proof not found."));
        }

        var deletable = proof.EnsureDeletable();
        if (!deletable.IsSuccess)
        {
            return deletable;
        }

        Proofs.Remove(proof);
        return Result.Success();
    }

    public Result SelfAssign(Guid designerId, Role role, Guid userId, DateTimeOffset at)
    {
        if (role != Role.Designer || designerId == Guid.Empty || designerId != userId)
        {
            return Result.Failure(new DomainError(
                "AUTH_FORBIDDEN",
                "Only a designer can self-assign an order to themselves."));
        }

        if (Status != OrderStatus.DesignInProgress || AssignedDesignerId is not null)
        {
            return Result.Failure(new DomainError(
                "ORDER_INVALID_TRANSITION",
                "Order can only be self-assigned while in design without an assigned designer."));
        }

        AssignedDesignerId = designerId;
        RowVersion++;
        History.Add(OrderStatusHistory.Create(
            Id,
            Status,
            Status,
            "self-assign",
            userId,
            null,
            at));
        return Result.Success();
    }

    public Result UpdateSampleRequired(bool sampleRequired, DateTimeOffset at)
    {
        if (Status is not (
            OrderStatus.PendingReview
            or OrderStatus.DesignInProgress
            or OrderStatus.ProofUploaded
            or OrderStatus.AwaitingDesignApproval))
        {
            return Result.Failure(new DomainError(
                "ORDER_LOCKED",
                "Sample required setting cannot be changed after design is approved."));
        }

        SampleRequired = sampleRequired;
        RowVersion++;
        return Result.Success();
    }

    internal void AssignDesigner(Guid? designerId) => AssignedDesignerId = designerId;

    internal void IncrementDesignRevisions() => DesignRevisions++;

    internal void IncrementSampleRevisions() => SampleRevisions++;

    internal void ClearApprovedProofs()
    {
        foreach (var proof in Proofs)
        {
            proof.ClearApproval();
        }
    }

    internal ApprovalLog RecordSamplePresentedLog(Guid actorId, DateTimeOffset at)
    {
        var log = ApprovalLog.CreateShare(Id, ApprovalGate.Sample, null, ShareChannel.InPerson, actorId, at);
        ApprovalLogs.Add(log);
        return log;
    }

    internal ApprovalLog RecordSampleDecisionLog(
        ClientDecision decision,
        string? clientContact,
        string? notes,
        Guid? evidenceFileId,
        Guid userId,
        DateTimeOffset at)
    {
        var log = ApprovalLog.CreateDecision(
            Id,
            ApprovalGate.Sample,
            null,
            decision,
            clientContact,
            notes,
            evidenceFileId,
            userId,
            at);
        ApprovalLogs.Add(log);
        return log;
    }

    internal Guid? GetLatestSharedProofId()
    {
        var sharedProofIds = ApprovalLogs
            .Where(l => l.Gate == ApprovalGate.Design && l.SharedAt is not null && l.ProofId is not null)
            .Select(l => l.ProofId!.Value)
            .ToHashSet();

        return Proofs
            .Where(p => sharedProofIds.Contains(p.Id))
            .OrderByDescending(p => p.Version)
            .FirstOrDefault()?.Id
            ?? Proofs.OrderByDescending(p => p.Version).FirstOrDefault()?.Id;
    }

    internal ApprovalLog RecordDesignDecisionLog(
        Guid? proofId,
        ClientDecision decision,
        string? clientContact,
        string? notes,
        Guid? evidenceFileId,
        Guid userId,
        DateTimeOffset at)
    {
        var log = ApprovalLog.CreateDecision(
            Id,
            ApprovalGate.Design,
            proofId,
            decision,
            clientContact,
            notes,
            evidenceFileId,
            userId,
            at);
        ApprovalLogs.Add(log);
        return log;
    }

    internal OrderStatus TransitionTo(
        OrderStatus toStatus,
        OrderStatus? previousStatus,
        string action,
        Guid userId,
        string? note,
        DateTimeOffset at)
    {
        var fromStatus = Status;
        Status = toStatus;
        PreviousStatus = previousStatus;
        RowVersion++;
        History.Add(OrderStatusHistory.Create(
            Id,
            fromStatus,
            toStatus,
            action,
            userId,
            note,
            at));
        return fromStatus;
    }

    public bool IsLocked => Status is OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled;

    public bool IsOverdue(DateOnly today) => Deadline < today && !IsLocked;

    public static bool IsOverdue(DateOnly deadline, OrderStatus status, DateOnly today) =>
        deadline < today && status is not (OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled);

    public bool CanEditMaterials() =>
        Status is not (
            OrderStatus.MassProductionActive
            or OrderStatus.ProductionCompleted
            or OrderStatus.ReadyForDelivery
            or OrderStatus.DeliveredAndClosed
            or OrderStatus.Cancelled);

    public void SetMaterialStatus(MaterialStatus status)
    {
        if (MaterialStatus != status)
        {
            MaterialStatus = status;
        }
    }

    public void SetPaymentStatus(PaymentStatus status)
    {
        if (PaymentStatus != status)
        {
            PaymentStatus = status;
        }
    }

    public decimal GetDeliveredQtyForLine(Guid orderLineId) =>
        Deliveries
            .SelectMany(d => d.Lines)
            .Where(l => l.OrderLineId == orderLineId)
            .Sum(l => l.Quantity);

    public bool AreAllProductionLinesFullyDelivered()
    {
        var productionLines = Lines
            .Where(l => l.Kind is OrderLineKind.Print or OrderLineKind.Garment)
            .ToList();

        return productionLines.Count > 0
            && productionLines.All(line => GetDeliveredQtyForLine(line.Id) >= line.Quantity);
    }

    internal Result<Delivery> RecordDelivery(
        IReadOnlyList<DeliveryLineInput>? lines,
        string? receiverName,
        string? receiverPhone,
        DateTimeOffset deliveredAt,
        Guid? photoId,
        string? notes,
        Guid recordedByUserId,
        DateTimeOffset at)
    {
        if (PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.CreditAuthorized))
        {
            return Result.Failure<Delivery>(new DomainError(
                "ORDER_DELIVERY_NOT_ALLOWED",
                "Delivery is only allowed when the order is paid or credit-authorized."));
        }

        if (string.IsNullOrWhiteSpace(receiverName) || string.IsNullOrWhiteSpace(receiverPhone))
        {
            return Result.Failure<Delivery>(new DomainError(
                "ORDER_DELIVERY_DETAILS_REQUIRED",
                "Receiver name and phone are required to record a delivery."));
        }

        if (lines is null || lines.Count == 0)
        {
            return Result.Failure<Delivery>(new DomainError(
                "VALIDATION_FAILED",
                "At least one delivery line is required."));
        }

        var totalsByLineId = new Dictionary<Guid, decimal>();
        foreach (var input in lines)
        {
            var orderLine = Lines.FirstOrDefault(l => l.Id == input.OrderLineId);
            if (orderLine is null)
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Delivery references an order line that does not belong to this order."));
            }

            if (orderLine.Kind is not (OrderLineKind.Print or OrderLineKind.Garment))
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Only Print and Garment production lines can be delivered."));
            }

            if (input.Quantity <= 0m)
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Delivery quantity must be greater than zero."));
            }

            var requestedTotal = totalsByLineId.GetValueOrDefault(input.OrderLineId) + input.Quantity;
            var remaining = orderLine.Quantity - GetDeliveredQtyForLine(orderLine.Id);
            if (requestedTotal > remaining)
            {
                return Result.Failure<Delivery>(new DomainError(
                    "VALIDATION_FAILED",
                    "Delivery quantity exceeds the remaining undelivered quantity for the line."));
            }

            totalsByLineId[input.OrderLineId] = requestedTotal;
        }

        var deliveryResult = Delivery.Create(
            Id,
            lines,
            receiverName,
            receiverPhone,
            deliveredAt,
            photoId,
            notes,
            recordedByUserId,
            at);

        if (!deliveryResult.IsSuccess)
        {
            return Result.Failure<Delivery>(deliveryResult.Error!);
        }

        Deliveries.Add(deliveryResult.Value);
        return deliveryResult;
    }

    private static Result<(List<OrderLine> Lines, OrderCategory Category, decimal Subtotal, int DepositPercent)> ValidateHeaderAndLines(
        Guid orderId,
        Guid clientId,
        string title,
        PaymentTerms paymentTerms,
        int? depositPercent,
        IReadOnlyList<OrderLineInput> lineInputs,
        decimal discount)
    {
        if (clientId == Guid.Empty)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal, int)>(new DomainError(
                "VALIDATION_FAILED",
                "Client id is required."));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal, int)>(new DomainError(
                "VALIDATION_FAILED",
                "Order title is required."));
        }

        var effectiveDepositPercent = depositPercent ?? 50;
        if (paymentTerms == PaymentTerms.Deposit && (effectiveDepositPercent < 1 || effectiveDepositPercent > 100))
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal, int)>(new DomainError(
                "VALIDATION_FAILED",
                "Deposit percent must be between 1 and 100 when payment terms are Deposit."));
        }

        if (effectiveDepositPercent is < 0 or > 100)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal, int)>(new DomainError(
                "VALIDATION_FAILED",
                "Deposit percent must be between 0 and 100."));
        }

        var linesResult = BuildAndValidateLines(orderId, lineInputs, discount);
        if (!linesResult.IsSuccess)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal, int)>(linesResult.Error!);
        }

        var (builtLines, category, subtotal) = linesResult.Value;
        return Result.Success((builtLines, category, subtotal, effectiveDepositPercent));
    }

    private static Result<(List<OrderLine> Lines, OrderCategory Category, decimal Subtotal)> BuildAndValidateLines(
        Guid orderId,
        IReadOnlyList<OrderLineInput> lineInputs,
        decimal discount)
    {
        if (lineInputs is null || lineInputs.Count == 0)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal)>(new DomainError(
                "VALIDATION_FAILED",
                "At least one order line is required.",
                new Dictionary<string, string[]> { ["lines"] = ["At least one order line is required."] }));
        }

        var builtLines = new List<OrderLine>(lineInputs.Count);
        for (var i = 0; i < lineInputs.Count; i++)
        {
            var lineResult = OrderLine.Create(orderId, i + 1, lineInputs[i]);
            if (!lineResult.IsSuccess)
            {
                return Result.Failure<(List<OrderLine>, OrderCategory, decimal)>(lineResult.Error!);
            }

            builtLines.Add(lineResult.Value);
        }

        var categoryResult = DeriveCategory(builtLines);
        if (!categoryResult.IsSuccess)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal)>(categoryResult.Error!);
        }

        var subtotal = builtLines.Sum(l => l.LineTotal);
        if (discount < 0m || discount > subtotal)
        {
            return Result.Failure<(List<OrderLine>, OrderCategory, decimal)>(new DomainError(
                "VALIDATION_FAILED",
                "Discount must be between 0 and the order subtotal.",
                new Dictionary<string, string[]> { ["discount"] = ["Discount must be between 0 and subtotal."] }));
        }

        return Result.Success((builtLines, categoryResult.Value, subtotal));
    }

    private static Result<OrderCategory> DeriveCategory(IReadOnlyList<OrderLine> lines)
    {
        var hasPrint = lines.Any(l => l.Kind == OrderLineKind.Print);
        var hasGarment = lines.Any(l => l.Kind == OrderLineKind.Garment);

        return (hasPrint, hasGarment) switch
        {
            (true, false) => Result.Success(OrderCategory.Printing),
            (false, true) => Result.Success(OrderCategory.Garment),
            (true, true) => Result.Success(OrderCategory.Mixed),
            (false, false) => Result.Failure<OrderCategory>(new DomainError(
                "VALIDATION_FAILED",
                "Order must contain at least one Print or Garment line.",
                new Dictionary<string, string[]> { ["lines"] = ["At least one Print or Garment line is required."] })),
        };
    }
}
