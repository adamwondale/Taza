using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Files;
using Taza.Domain.Common;
using Taza.Domain.Files;
using Taza.Domain.Users;

namespace Taza.Application.Features.Files;

internal static class FileErrors
{
    public static DomainError Forbidden { get; } =
        new("AUTH_FORBIDDEN", "You do not have permission to access this file.");

    public static DomainError NotFound { get; } =
        new("NOT_FOUND", "File was not found.");
}

internal static class FileAuthorization
{
    public static bool CanUpload(ICurrentUser currentUser) =>
        currentUser.IsAuthenticated
        && (currentUser.HasPermission(Permissions.OrdersCreate)
            || currentUser.HasPermission(Permissions.OrdersUploadProof)
            || currentUser.HasPermission(Permissions.OrdersLogDecision)
            || currentUser.HasPermission(Permissions.StockRequestDamage)
            || currentUser.HasPermission(Permissions.TicketsUpdateOwn));

    public static bool CanAccess(StoredFile file, ICurrentUser currentUser)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return false;
        }

        if (file.OrderId is null)
        {
            return file.UploadedBy == userId
                || currentUser.Role == Role.SecondManager
                || currentUser.HasPermission(Permissions.StockApproveDamage)
                || currentUser.HasPermission(Permissions.StockView);
        }

        return currentUser.HasPermission(Permissions.OrdersView)
            || currentUser.HasPermission(Permissions.TicketsViewOwn);
    }
}

public sealed class UploadFileHandler(
    ICurrentUser currentUser,
    IFileStore fileStore,
    IThumbnailGenerator thumbnailGenerator,
    IFileRepository files,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<FileDto>> HandleAsync(
        UploadFileCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!FileAuthorization.CanUpload(currentUser) || currentUser.UserId is not { } actorId)
        {
            return Result.Failure<FileDto>(FileErrors.Forbidden);
        }

        var headerBuffer = new byte[16];
        var headerLength = await ReadHeaderAsync(command.Content, headerBuffer, cancellationToken);
        var validation = FileValidator.Validate(
            command.FileName,
            command.ContentType,
            command.SizeBytes,
            headerBuffer.AsSpan(0, headerLength));
        if (!validation.IsSuccess)
        {
            return Result.Failure<FileDto>(validation.Error!);
        }

        Stream uploadStream = command.Content;
        if (uploadStream.CanSeek)
        {
            uploadStream.Position = 0;
        }
        else if (headerLength > 0)
        {
            uploadStream = new PrependedReadStream(headerBuffer.AsMemory(0, headerLength), command.Content);
        }

        var safeFileName = Path.GetFileName(command.FileName.Trim());
        var extension = Path.GetExtension(safeFileName).ToLowerInvariant();
        var mimeType = FileValidator.NormalizeMimeType(safeFileName, command.ContentType);
        var now = timeProvider.GetUtcNow();
        var fileId = Guid.CreateVersion7();
        var objectKey = $"files/{now:yyyy/MM}/{fileId:N}{extension}";

        string? thumbnailKey = null;
        if (uploadStream.CanSeek)
        {
            var thumbnail = await thumbnailGenerator.GenerateThumbnailAsync(
                uploadStream,
                extension,
                mimeType,
                maxDimensionPx: 400,
                cancellationToken);
            uploadStream.Position = 0;

            if (thumbnail is not null && thumbnail.Bytes.Length > 0)
            {
                thumbnailKey = $"thumbnails/{now:yyyy/MM}/{fileId:N}.png";
                using var thumbStream = new MemoryStream(thumbnail.Bytes, writable: false);
                await fileStore.PutAsync(thumbnailKey, thumbStream, thumbnail.ContentType, cancellationToken);
            }
        }
        else
        {
            using var emptyPlaceholder = new MemoryStream();
            var thumbnail = await thumbnailGenerator.GenerateThumbnailAsync(
                emptyPlaceholder,
                extension,
                mimeType,
                maxDimensionPx: 400,
                cancellationToken);

            if (thumbnail is not null && thumbnail.Bytes.Length > 0)
            {
                thumbnailKey = $"thumbnails/{now:yyyy/MM}/{fileId:N}.png";
                using var thumbStream = new MemoryStream(thumbnail.Bytes, writable: false);
                await fileStore.PutAsync(thumbnailKey, thumbStream, thumbnail.ContentType, cancellationToken);
            }
        }

        var created = StoredFile.Create(
            safeFileName,
            mimeType,
            command.SizeBytes,
            objectKey,
            thumbnailKey,
            actorId,
            now,
            orderId: null,
            id: fileId);

        if (!created.IsSuccess)
        {
            return Result.Failure<FileDto>(created.Error!);
        }

        await fileStore.PutAsync(objectKey, uploadStream, mimeType, cancellationToken);

        try
        {
            await unitOfWork.WithTransactionAsync(async ct =>
            {
                await files.AddAsync(created.Value, ct);
                await unitOfWork.SaveChangesAsync(ct);
                return true;
            }, cancellationToken);
        }
        catch
        {
            await SafeDeleteAsync(objectKey);
            if (thumbnailKey is not null)
            {
                await SafeDeleteAsync(thumbnailKey);
            }

            throw;
        }

        return Result.Success(new FileDto(
            created.Value.Id,
            created.Value.OriginalName,
            created.Value.MimeType,
            created.Value.SizeBytes,
            created.Value.ThumbnailObjectKey is not null));
    }

    private async Task SafeDeleteAsync(string key)
    {
        try
        {
            await fileStore.DeleteAsync(key, CancellationToken.None);
        }
        catch
        {
            // Best-effort cleanup of orphaned object on persistence failure.
        }
    }

    private static async Task<int> ReadHeaderAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private sealed class PrependedReadStream(ReadOnlyMemory<byte> prefix, Stream inner) : Stream
    {
        private int _prefixOffset;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_prefixOffset < prefix.Length)
            {
                var toCopy = Math.Min(count, prefix.Length - _prefixOffset);
                prefix.Span.Slice(_prefixOffset, toCopy).CopyTo(buffer.AsSpan(offset, toCopy));
                _prefixOffset += toCopy;
                return toCopy;
            }

            return inner.Read(buffer, offset, count);
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            if (_prefixOffset < prefix.Length)
            {
                var toCopy = Math.Min(buffer.Length, prefix.Length - _prefixOffset);
                prefix.Span.Slice(_prefixOffset, toCopy).CopyTo(buffer.Span);
                _prefixOffset += toCopy;
                return toCopy;
            }

            return await inner.ReadAsync(buffer, cancellationToken);
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

public sealed class GetFileHandler(
    ICurrentUser currentUser,
    IFileRepository files,
    IFileStore fileStore)
{
    public async Task<Result<FileContentResult>> HandleAsync(
        GetFileQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
        {
            return Result.Failure<FileContentResult>(FileErrors.Forbidden);
        }

        var file = await files.FindByIdAsync(query.Id, cancellationToken);
        if (file is null)
        {
            return Result.Failure<FileContentResult>(FileErrors.NotFound);
        }

        if (!FileAuthorization.CanAccess(file, currentUser))
        {
            return Result.Failure<FileContentResult>(FileErrors.Forbidden);
        }

        var content = await fileStore.GetAsync(file.ObjectKey, cancellationToken);
        if (content is null)
        {
            return Result.Failure<FileContentResult>(FileErrors.NotFound);
        }

        return Result.Success(new FileContentResult(content, file.OriginalName, file.MimeType, file.SizeBytes));
    }
}

public sealed class GetFileThumbnailHandler(
    ICurrentUser currentUser,
    IFileRepository files,
    IFileStore fileStore)
{
    public async Task<Result<FileContentResult>> HandleAsync(
        GetFileThumbnailQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated)
        {
            return Result.Failure<FileContentResult>(FileErrors.Forbidden);
        }

        var file = await files.FindByIdAsync(query.Id, cancellationToken);
        if (file is null)
        {
            return Result.Failure<FileContentResult>(FileErrors.NotFound);
        }

        if (!FileAuthorization.CanAccess(file, currentUser))
        {
            return Result.Failure<FileContentResult>(FileErrors.Forbidden);
        }

        if (string.IsNullOrWhiteSpace(file.ThumbnailObjectKey))
        {
            return Result.Failure<FileContentResult>(FileErrors.NotFound);
        }

        var content = await fileStore.GetAsync(file.ThumbnailObjectKey, cancellationToken);
        if (content is null)
        {
            return Result.Failure<FileContentResult>(FileErrors.NotFound);
        }

        var thumbName = $"{Path.GetFileNameWithoutExtension(file.OriginalName)}-thumb.png";
        return Result.Success(new FileContentResult(content, thumbName, "image/png", 0));
    }
}
