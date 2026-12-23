namespace Taza.Domain.Reports;

public sealed record ReceivableAgeingInput(Guid OrderId, DateOnly DueDate, decimal Balance);

public sealed record AgeingBucketSummary(string Bucket, int Count, decimal TotalAmount);

public static class ReceivablesAgeing
{
    public const string Bucket0To30 = "0-30";
    public const string Bucket31To60 = "31-60";
    public const string Bucket61To90 = "61-90";
    public const string Bucket90Plus = "90+";

    public static readonly string[] OrderedBuckets =
    [
        Bucket0To30,
        Bucket31To60,
        Bucket61To90,
        Bucket90Plus,
    ];

    public static string BucketForDays(int daysPastDue)
    {
        if (daysPastDue <= 30)
        {
            return Bucket0To30;
        }

        if (daysPastDue <= 60)
        {
            return Bucket31To60;
        }

        if (daysPastDue <= 90)
        {
            return Bucket61To90;
        }

        return Bucket90Plus;
    }

    public static IReadOnlyList<AgeingBucketSummary> Summarize(
        IEnumerable<ReceivableAgeingInput> rows,
        DateOnly today)
    {
        var counts = OrderedBuckets.ToDictionary(b => b, _ => 0);
        var totals = OrderedBuckets.ToDictionary(b => b, _ => 0m);

        foreach (var row in rows)
        {
            if (row.Balance <= 0m)
            {
                continue;
            }

            var daysPastDue = Math.Max(0, today.DayNumber - row.DueDate.DayNumber);
            var bucket = BucketForDays(daysPastDue);
            counts[bucket]++;
            totals[bucket] += row.Balance;
        }

        return OrderedBuckets
            .Select(b => new AgeingBucketSummary(b, counts[b], totals[b]))
            .ToList();
    }
}
