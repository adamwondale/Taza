namespace Taza.Domain.Inventory;

public enum StockMovementType
{
    StockIn = 0,
    Reserve = 1,
    Release = 2,
    Issue = 3,
    Return = 4,
    Damage = 5,
    TransferOut = 6,
    TransferIn = 7,
    Adjustment = 8,
}

public enum StockState
{
    Ok = 0,
    Low = 1,
    Out = 2,
}

public enum DamageRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

public enum StockTransferStatus
{
    InTransit = 0,
    Received = 1,
}
