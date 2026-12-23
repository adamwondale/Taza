namespace Taza.Application.Common.Interfaces;

public sealed record QuotationPdfLine(
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record QuotationPdfModel(
    string OrderNo,
    string ClientName,
    string? ClientPhone,
    string Title,
    DateTimeOffset IssuedAt,
    DateOnly Deadline,
    string Language,
    IReadOnlyList<QuotationPdfLine> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal TotalAmount);

public sealed record DeliveryNotePdfLine(
    int LineNo,
    string Description,
    decimal Quantity,
    string Unit);

public sealed record DeliveryNotePdfModel(
    string OrderNo,
    Guid DeliveryId,
    string ClientName,
    string ReceiverName,
    string ReceiverPhone,
    DateTimeOffset DeliveredAt,
    string Language,
    string? Notes,
    IReadOnlyList<DeliveryNotePdfLine> Lines);

public sealed record ReportExportTable(
    string Title,
    string SheetName,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<object?>> Rows);

public interface IQuotationPdfGenerator
{
    byte[] Generate(QuotationPdfModel model);
}

public interface IDeliveryNotePdfGenerator
{
    byte[] Generate(DeliveryNotePdfModel model);
}

public interface IXlsxReportExporter
{
    byte[] Export(ReportExportTable table);
}

public interface IPdfReportExporter
{
    byte[] Export(ReportExportTable table);
}
