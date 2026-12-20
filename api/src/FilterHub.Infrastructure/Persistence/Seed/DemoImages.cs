using FilterHub.Application.Media;
using SkiaSharp;

namespace FilterHub.Infrastructure.Persistence.Seed;

/// <summary>Draws plain gradient placeholders, so the demo has real WebP files without shipping anyone's photos.</summary>
internal static class DemoImages
{
    private const int Size = 800;
    private static readonly SKColor[] Colours = [new(14, 116, 144), new(4, 120, 87), new(37, 99, 235), new(71, 85, 105), new(13, 148, 136)];

    public static async Task<List<StoredImage>> SaveAsync(IMediaStorage storage, CancellationToken ct)
    {
        var stored = new List<StoredImage>();
        foreach (var colour in Colours)
        {
            using var surface = SKSurface.Create(new SKImageInfo(Size, Size));
            using var shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, Size), [SKColors.White, colour], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader };
            surface.Canvas.DrawPaint(paint);

            using var image = surface.Snapshot();
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            await using var content = png.AsStream();
            stored.Add(await storage.SaveImageAsync(content, ct));
        }

        return stored;
    }
}
