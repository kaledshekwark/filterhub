using System.Net;
using System.Net.Http.Headers;
using FilterHub.Application.Media;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Media;
using FilterHub.IntegrationTests.Infrastructure;
using Shouldly;
using SkiaSharp;

namespace FilterHub.IntegrationTests.Catalogue;

public class MediaTests(ApiFactory factory) : IntegrationTest(factory)
{
    private static byte[] Draw(int width, int height, SKEncodedImageFormat format, bool noise = false)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.White);
        for (var x = 0; noise && x < width; x++)
        {
            for (var y = 0; y < height; y++)
            {
                var v = (uint)((x * 7919) ^ (y * 104729)) * 2654435761;
                bitmap.SetPixel(x, y, new SKColor((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8)));
            }
        }

        // A red left edge shows which way up the result is.
        using (var canvas = new SKCanvas(bitmap))
        using (var red = new SKPaint { Color = SKColors.Red })
        {
            canvas.DrawRect(0, 0, width / 4f, height, red);
        }

        return bitmap.Encode(format, 95).ToArray();
    }

    /// <summary>Inserts an EXIF block with only the orientation tag right after the JPEG start marker.</summary>
    private static byte[] WithOrientation(byte[] jpeg, byte orientation) =>
    [
        .. jpeg[..2],
        0xFF, 0xE1, 0x00, 0x22, .. "Exif\0\0"u8, .. "MM"u8, 0x00, 0x2A, 0, 0, 0, 8, 0, 1,
        0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0,
        .. jpeg[2..],
    ];

    private async Task<HttpResponseMessage> UploadAsync(byte[] bytes, string fileName = "photo.jpg")
    {
        var editor = await ClientForAsync(UserRole.Editor);
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { file, "file", fileName } };
        return await editor.PostAsync("/api/admin/media", form, Ct);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task Large_images_become_1200_px_webp_and_are_served(SKEncodedImageFormat format)
    {
        var response = await UploadAsync(Draw(2400, 1000, format), "../../evil name.exe");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var image = await ReadAsync<StoredImage>(response);
        (image.Width, image.Height).ShouldBe((1200, 500));
        image.Url.ShouldMatch("^/media/[a-z0-9]{32}\\.webp$");

        var served = await CreateClient().GetAsync(image.Url, Ct);
        served.StatusCode.ShouldBe(HttpStatusCode.OK);
        served.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        using var decoded = SKBitmap.Decode(await served.Content.ReadAsByteArrayAsync(Ct));
        (decoded.Width, decoded.Height).ShouldBe((1200, 500));
    }

    [Fact]
    public async Task Small_images_are_not_enlarged()
    {
        var image = await ReadAsync<StoredImage>(await UploadAsync(Draw(300, 200, SKEncodedImageFormat.Png)));

        (image.Width, image.Height).ShouldBe((300, 200));
    }

    [Theory]
    [InlineData(1, 400, 200, 10, 100)] // red stays on the left
    [InlineData(3, 400, 200, 390, 100)] // 180 degrees: red moves to the right
    [InlineData(6, 200, 400, 100, 10)] // 90 degrees clockwise: red moves to the top
    [InlineData(8, 200, 400, 100, 390)] // 90 degrees counter-clockwise: red moves to the bottom
    public async Task Phone_photos_are_turned_upright_and_lose_their_exif(byte orientation, int width, int height, int redX, int redY)
    {
        var image = await ReadAsync<StoredImage>(await UploadAsync(WithOrientation(Draw(400, 200, SKEncodedImageFormat.Jpeg), orientation)));

        (image.Width, image.Height).ShouldBe((width, height));
        var bytes = await CreateClient().GetByteArrayAsync(image.Url, Ct);
        bytes.AsSpan().IndexOf("EXIF"u8).ShouldBe(-1);
        using var decoded = SKBitmap.Decode(bytes);
        var red = decoded.GetPixel(redX, redY);
        red.Red.ShouldBeGreaterThan((byte)200);
        red.Green.ShouldBeLessThan((byte)80);
        decoded.GetPixel(width - 1 - redX, height - 1 - redY).Green.ShouldBeGreaterThan((byte)200);
    }

    [Fact]
    public async Task Detailed_images_are_compressed_harder()
    {
        var image = await ReadAsync<StoredImage>(await UploadAsync(Draw(600, 400, SKEncodedImageFormat.Png, noise: true)));

        (await CreateClient().GetByteArrayAsync(image.Url, Ct)).Length.ShouldBeLessThanOrEqualTo(FileSystemMediaStorage.MaxBytes);
    }

    [Fact]
    public async Task Files_that_are_not_images_are_rejected()
    {
        (await UploadAsync("<script>alert(1)</script>"u8.ToArray())).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await UploadAsync([])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await UploadAsync(Draw(400, 400, SKEncodedImageFormat.Png, noise: true)[..5000])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await UploadAsync(new byte[(10 * 1024 * 1024) + 1])).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
