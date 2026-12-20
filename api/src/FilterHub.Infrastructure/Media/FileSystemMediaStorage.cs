using FilterHub.Application.Common;
using FilterHub.Application.Media;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace FilterHub.Infrastructure.Media;

/// <summary>
/// Decodes and re-encodes every upload. The original bytes and file name are never stored, so a file that
/// only pretends to be an image is rejected, and EXIF data such as GPS coordinates is removed.
/// </summary>
public sealed class FileSystemMediaStorage(IOptions<MediaOptions> options) : IMediaStorage
{
    public const int MaxWidth = 1200;
    public const int MaxBytes = 150_000;

    /// <summary>A tiny file can decode to gigabytes of pixels, so the size is checked from the header first.</summary>
    private const long MaxPixels = 50_000_000;

    private static readonly int[] Qualities = [80, 65, 50];

    public async Task<StoredImage> SaveImageAsync(Stream content, CancellationToken ct)
    {
        using var data = SKData.Create(content);
        using var codec = data is null ? null : SKCodec.Create(data);
        if (codec?.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
        {
            throw InvalidImage();
        }

        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            throw new InvalidInputException("The image has too many pixels (50 megapixels at most).");
        }

        using var image = DecodeUpright(codec);
        using var webp = Encode(image);

        var name = $"{Guid.NewGuid():N}.webp";
        Directory.CreateDirectory(options.Value.RootPath);
        await File.WriteAllBytesAsync(Path.Combine(options.Value.RootPath, name), webp.ToArray(), ct);
        return new StoredImage(MediaRules.UrlPrefix + name, image.Width, image.Height);
    }

    private static InvalidInputException InvalidImage() => new("The file is not a valid JPEG, PNG or WebP image.");

    /// <summary>Decodes to sRGB, applies the camera rotation (it lives in the EXIF data we drop) and shrinks to MaxWidth.</summary>
    private static SKImage DecodeUpright(SKCodec codec)
    {
        using var srgb = SKColorSpace.CreateSrgb();
        var alpha = codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul;
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, alpha, srgb);
        using var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            throw InvalidImage(); // damaged or cut off
        }

        bitmap.SetImmutable();
        using var original = SKImage.FromBitmap(bitmap);

        var onItsSide = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = onItsSide ? (info.Height, info.Width) : (info.Width, info.Height);
        var scale = Math.Min(1f, (float)MaxWidth / width);

        using var surface = SKSurface.Create(new SKImageInfo(
            (int)MathF.Round(width * scale), Math.Max(1, (int)MathF.Round(height * scale)), SKColorType.Rgba8888, alpha, srgb));
        surface.Canvas.Scale(scale);
        surface.Canvas.Concat(UprightMatrix(codec.EncodedOrigin, info.Width, info.Height));
        surface.Canvas.DrawImage(original, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return surface.Snapshot();
    }

    /// <summary>Maps stored pixels to their upright position for each of the eight EXIF orientations.</summary>
    private static SKMatrix UprightMatrix(SKEncodedOrigin origin, float w, float h) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1), // mirrored
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1), // 180 degrees
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1), // upside down, mirrored
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1), // mirrored on its side
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1), // needs 90 degrees clockwise
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1), // mirrored on its other side
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1), // needs 90 degrees counter-clockwise
        _ => SKMatrix.Identity,
    };

    /// <summary>Lowers the quality step by step until the file fits the 150 KB target; the last step is kept either way.</summary>
    private static SKData Encode(SKImage image)
    {
        for (var i = 0; ; i++)
        {
            var webp = image.Encode(SKEncodedImageFormat.Webp, Qualities[i]);
            if (webp.Size <= MaxBytes || i == Qualities.Length - 1)
            {
                return webp;
            }

            webp.Dispose();
        }
    }
}
