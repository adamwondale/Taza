using Taza.Domain.Common;

namespace Taza.Domain.Files;

public sealed class StoredFile
{
    private StoredFile()
    {
    }

    public Guid Id { get; private set; }

    public string OriginalName { get; private set; } = string.Empty;

    public string MimeType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string ObjectKey { get; private set; } = string.Empty;

    public string? ThumbnailObjectKey { get; private set; }

    public Guid? OrderId { get; private set; }

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Result<StoredFile> Create(
        string originalName,
        string mimeType,
        long sizeBytes,
        string objectKey,
        string? thumbnailObjectKey,
        Guid uploadedBy,
        DateTimeOffset createdAt,
        Guid? orderId = null,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(originalName)
            || string.IsNullOrWhiteSpace(mimeType)
            || string.IsNullOrWhiteSpace(objectKey)
            || sizeBytes <= 0
            || uploadedBy == Guid.Empty)
        {
            return Result.Failure<StoredFile>(new DomainError(
                "VALIDATION_FAILED",
                "Stored file metadata is invalid."));
        }

        return Result.Success(new StoredFile
        {
            Id = id ?? Guid.CreateVersion7(),
            OriginalName = originalName.Trim(),
            MimeType = mimeType.Trim(),
            SizeBytes = sizeBytes,
            ObjectKey = objectKey.Trim(),
            ThumbnailObjectKey = string.IsNullOrWhiteSpace(thumbnailObjectKey) ? null : thumbnailObjectKey.Trim(),
            OrderId = orderId,
            UploadedBy = uploadedBy,
            CreatedAt = createdAt,
        });
    }

    public void AttachToOrder(Guid orderId)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order id cannot be empty.", nameof(orderId));
        }

        OrderId ??= orderId;
    }
}
