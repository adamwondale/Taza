using SkiaSharp;
using Taza.Application.Files;

namespace Taza.Infrastructure.Storage;

internal sealed class ThumbnailGenerator : IThumbnailGenerator
{
    public Task<GeneratedThumbnail?> GenerateThumbnailAsync(
        Stream content,
        string extension,
        string mimeType,
        int maxDimensionPx = 400,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedExt = extension.Trim().ToLowerInvariant();
        if (normalizedExt == ".pdf" || string.Equals(mimeType, "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult<GeneratedThumbnail?>(RenderPdfIconFallback(maxDimensionPx));
        }

        if (normalizedExt is not (".jpg" or ".jpeg" or ".png"))
        {
            return Task.FromResult<GeneratedThumbnail?>(null);
        }

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        using var managedStream = new SKManagedStream(content, disposeManagedStream: false);
        using var bitmap = SKBitmap.Decode(managedStream);
        if (bitmap is null || bitmap.Width <= 0 || bitmap.Height <= 0)
        {
            return Task.FromResult<GeneratedThumbnail?>(null);
        }

        var maxSide = Math.Max(bitmap.Width, bitmap.Height);
        var scale = maxSide > maxDimensionPx ? (double)maxDimensionPx / maxSide : 1.0;
        var targetWidth = Math.Max(1, (int)Math.Round(bitmap.Width * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(bitmap.Height * scale));

        using var sourceImage = SKImage.FromBitmap(bitmap);
        using var surface = SKSurface.Create(new SKImageInfo(targetWidth, targetHeight));
        if (surface is null)
        {
            return Task.FromResult<GeneratedThumbnail?>(null);
        }

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(
            sourceImage,
            new SKRect(0, 0, targetWidth, targetHeight),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Flush();

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Png, 90);
        return Task.FromResult<GeneratedThumbnail?>(new GeneratedThumbnail(encoded.ToArray(), "image/png"));
    }

    private static GeneratedThumbnail RenderPdfIconFallback(int maxDimensionPx)
    {
        var size = Math.Clamp(maxDimensionPx, 128, 400);
        using var surface = SKSurface.Create(new SKImageInfo(size, size));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(246, 248, 250));

        var pad = size * 0.16f;
        var docRect = new SKRect(pad, pad * 0.75f, size - pad, size - pad * 0.75f);

        using var cardPaint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
        };
        using var borderPaint = new SKPaint
        {
            Color = new SKColor(208, 215, 222),
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(2f, size * 0.015f),
        };

        var cornerRadius = size * 0.04f;
        canvas.DrawRoundRect(docRect, cornerRadius, cornerRadius, cardPaint);
        canvas.DrawRoundRect(docRect, cornerRadius, cornerRadius, borderPaint);

        var badgeHeight = docRect.Height * 0.28f;
        var badgeRect = new SKRect(
            docRect.Left + size * 0.06f,
            docRect.MidY - badgeHeight * 0.5f,
            docRect.Right - size * 0.06f,
            docRect.MidY + badgeHeight * 0.5f);

        using var badgePaint = new SKPaint
        {
            Color = new SKColor(207, 34, 46),
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
        };
        canvas.DrawRoundRect(badgeRect, cornerRadius, cornerRadius, badgePaint);

        using var typeface = SKTypeface.FromFamilyName("DejaVu Sans", SKFontStyle.Bold)
            ?? SKTypeface.Default;
        using var font = new SKFont(typeface, size * 0.18f);
        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = true,
        };

        canvas.DrawText(
            "PDF",
            badgeRect.MidX,
            badgeRect.MidY + font.Size * 0.35f,
            SKTextAlign.Center,
            font,
            textPaint);

        canvas.Flush();

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Png, 90);
        return new GeneratedThumbnail(encoded.ToArray(), "image/png");
    }
}
