using Shouldly;
using Taza.Domain.Billing;
using Taza.Domain.Orders;

namespace Taza.Domain.Tests.Billing;

public sealed class InvoiceTests
{
    private static readonly Guid OrderId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Phase", "P09")]
    public void FinalInvoice_BeforeProductionCompleted_ReturnsLocked()
    {
        // UT-09-16
        var result = Invoice.Create(
            OrderId,
            OrderStatus.MassProductionActive,
            orderTotal: 50_000m,
            existingInvoices: [],
            InvoiceType.Final,
            amount: 50_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0001",
            createdByUserId: ActorId,
            createdAt: BaseTime);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("PAYMENT_FINAL_INVOICE_LOCKED");
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void DepositInvoice_AnyStatus_Allowed()
    {
        // UT-09-17
        var result = Invoice.Create(
            OrderId,
            OrderStatus.PendingReview,
            orderTotal: 50_000m,
            existingInvoices: [],
            InvoiceType.Deposit,
            amount: 25_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0002",
            createdByUserId: ActorId,
            createdAt: BaseTime);

        result.IsSuccess.ShouldBeTrue(result.Error?.Message);
        result.Value.Type.ShouldBe(InvoiceType.Deposit);
        result.Value.Amount.ShouldBe(25_000m);
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void Invoices_AboveOrderTotal_ReturnTotalExceeded()
    {
        // UT-09-25
        var deposit = Invoice.Create(
            OrderId,
            OrderStatus.PendingReview,
            orderTotal: 50_000m,
            existingInvoices: [],
            InvoiceType.Deposit,
            amount: 25_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0003",
            createdByUserId: ActorId,
            createdAt: BaseTime).Value;

        var final = Invoice.Create(
            OrderId,
            OrderStatus.ProductionCompleted,
            orderTotal: 50_000m,
            existingInvoices: [deposit],
            InvoiceType.Final,
            amount: 30_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0004",
            createdByUserId: ActorId,
            createdAt: BaseTime.AddHours(1));

        final.IsSuccess.ShouldBeFalse();
        final.Error!.Code.ShouldBe("PAYMENT_INVOICE_TOTAL_EXCEEDED");
    }

    [Fact]
    [Trait("Phase", "P09")]
    public void SecondFinalInvoice_ReturnsFinalInvoiceExists()
    {
        // UT-09-26
        var firstFinal = Invoice.Create(
            OrderId,
            OrderStatus.ProductionCompleted,
            orderTotal: 50_000m,
            existingInvoices: [],
            InvoiceType.Final,
            amount: 25_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0005",
            createdByUserId: ActorId,
            createdAt: BaseTime).Value;

        var secondFinal = Invoice.Create(
            OrderId,
            OrderStatus.ProductionCompleted,
            orderTotal: 50_000m,
            existingInvoices: [firstFinal],
            InvoiceType.Final,
            amount: 25_000m,
            vatAmount: 0m,
            withholdingAmount: 0m,
            fiscalReceiptNo: "FS-0006",
            createdByUserId: ActorId,
            createdAt: BaseTime.AddHours(1));

        secondFinal.IsSuccess.ShouldBeFalse();
        secondFinal.Error!.Code.ShouldBe("PAYMENT_FINAL_INVOICE_EXISTS");
    }
}
