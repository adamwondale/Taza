namespace Taza.Domain.Orders;

public sealed record OrderSpecifications(
    string? Description = null,
    IReadOnlyList<Guid>? AttachmentIds = null)
{
    public OrderSpecifications Normalize()
    {
        var description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim();
        var attachments = AttachmentIds is { Count: > 0 }
            ? AttachmentIds.Where(id => id != Guid.Empty).Distinct().ToArray()
            : null;
        return new OrderSpecifications(description, attachments is { Length: > 0 } ? attachments : null);
    }
}
