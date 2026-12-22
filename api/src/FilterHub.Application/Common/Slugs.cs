using System.Globalization;
using System.Text;
using FluentValidation;

namespace FilterHub.Application.Common;

public static class Slugs
{
    public const int MaxLength = 100;

    /// <summary>"RO System, 7 Stages" becomes "ro-system-7-stages". Only a-z, 0-9 and single hyphens survive.</summary>
    public static string Generate(string text)
    {
        var slug = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                slug.Append(char.ToLowerInvariant(c));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-'); // accents are dropped, anything else separates words
            }
        }

        if (slug.Length > MaxLength)
        {
            slug.Length = MaxLength;
        }

        return slug.ToString().Trim('-');
    }

    /// <summary>
    /// A slug the client asked for must be free (409 otherwise). A generated one gets -2, -3... until it is free.
    /// The unique index still decides if two requests race for the same slug.
    /// </summary>
    public static async Task<string> ResolveAsync(string? requested, string name, string fallback, Func<string, Task<bool>> isTaken)
    {
        if (requested is not null)
        {
            return await isTaken(requested) ? throw new ConflictException($"The slug '{requested}' is already used.") : requested;
        }

        var generated = Generate(name);
        var root = generated.Length == 0 ? fallback : generated;
        var slug = root;
        for (var n = 2; await isTaken(slug); n++)
        {
            slug = $"{root}-{n}";
        }

        return slug;
    }

    public static IRuleBuilderOptions<T, string?> Slug<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(MaxLength)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$").WithMessage("Use lower-case letters, digits and single hyphens only.");
}
