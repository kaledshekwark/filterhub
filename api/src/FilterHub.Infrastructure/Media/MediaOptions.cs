namespace FilterHub.Infrastructure.Media;

public sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Folder for processed images. A relative path is resolved against the API's content root.</summary>
    public string RootPath { get; set; } = "storage/media";
}
