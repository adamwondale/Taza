using Taza.Domain.Common;

namespace Taza.Application.Features.Orders;

public interface IOrderNumberGenerator
{
    Task<string> NextAsync(CancellationToken cancellationToken = default);
}

public interface IOrderYearSequence
{
    Task<long> NextAsync(int year, CancellationToken cancellationToken = default);
}

public sealed class OrderNumberGenerator(IOrderYearSequence sequence, TimeProvider timeProvider)
    : IOrderNumberGenerator
{
    public async Task<string> NextAsync(CancellationToken cancellationToken = default)
    {
        var year = timeProvider.GetAddisAbabaToday().Year;
        var next = await sequence.NextAsync(year, cancellationToken);
        return $"TZ-{year:D4}-{next:D5}";
    }
}
