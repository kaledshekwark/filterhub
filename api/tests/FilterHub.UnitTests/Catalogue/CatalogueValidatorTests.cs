using FilterHub.Application.Catalogue;
using Shouldly;

namespace FilterHub.UnitTests.Catalogue;

public class CatalogueValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
    private static readonly ProductRequest Valid = new(1, "فلتر", "Filter", 100m, 5);

    private static List<string> Errors(ProductRequest request) =>
        [.. new ProductRequestValidator().Validate(request).Errors.Select(e => e.PropertyName).Distinct()];

    [Fact]
    public void A_minimal_product_is_valid() => Errors(Valid).ShouldBeEmpty();

    [Fact]
    public void A_full_product_is_valid() => Errors(Valid with
    {
        Slug = "filter-1",
        OfferPrice = 99.99m,
        OfferEndsAt = Now,
        Specs = [new("ا", "a", "v")],
        Images = [new("/media/0123abc.webp", 1, 1)],
    }).ShouldBeEmpty();

    [Fact]
    public void Bad_product_fields_are_reported()
    {
        Errors(Valid with { CategoryId = 0, NameAr = "", NameEn = " ", Price = 0, Stock = -1, Slug = "Not A Slug" })
            .ShouldBe(["CategoryId", "NameAr", "NameEn", "Slug", "Price", "Stock"], ignoreOrder: true);
        Errors(Valid with { Price = 10.555m }).ShouldBe(["Price"]);
        Errors(Valid with { OfferPrice = 100m, OfferEndsAt = Now }).ShouldBe(["OfferPrice"]);
        Errors(Valid with { OfferPrice = 50m }).ShouldBe(["OfferEndsAt"]);
        Errors(Valid with { OfferEndsAt = Now }).ShouldBe(["OfferEndsAt"]);
        Errors(Valid with { Specs = [null!] }).ShouldBe(["Specs[0]"]);
        Errors(Valid with { Images = [null!] }).ShouldBe(["Images[0]"]);
        Errors(Valid with { Images = [.. Enumerable.Repeat(new ProductImageDto("/media/a.webp", 1, 1), 11)] }).ShouldBe(["Images"]);
    }

    [Theory]
    [InlineData("https://evil.example/a.webp")]
    [InlineData("/media/../secrets.webp")]
    [InlineData("/media/a.svg")]
    public void Only_uploaded_images_are_accepted(string url) =>
        Errors(Valid with { Images = [new(url, 1, 1)] }).ShouldBe(["Images[0].Url"]);

    [Theory]
    [InlineData(null, true)]
    [InlineData("/products/filter", true)]
    [InlineData("https://example.com/offer", true)]
    [InlineData("http://example.com", false)]
    [InlineData("//evil.example", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("javascript:alert(1)", false)]
    public void Banner_links_must_be_safe(string? link, bool valid) =>
        new BannerRequestValidator().Validate(new BannerRequest("ع", "O", "/media/a.webp", Now, Now.AddDays(1), link)).IsValid.ShouldBe(valid);

    [Fact]
    public void A_banner_must_end_after_it_starts() =>
        new BannerRequestValidator().Validate(new BannerRequest("ع", "O", "/media/a.webp", Now, Now)).IsValid.ShouldBeFalse();

    [Fact]
    public void Product_queries_are_checked()
    {
        var validator = new ProductListQueryValidator();
        validator.Validate(new ProductListQuery()).IsValid.ShouldBeTrue();
        validator.Validate(new ProductListQuery { MinPrice = 5, MaxPrice = 5, Sort = ProductSort.PriceAsc, Lang = "en" }).IsValid.ShouldBeTrue();
        foreach (var bad in new ProductListQuery[]
        {
            new() { Page = 0 }, new() { PageSize = 51 }, new() { PageSize = 0 }, new() { Page = int.MaxValue },
            new() { Sort = "random" }, new() { Lang = "fr" }, new() { MinPrice = -1 }, new() { MinPrice = 10, MaxPrice = 5 },
        })
        {
            validator.Validate(bad).IsValid.ShouldBeFalse();
        }
    }
}
