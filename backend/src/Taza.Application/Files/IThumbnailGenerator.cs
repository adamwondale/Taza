namespace Taza.Application.Files;

public sealed record GeneratedThumbnail(byte[] Bytes, string ContentType);

public interface IThumbnailGenerator
{
    Task<GeneratedThumbnail?> GenerateThumbnailAsync(
        Stream content,
        string extension,
        string mimeType,
        int maxDimensionPx = 400,
        CancellationToken cancellationToken = default);
}
