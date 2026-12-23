using Taza.Api.Errors;
using Taza.Application.Common.Interfaces;
using Taza.Application.Features.Reports;
using Taza.Domain.Common;

namespace Taza.Api.Endpoints;

public static class ReportsEndpoints
{
    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/reports");

        group.MapGet("/{name}", GetReportAsync)
            .RequireAuthorization()
            .WithName("GetReport")
            .Produces<ReportResultDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> GetReportAsync(
        string name,
        GetReportHandler handler,
        IXlsxReportExporter xlsxExporter,
        IPdfReportExporter pdfExporter,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        DateOnly? from = null,
        DateOnly? to = null,
        string format = "json")
    {
        var result = await handler.HandleAsync(new GetReportQuery(name, from, to), cancellationToken);
        if (!result.IsSuccess)
        {
            return ProblemDetailsMapper.ToResult(result.Error!);
        }

        var report = result.Value;
        var stamp = timeProvider.GetAddisAbabaToday().ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        var normalizedFormat = format.Trim().ToLowerInvariant();

        return normalizedFormat switch
        {
            "xlsx" => Results.File(
                xlsxExporter.Export(report.ToExportTable()),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{report.Name}-{stamp}.xlsx"),
            "pdf" => Results.File(
                pdfExporter.Export(report.ToExportTable()),
                "application/pdf",
                $"{report.Name}-{stamp}.pdf"),
            _ => Results.Ok(report),
        };
    }
}
