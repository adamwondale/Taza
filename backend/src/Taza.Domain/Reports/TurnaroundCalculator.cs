using Taza.Domain.Orders;

namespace Taza.Domain.Reports;

public sealed record TurnaroundEntry(
    Guid OrderId,
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    DateTimeOffset At);

public sealed record PhaseTurnaroundSummary(
    OrderStatus Phase,
    int SampleCount,
    decimal AverageDays);

public static class TurnaroundCalculator
{
    public static IReadOnlyList<PhaseTurnaroundSummary> CalculateAverageDaysPerPhase(
        IEnumerable<OrderStatusHistory> history) =>
        CalculateAverageDaysPerPhase(
            history.Select(h => new TurnaroundEntry(h.OrderId, h.FromStatus, h.ToStatus, h.At)));

    public static IReadOnlyList<PhaseTurnaroundSummary> CalculateAverageDaysPerPhase(
        IEnumerable<TurnaroundEntry> history)
    {
        var durationsByPhase = new Dictionary<OrderStatus, List<double>>();

        foreach (var group in history.GroupBy(h => h.OrderId))
        {
            var ordered = group.OrderBy(h => h.At).ToList();
            for (var i = 0; i < ordered.Count - 1; i++)
            {
                var current = ordered[i];
                var next = ordered[i + 1];
                var days = (next.At - current.At).TotalDays;
                if (days < 0)
                {
                    continue;
                }

                if (!durationsByPhase.TryGetValue(current.ToStatus, out var list))
                {
                    list = [];
                    durationsByPhase[current.ToStatus] = list;
                }

                list.Add(days);
            }
        }

        return durationsByPhase
            .OrderBy(kvp => kvp.Key)
            .Select(kvp => new PhaseTurnaroundSummary(
                kvp.Key,
                kvp.Value.Count,
                Math.Round((decimal)kvp.Value.Average(), 2, MidpointRounding.AwayFromZero)))
            .ToList();
    }
}
