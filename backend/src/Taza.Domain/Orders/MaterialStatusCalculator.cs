namespace Taza.Domain.Orders;

public static class MaterialStatusCalculator
{
    public static MaterialStatus Compute(IReadOnlyCollection<MaterialRequirement> lines)
    {
        if (lines.Count == 0)
        {
            return MaterialStatus.NotDefined;
        }

        if (lines.Any(l => l.Source == MaterialSource.Taza && l.ReservedQty < l.Quantity))
        {
            return MaterialStatus.Shortage;
        }

        if (lines.Any(l => l.Source == MaterialSource.Client && l.ReceivedQty < l.Quantity))
        {
            return MaterialStatus.AwaitingClientMaterial;
        }

        if (lines.All(l => l.Source == MaterialSource.Client))
        {
            return MaterialStatus.External;
        }

        return MaterialStatus.Ready;
    }
}
