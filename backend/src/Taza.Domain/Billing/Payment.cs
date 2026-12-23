using Taza.Domain.Common;

namespace Taza.Domain.Billing;

public sealed class Payment
{
    private readonly List<ChequeEvent> _chequeEvents = [];

    private Payment()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public string? BankName { get; private set; }

    public string? ChequeNo { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public Guid? AttachmentId { get; private set; }

    public Guid? ReversalOfPaymentId { get; private set; }

    public string? Reason { get; private set; }

    public Guid RecordedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<ChequeEvent> ChequeEvents => _chequeEvents.AsReadOnly();

    public static Result<Payment> CreateReceipt(
        Guid orderId,
        decimal amount,
        decimal collectable,
        PaymentMethod method,
        string? reference,
        string? bankName,
        string? chequeNo,
        DateTimeOffset receivedAt,
        Guid? attachmentId,
        Guid recordedByUserId,
        DateTimeOffset createdAt)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<Payment>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (amount <= 0m)
        {
            return Result.Failure<Payment>(new DomainError(
                "VALIDATION_FAILED",
                "Payment amount must be greater than zero."));
        }

        if (amount > collectable)
        {
            return Result.Failure<Payment>(new DomainError(
                "PAYMENT_EXCEEDS_BALANCE",
                "Payment amount exceeds the collectable balance."));
        }

        if (string.IsNullOrWhiteSpace(reference))
        {
            return Result.Failure<Payment>(new DomainError(
                "VALIDATION_FAILED",
                "Payment reference is required."));
        }

        var payment = new Payment
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Amount = amount,
            Method = method,
            Reference = reference.Trim(),
            BankName = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim(),
            ChequeNo = string.IsNullOrWhiteSpace(chequeNo) ? null : chequeNo.Trim(),
            ReceivedAt = receivedAt,
            AttachmentId = attachmentId,
            ReversalOfPaymentId = null,
            Reason = null,
            RecordedByUserId = recordedByUserId,
            CreatedAt = createdAt,
        };

        if (method == PaymentMethod.Cheque)
        {
            payment._chequeEvents.Add(ChequeEvent.Create(
                payment.Id,
                ChequeStatus.Received,
                reason: null,
                recordedByUserId,
                createdAt));
        }

        return Result.Success(payment);
    }

    public static Result<Payment> CreateReversal(
        Payment original,
        string? reason,
        Guid actorId,
        DateTimeOffset at,
        decimal? amount = null)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<Payment>(new DomainError(
                "PAYMENT_REASON_REQUIRED",
                "A reason is required to reverse a payment."));
        }

        if (original.ReversalOfPaymentId is not null || original.Amount <= 0m)
        {
            return Result.Failure<Payment>(new DomainError(
                "VALIDATION_FAILED",
                "Cannot reverse a reversal payment row."));
        }

        var reversalAmount = amount ?? original.Amount;
        if (reversalAmount <= 0m || reversalAmount > original.Amount)
        {
            return Result.Failure<Payment>(new DomainError(
                "VALIDATION_FAILED",
                "Reversal amount must be positive and cannot exceed the original payment amount."));
        }

        var reversal = new Payment
        {
            Id = Guid.CreateVersion7(),
            OrderId = original.OrderId,
            Amount = -reversalAmount,
            Method = original.Method,
            Reference = original.Reference,
            BankName = original.BankName,
            ChequeNo = original.ChequeNo,
            ReceivedAt = at,
            AttachmentId = null,
            ReversalOfPaymentId = original.Id,
            Reason = reason.Trim(),
            RecordedByUserId = actorId,
            CreatedAt = at,
        };

        return Result.Success(reversal);
    }

    public ChequeStatus? GetCurrentChequeStatus()
    {
        if (Method != PaymentMethod.Cheque || _chequeEvents.Count == 0)
        {
            return null;
        }

        return _chequeEvents
            .OrderByDescending(e => e.RecordedAt)
            .ThenByDescending(e => e.Id)
            .First()
            .Status;
    }

    public Result<ChequeEvent> AppendChequeEvent(
        ChequeStatus nextStatus,
        string? reason,
        Guid actorId,
        DateTimeOffset at)
    {
        if (Method != PaymentMethod.Cheque || ReversalOfPaymentId is not null)
        {
            return Result.Failure<ChequeEvent>(new DomainError(
                "PAYMENT_CHEQUE_INVALID_STATUS",
                "Cheque events can only be recorded for cheque receipt payments."));
        }

        var current = GetCurrentChequeStatus();
        var allowed = (current, nextStatus) switch
        {
            (ChequeStatus.Received, ChequeStatus.Deposited) => true,
            (ChequeStatus.Deposited, ChequeStatus.Cleared) => true,
            (ChequeStatus.Deposited, ChequeStatus.Bounced) => true,
            _ => false,
        };

        if (!allowed)
        {
            return Result.Failure<ChequeEvent>(new DomainError(
                "PAYMENT_CHEQUE_INVALID_STATUS",
                $"Cannot transition cheque from '{current}' to '{nextStatus}'."));
        }

        if (nextStatus == ChequeStatus.Bounced && string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure<ChequeEvent>(new DomainError(
                "PAYMENT_REASON_REQUIRED",
                "A reason is required when marking a cheque as bounced."));
        }

        var chequeEvent = ChequeEvent.Create(Id, nextStatus, reason, actorId, at);
        _chequeEvents.Add(chequeEvent);
        return Result.Success(chequeEvent);
    }
}
