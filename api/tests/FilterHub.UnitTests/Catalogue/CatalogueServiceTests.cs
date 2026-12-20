using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.UnitTests.Fakes;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FilterHub.UnitTests.Catalogue;

public class CatalogueServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryShop _shop = new();
    private readonly CategoryService _categories;
    private readonly ProductService _products;
    private readonly BannerService _banners;

    public CatalogueServiceTests()
    {
        _categories = new CategoryService(_shop, _shop);
        _products = new ProductService(_shop, _shop, _shop, _clock);
        _banners = new BannerService(_shop, _shop, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ProductRequest Request(int categoryId = 1, string name = "Filter", string? slug = null) =>
        new(categoryId, " فلتر ", name, 100m, 5, slug,
            Specs: [new("اللون", "Colour", "White")],
            Images: [new("/media/b.webp", 800, 600), new("/media/a.webp", 400, 300)]);

    [Fact]
    public async Task Creating_a_category_generates_a_slug_and_updating_keeps_it()
    {
        var created = await _categories.CreateAsync(new CategoryRequest("أباريق", "Filter Pitchers"), Ct);
        var updated = await _categories.UpdateAsync(created.Id, new CategoryRequest("أباريق", "Jugs", SortOrder: 3), Ct);

        created.Slug.ShouldBe("filter-pitchers");
        updated.ShouldBe(created with { NameEn = "Jugs", SortOrder = 3 });
    }

    [Fact]
    public async Task A_category_can_change_its_slug_but_not_to_one_in_use()
    {
        _shop.AddCategory("first");
        var second = _shop.AddCategory("second");

        (await _categories.UpdateAsync(second.Id, new CategoryRequest("ب", "B", "second"), Ct)).Slug.ShouldBe("second");
        (await _categories.UpdateAsync(second.Id, new CategoryRequest("ب", "B", "renamed"), Ct)).Slug.ShouldBe("renamed");
        await Should.ThrowAsync<ConflictException>(() => _categories.UpdateAsync(second.Id, new CategoryRequest("ب", "B", "first"), Ct));
    }

    [Fact]
    public async Task A_category_with_products_cannot_be_deleted()
    {
        var category = _shop.AddCategory();
        var product = await _products.CreateAsync(Request(category.Id), Ct);

        await Should.ThrowAsync<ConflictException>(() => _categories.DeleteAsync(category.Id, Ct));

        await _products.DeleteAsync(product.Id, Ct);
        await _categories.DeleteAsync(category.Id, Ct);
        (await _categories.ListAsync(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Creating_a_product_trims_names_and_keeps_the_image_order()
    {
        _shop.AddCategory();

        var product = await _products.CreateAsync(Request(), Ct);

        product.NameAr.ShouldBe("فلتر");
        product.Slug.ShouldBe("filter");
        product.CreatedAt.ShouldBe(_clock.GetUtcNow());
        product.Images.Select(i => i.Url).ShouldBe(["/media/b.webp", "/media/a.webp"]);
        product.Specs.ShouldHaveSingleItem().Value.ShouldBe("White");
    }

    [Fact]
    public async Task Updating_a_product_replaces_its_images_and_keeps_its_slug()
    {
        _shop.AddCategory();
        var product = await _products.CreateAsync(Request(), Ct);
        _clock.Advance(TimeSpan.FromHours(1));

        var updated = await _products.UpdateAsync(product.Id, Request(name: "New name") with { Images = [new("/media/c.webp", 10, 10)] }, Ct);

        updated.Slug.ShouldBe("filter");
        updated.Images.ShouldHaveSingleItem().Url.ShouldBe("/media/c.webp");
        updated.UpdatedAt.ShouldBe(product.CreatedAt.AddHours(1));
        updated.CreatedAt.ShouldBe(product.CreatedAt);
        (await _products.UpdateAsync(product.Id, Request(slug: "new-slug"), Ct)).Slug.ShouldBe("new-slug");
    }

    [Fact]
    public async Task A_product_needs_an_existing_category() =>
        await Should.ThrowAsync<InvalidInputException>(() => _products.CreateAsync(Request(categoryId: 99), Ct));

    [Fact]
    public async Task A_product_with_orders_cannot_be_deleted()
    {
        _shop.AddCategory();
        var product = await _products.CreateAsync(Request(), Ct);
        _shop.OrderedProductIds.Add(product.Id);

        await Should.ThrowAsync<ConflictException>(() => _products.DeleteAsync(product.Id, Ct));
    }

    [Fact]
    public async Task Public_details_hide_an_offer_once_it_expires()
    {
        _shop.AddCategory();
        await _products.CreateAsync(Request() with { OfferPrice = 80m, OfferEndsAt = _clock.GetUtcNow().AddHours(1) }, Ct);

        var during = await _products.GetBySlugAsync("filter", Ct);
        _clock.Advance(TimeSpan.FromHours(1));
        var after = await _products.GetBySlugAsync("filter", Ct);

        during.CurrentPrice.ShouldBe(80m);
        during.OfferPrice.ShouldBe(80m);
        after.CurrentPrice.ShouldBe(100m);
        after.OfferPrice.ShouldBeNull();
        after.OfferEndsAt.ShouldBeNull();
    }

    [Fact]
    public async Task Inactive_products_are_hidden_from_visitors_but_not_from_editors()
    {
        _shop.AddCategory();
        var product = await _products.CreateAsync(Request() with { IsActive = false }, Ct);

        await Should.ThrowAsync<NotFoundException>(() => _products.GetBySlugAsync("filter", Ct));
        (await _products.GetAsync(product.Id, Ct)).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Banners_are_active_only_inside_their_dates()
    {
        var now = _clock.GetUtcNow();
        var banner = await _banners.CreateAsync(new BannerRequest("عرض", "Offer", "/media/a.webp", now.AddHours(1), now.AddHours(2)), Ct);

        (await _banners.ListActiveAsync(Ct)).ShouldBeEmpty();
        (await _banners.ListAsync(Ct)).ShouldHaveSingleItem();

        await _banners.UpdateAsync(banner.Id, new BannerRequest("عرض", "Offer", "/media/a.webp", now, now.AddHours(2), "/offers"), Ct);
        (await _banners.ListActiveAsync(Ct)).ShouldHaveSingleItem().Link.ShouldBe("/offers");

        _clock.Advance(TimeSpan.FromHours(2));
        (await _banners.ListActiveAsync(Ct)).ShouldBeEmpty();

        await _banners.DeleteAsync(banner.Id, Ct);
        (await _banners.ListAsync(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Missing_rows_are_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() => _categories.DeleteAsync(99, Ct));
        await Should.ThrowAsync<NotFoundException>(() => _products.GetAsync(99, Ct));
        await Should.ThrowAsync<NotFoundException>(() => _banners.DeleteAsync(99, Ct));
    }
}
