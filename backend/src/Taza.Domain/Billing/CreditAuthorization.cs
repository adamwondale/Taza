using Taza.Domain.Common;

namespace Taza.Domain.Billing;

public sealed class CreditAuthorization
{
    private CreditAuthorization()
    {
    }

    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly DueDate { get; private set; }

    public string? Note { get; private set; }

    public Guid AuthorizedByUserId { get; private set; }

    public DateTimeOffset AuthorizedAt { get; private set; }

    public static Result<CreditAuthorization> Create(
        Guid orderId,
        decimal amount,
        decimal orderBalance,
        DateOnly dueDate,
        string? note,
        decimal? clientCreditLimit,
        decimal otherCreditExposure,
        Guid authorizedByUserId,
        DateTimeOffset authorizedAt)
    {
        if (orderId == Guid.Empty)
        {
            return Result.Failure<CreditAuthorization>(new DomainError(
                "VALIDATION_FAILED",
                "Order id is required."));
        }

        if (amount <= 0m)
        {
            return Result.Failure<CreditAuthorization>(new DomainError(
                "VALIDATION_FAILED",
                "Credit amount must be greater than zero."));
        }

        if (amount > orderBalance)
        {
            return Result.Failure<CreditAuthorization>(new DomainError(
                "PAYMENT_CREDIT_EXCEEDS_BALANCE",
                "Credit amount cannot exceed the remaining order balance."));
        }

        if (clientCreditLimit.HasValue && otherCreditExposure + amount > clientCreditLimit.Value)
        {
            return Result.Failure<CreditAuthorization>(new DomainError(
                "PAYMENT_CREDIT_LIMIT_EXCEEDED",
                "Authorizing this credit would exceed the client's credit limit."));
        }

        var authorization = new CreditAuthorization
        {
            Id = Guid.CreateVersion7(),
            OrderId = orderId,
            Amount = amount,
            DueDate = dueDate,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            AuthorizedByUserId = authorizedByUserId,
            AuthorizedAt = authorizedAt,
        };

        return Result.Success(authorization);
    }
}
