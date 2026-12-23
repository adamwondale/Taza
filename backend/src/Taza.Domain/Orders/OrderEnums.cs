namespace Taza.Domain.Orders;

public enum OrderCategory
{
    Printing,
    Garment,
    Mixed,
}

public enum OrderLineKind
{
    Print,
    Garment,
    Service,
}

public enum MaterialStatus
{
    NotDefined,
    External,
    AwaitingClientMaterial,
    Shortage,
    Ready,
}

public enum PaymentTerms
{
    FullUpfront,
    Deposit,
    OnDelivery,
    Credit,
}

public enum DepositGate
{
    BeforeDesign,
    BeforeProduction,
}

public enum PaymentStatus
{
    Unpaid,
    Partial,
    Paid,
    CreditAuthorized,
    Overdue,
    RefundDue,
}

public enum OrderPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

public enum ClientDecision
{
    Approved,
    ChangesRequested,
    Rejected,
}

public enum ShareChannel
{
    Telegram,
    WhatsApp,
    FlashDrive,
    InPerson,
    Email,
}

public enum ApprovalGate
{
    Design,
    Sample,
}

public enum DesignRejectOutcome
{
    Hold,
    Cancel,
}

public enum MaterialSource
{
    Taza,
    Client,
}

public enum MaterialStage
{
    Sample,
    Production,
}

public enum ProductionTicketType
{
    Sample,
    Mass,
}

public enum ProductionTicketStatus
{
    Queued,
    InProgress,
    Paused,
    Ready,
    Completed,
    Closed,
}

public enum SampleChangeScope
{
    Sample,
    Design,
}
