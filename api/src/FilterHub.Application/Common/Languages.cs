namespace FilterHub.Application.Common;

public static class Languages
{
    public const string Arabic = "ar";
    public const string English = "en";

    public static bool IsSupported(string language) => language is Arabic or English;
}
