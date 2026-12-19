namespace Taza.Application.Features.Files;

public sealed record FileDto(
    Guid Id,
    string Name,
    string Mime,
    long Size,
    bool HasThumbnail);

public sealed record StoredFileSummaryDto(
    Guid Id,
    string Name,
    string Mime,
    long Size,
    bool HasThumbnail);

public sealed record FileContentResult(
    Stream Content,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record UploadFileCommand(
    string FileName,
    string? ContentType,
    long SizeBytes,
    Stream Content);

public sealed record GetFileQuery(Guid Id);

public sealed record GetFileThumbnailQuery(Guid Id);
