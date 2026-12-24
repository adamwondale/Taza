using Microsoft.AspNetCore.Mvc;
using Taza.Api.Errors;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Import;

namespace Taza.Api.Endpoints;

public static class ImportEndpoints
{
    private const long MaxImportBytes = 10L * 1024 * 1024;

    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/import")
            .RequireAuthorization();

        group.MapPost("/clients", ImportClientsAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxImportBytes))
            .WithName("ImportClients")
            .Produces<ImportResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/opening-stock", ImportOpeningStockAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxImportBytes))
            .WithName("ImportOpeningStock")
            .Produces<ImportResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return endpoints;
    }

    private static async Task<IResult> ImportClientsAsync(
        IFormFile? file,
        ClientImportHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] bool dryRun = false)
    {
        var validationError = ValidateUpload(file);
        if (validationError is not null)
        {
            return validationError;
        }

        await using var stream = file!.OpenReadStream();
        var result = await handler.HandleAsync(stream, dryRun, cancellationToken);
        return MapImportResult(result, dryRun);
    }

    private static async Task<IResult> ImportOpeningStockAsync(
        IFormFile? file,
        OpeningStockImportHandler handler,
        CancellationToken cancellationToken,
        [FromQuery] bool dryRun = false)
    {
        var validationError = ValidateUpload(file);
        if (validationError is not null)
        {
            return validationError;
        }

        await using var stream = file!.OpenReadStream();
        var result = await handler.HandleAsync(stream, dryRun, cancellationToken);
        return MapImportResult(result, dryRun);
    }

    private static IResult? ValidateUpload(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return ProblemDetailsMapper.ToResult(ValidationErrors.For("file", "A non-empty .xlsx file is required."));
        }

        if (file.Length > MaxImportBytes)
        {
            return ProblemDetailsMapper.ToResult(ValidationErrors.For("file", "Import file must be 10 MB or smaller."));
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return ProblemDetailsMapper.ToResult(ValidationErrors.For("file", "Only .xlsx spreadsheets are supported."));
        }

        return null;
    }

    private static IResult MapImportResult(Taza.Domain.Common.Result<ImportResultDto> result, bool dryRun)
    {
        if (!result.IsSuccess)
        {
            return ProblemDetailsMapper.ToResult(result.Error!);
        }

        if (!dryRun && result.Value.Errors.Count > 0)
        {
            return Results.BadRequest(result.Value);
        }

        return Results.Ok(result.Value);
    }
}
