namespace Taza.Application.Files;

public interface IFileStore
{
    Task EnsureBucketAsync(CancellationToken cancellationToken = default);

    Task PutAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<Stream?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
}
