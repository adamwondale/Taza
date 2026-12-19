using Microsoft.AspNetCore.Mvc;
using Taza.Api.Errors;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Files;

namespace Taza.Api.Endpoints;

public static class FilesEndpoints
{
    private const long MaxMultipartBytes = 250L * 1024 * 1024;

    public static IEndpointRouteBuilder MapFilesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/files")
            .RequireAuthorization();

        group.MapPost("", UploadAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxMultipartBytes))
            .WithName("UploadFile")
            .Produces<FileDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", DownloadAsync)
            .WithName("DownloadFile")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/thumbnail", ThumbnailAsync)
            .WithName("GetFileThumbnail")
            .Produces(StatusCodes.Status200OK, contentType: "image/png")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> UploadAsync(
        IFormFile? file,
        UploadFileHandler handler,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return ProblemDetailsMapper.ToResult(ValidationErrors.For("file", "File is required."));
        }

        await using var stream = file.OpenReadStream();
        var result = await handler.HandleAsync(
            new UploadFileCommand(file.FileName, file.ContentType, file.Length, stream),
            cancellationToken);

        return result.IsSuccess
            ? Results.Created($"/api/files/{result.Value.Id}", result.Value)
            : ProblemDetailsMapper.ToResult(result.Error!);
    }

    private static async Task<IResult> DownloadAsync(
        Guid id,
        GetFileHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetFileQuery(id), cancellationToken);
        if (!result.IsSuccess)
        {
            return ProblemDetailsMapper.ToResult(result.Error!);
        }

        var file = result.Value;
        return Results.Stream(file.Content, file.ContentType, file.FileName);
    }

    private static async Task<IResult> ThumbnailAsync(
        Guid id,
        GetFileThumbnailHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetFileThumbnailQuery(id), cancellationToken);
        if (!result.IsSuccess)
        {
            return ProblemDetailsMapper.ToResult(result.Error!);
        }

        var file = result.Value;
        return Results.Stream(file.Content, file.ContentType);
    }
}
