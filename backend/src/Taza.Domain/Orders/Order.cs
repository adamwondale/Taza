using Taza.Domain.Common;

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

    public bool IsOverdue(DateOnly today) => IsOverdue(Deadline, Status, today);

    public static bool IsOverdue(DateOnly deadline, OrderStatus status, DateOnly today) =>
        deadline < today && status is not (OrderStatus.DeliveredAndClosed or OrderStatus.Cancelled);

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
