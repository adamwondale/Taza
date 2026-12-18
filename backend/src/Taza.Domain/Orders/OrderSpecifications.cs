namespace Taza.Domain.Orders;

public sealed record OrderSpecifications(string? Description = null)
{
    public OrderSpecifications Normalize() =>
        new(string.IsNullOrWhiteSpace(Description) ? null : Description.Trim());
}
