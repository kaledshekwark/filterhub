using FluentValidation;

namespace FilterHub.Application.Media;

/// <summary>An image after processing. Url is relative to the API host, e.g. /media/3f2a.webp.</summary>
public sealed record StoredImage(string Url, int Width, int Height);

public interface IMediaStorage
{
    /// <summary>Resizes the image to at most 1200 px wide, converts it to WebP and stores it.</summary>
    /// <exception cref="Common.InvalidInputException">The content is not a supported image.</exception>
    Task<StoredImage> SaveImageAsync(Stream content, CancellationToken ct);
}

public static class MediaRules
{
    public const string UrlPrefix = "/media/";

    /// <summary>Only images that went through the upload endpoint are accepted, never external URLs.</summary>
    public static IRuleBuilderOptions<T, string> UploadedImageUrl<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Matches("^/media/[a-z0-9-]{1,100}\\.webp$").WithMessage("Use the url returned by POST /api/admin/media.");
}
