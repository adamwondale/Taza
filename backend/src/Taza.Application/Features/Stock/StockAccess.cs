using Taza.Application.Common.Auth;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Users;

namespace Taza.Application.Features.Stock;

internal static class StockAccess
{
    public static bool CanActOnStore(ICurrentUser currentUser, Location location)
    {
        if (!currentUser.IsAuthenticated || currentUser.Role is not { } role)
        {
            return false;
        }

        return role switch
        {
            Role.SecondManager => true,
            Role.PrintLead => location.Floor == FloorRules.PrintingFloor,
            Role.GarmentLead => location.Floor == FloorRules.GarmentFloor,
            _ => false,
        };
    }

    public static Result EnsureCanActOnStore(ICurrentUser currentUser, Location location) =>
        CanActOnStore(currentUser, location)
            ? Result.Success()
            : Result.Failure(StockErrors.Forbidden);
}
