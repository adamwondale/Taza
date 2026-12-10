namespace Taza.Domain.Users;

public static class FloorRules
{
    public const int OfficeFloor = 1;
    public const int PrintingFloor = 2;
    public const int GarmentFloor = 6;

    public static int DefaultFloorFor(Role role) => role switch
    {
        Role.PrintLead or Role.PrintOperator => PrintingFloor,
        Role.GarmentLead or Role.GarmentOperator => GarmentFloor,
        _ => OfficeFloor,
    };

    public static bool IsValidFloor(Role role, int floor) => floor == DefaultFloorFor(role);
}
