namespace Taza.Domain.Orders;

public enum OrderStatus
{
    PendingReview,
    DesignInProgress,
    ProofUploaded,
    AwaitingDesignApproval,
    DesignApproved,
    SampleInProduction,
    SampleReady,
    AwaitingSampleApproval,
    SampleApproved,
    MassProductionActive,
    ProductionCompleted,
    ReadyForDelivery,
    DeliveredAndClosed,
    OnHold,
    Cancelled,
}
