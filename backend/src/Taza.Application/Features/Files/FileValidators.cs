using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;

namespace Taza.Application.Features.Files;

public static class FileValidator
{
    public const long StandardMaxBytes = 50L * 1024 * 1024;
    public const long DesignSourceMaxBytes = 200L * 1024 * 1024;

    private static readonly Dictionary<string, (long MaxBytes, string DefaultMime)> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = (StandardMaxBytes, "image/jpeg"),
            [".jpeg"] = (StandardMaxBytes, "image/jpeg"),
            [".png"] = (StandardMaxBytes, "image/png"),
            [".pdf"] = (StandardMaxBytes, "application/pdf"),
            [".ai"] = (DesignSourceMaxBytes, "application/postscript"),
            [".psd"] = (DesignSourceMaxBytes, "image/vnd.adobe.photoshop"),
            [".cdr"] = (DesignSourceMaxBytes, "application/cdr"),
        };

    private static readonly HashSet<string> BlockedMimeTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "application/x-msdownload",
            "application/x-dosexec",
            "application/x-executable",
            "application/x-sh",
            "application/x-bat",
            "text/x-shellscript",
        };

    public static Result Validate(
        string? fileName,
        string? contentType,
        long sizeBytes,
        ReadOnlySpan<byte> headerBytes = default)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Result.Failure(ValidationErrors.For("file", "File name is required."));
        }

        if (sizeBytes <= 0)
        {
            return Result.Failure(ValidationErrors.For("file", "Uploaded file cannot be empty."));
        }

        var extension = Path.GetExtension(fileName.Trim());
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.TryGetValue(extension, out var rule))
        {
            return Result.Failure(ValidationErrors.For(
                "file",
                "Allowed file types are JPG, PNG, PDF, AI, PSD, and CDR."));
        }

        if (!string.IsNullOrWhiteSpace(contentType) && BlockedMimeTypes.Contains(contentType.Trim()))
        {
            return Result.Failure(ValidationErrors.For("file", "Executable files are not allowed."));
        }

        if (HasExecutableSignature(headerBytes))
        {
            return Result.Failure(ValidationErrors.For("file", "Executable file signatures are not allowed."));
        }

        if (sizeBytes > rule.MaxBytes)
        {
            var maxMb = rule.MaxBytes / (1024 * 1024);
            return Result.Failure(ValidationErrors.For(
                "file",
                $"File '{fileName}' exceeds the {maxMb} MB limit for {extension.ToUpperInvariant()} files."));
        }

        return Result.Success();
    }

    public static string NormalizeMimeType(string fileName, string? contentType)
    {
        var extension = Path.GetExtension(fileName.Trim());
        var trimmed = contentType?.Trim();
        if (!string.IsNullOrWhiteSpace(trimmed)
            && !string.Equals(trimmed, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return AllowedExtensions.TryGetValue(extension, out var rule)
            ? rule.DefaultMime
            : "application/octet-stream";
    }

    private static bool HasExecutableSignature(ReadOnlySpan<byte> headerBytes)
    {
        // MZ (Windows PE/DOS executable)
        if (headerBytes.Length >= 2 && headerBytes[0] == 0x4D && headerBytes[1] == 0x5A)
        {
            return true;
        }

        // ELF executable
        if (headerBytes.Length >= 4
            && headerBytes[0] == 0x7F
            && headerBytes[1] == 0x45
            && headerBytes[2] == 0x4C
            && headerBytes[3] == 0x46)
        {
            return true;
        }

        // Shell script shebang
        if (headerBytes.Length >= 2 && headerBytes[0] == 0x23 && headerBytes[1] == 0x21)
        {
            return true;
        }

        return false;
    }
}
