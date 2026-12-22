using FilterHub.Application.Common;
using Shouldly;

namespace FilterHub.UnitTests.Common;

public class SlugsTests
{
    [Theory]
    [InlineData("RO System, 7 Stages", "ro-system-7-stages")]
    [InlineData("  --Hello   World!  ", "hello-world")]
    [InlineData("Café Crème", "cafe-creme")]
    [InlineData("فلتر ماء", "")]
    [InlineData("فلتر PRO 5", "pro-5")]
    public void Generate_keeps_only_url_safe_characters(string text, string expected) => Slugs.Generate(text).ShouldBe(expected);

    [Fact]
    public void Generate_limits_the_length_without_a_trailing_hyphen()
    {
        var slug = Slugs.Generate(new string('a', Slugs.MaxLength - 1) + " tail");

        slug.ShouldBe(new string('a', Slugs.MaxLength - 1));
    }

    [Fact]
    public async Task A_generated_slug_gets_a_number_until_it_is_free()
    {
        var taken = new HashSet<string> { "filter", "filter-2" };

        (await Slugs.ResolveAsync(null, "Filter", "product", s => Task.FromResult(taken.Contains(s)))).ShouldBe("filter-3");
    }

    [Fact]
    public async Task A_name_without_latin_letters_uses_the_fallback() =>
        (await Slugs.ResolveAsync(null, "فلتر", "product", _ => Task.FromResult(false))).ShouldBe("product");

    [Fact]
    public async Task A_requested_slug_that_is_taken_is_a_conflict() =>
        await Should.ThrowAsync<ConflictException>(() => Slugs.ResolveAsync("filter", "Filter", "product", _ => Task.FromResult(true)));
}
