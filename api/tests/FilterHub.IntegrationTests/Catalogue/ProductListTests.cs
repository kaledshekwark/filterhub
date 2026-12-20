using System.Net;
using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace FilterHub.IntegrationTests.Catalogue;

public class ProductListTests(ApiFactory factory) : IntegrationTest(factory)
{
    /// <summary>
    /// What customers pay: cheap 50, offer 60 (list price 200), expired 150 (its offer of 10 is over), dear 300. hidden is inactive.
    /// </summary>
    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var now = DateTimeOffset.UtcNow;
        var filters = Data.Category();
        var taps = Data.Category("taps");

        var cheap = Data.Product(filters, "cheap", 50m);
        var offer = Data.Product(filters, "offer", 200m);
        (offer.OfferPrice, offer.OfferEndsAt) = (60m, now.AddDays(1));
        var expired = Data.Product(taps, "expired", 150m);
        (expired.OfferPrice, expired.OfferEndsAt) = (10m, now.AddDays(-1));
        var dear = Data.Product(taps, "dear", 300m);
        (dear.NameAr, dear.NameEn) = ("صنبور 50% فاخر", "Aaa luxury tap");
        dear.Images = [new() { Url = "/media/second.webp", Width = 2, Height = 2, SortOrder = 1 }, new() { Url = "/media/first.webp", Width = 1, Height = 1, SortOrder = 0 }];
        var hidden = Data.Product(filters, "hidden", 70m);
        hidden.IsActive = false;

        Product[] products = [cheap, offer, expired, dear, hidden];
        for (var i = 0; i < products.Length; i++)
        {
            products[i].CreatedAt = now.AddMinutes(i);
        }

        await SaveAsync([.. products]);
    }

    private async Task<PagedResult<ProductListItemDto>> ListAsync(string query = "")
    {
        var response = await CreateClient().GetAsync($"/api/products{query}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadAsync<PagedResult<ProductListItemDto>>(response);
    }

    [Theory]
    [InlineData("", "dear,expired,offer,cheap")]
    [InlineData("?sort=price_asc", "cheap,offer,expired,dear")]
    [InlineData("?sort=price_desc", "dear,expired,offer,cheap")]
    [InlineData("?sort=name&lang=en", "dear,cheap,expired,offer")]
    [InlineData("?sort=name", "dear,cheap,expired,offer")]
    [InlineData("?categorySlug=taps", "dear,expired")]
    [InlineData("?categorySlug=unknown", "")]
    [InlineData("?minPrice=60&maxPrice=150&sort=price_asc", "offer,expired")]
    [InlineData("?q=LUXURY", "dear")]
    [InlineData("?q=%D8%B5%D9%86%D8%A8%D9%88%D8%B1", "dear")] // صنبور
    [InlineData("?q=50%25", "dear")] // % is searched literally, not as a wildcard
    [InlineData("?q=_", "")]
    [InlineData("?q=product&categorySlug=filters&maxPrice=55", "cheap")]
    public async Task Filters_and_sorts(string query, string expected)
    {
        var result = await ListAsync(query);

        string.Join(',', result.Items.Select(p => p.Slug)).ShouldBe(expected);
        result.Total.ShouldBe(result.Items.Count);
    }

    [Fact]
    public async Task Pages_do_not_overlap_and_report_the_total()
    {
        var first = await ListAsync("?pageSize=3");
        var second = await ListAsync("?pageSize=3&page=2");
        var beyond = await ListAsync("?pageSize=3&page=3");

        first.ShouldSatisfyAllConditions(p => p.Total.ShouldBe(4), p => p.Page.ShouldBe(1), p => p.PageSize.ShouldBe(3));
        first.Items.Concat(second.Items).Select(p => p.Slug).ShouldBe(["dear", "expired", "offer", "cheap"]);
        beyond.Items.ShouldBeEmpty();
        beyond.Total.ShouldBe(4);
    }

    [Fact]
    public async Task Cards_show_the_running_offer_and_the_first_image()
    {
        var items = (await ListAsync()).Items.ToDictionary(p => p.Slug);

        items["offer"].ShouldSatisfyAllConditions(p => p.CurrentPrice.ShouldBe(60m), p => p.OfferPrice.ShouldBe(60m), p => p.Price.ShouldBe(200m));
        items["expired"].ShouldSatisfyAllConditions(p => p.CurrentPrice.ShouldBe(150m), p => p.OfferPrice.ShouldBeNull(), p => p.OfferEndsAt.ShouldBeNull());
        items["dear"].Image.ShouldBe(new ProductImageDto("/media/first.webp", 1, 1));
        items["cheap"].Image.ShouldBeNull();
    }

    [Theory]
    [InlineData("?page=0", "page")]
    [InlineData("?pageSize=51", "pageSize")]
    [InlineData("?sort=random", "sort")]
    [InlineData("?minPrice=10&maxPrice=5", "maxPrice")]
    public async Task Bad_queries_return_400_with_the_field(string query, string field)
    {
        var response = await CreateClient().GetAsync($"/api/products{query}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<ValidationProblemDetails>(response)).Errors.ShouldContainKey(field);
    }

    [Fact]
    public async Task Details_are_public_for_active_products_only()
    {
        var client = CreateClient();

        var details = await ReadAsync<ProductDetailsDto>(await client.GetAsync("/api/products/dear", Ct));
        details.Category.Slug.ShouldBe("taps");
        details.Images.Select(i => i.Url).ShouldBe(["/media/first.webp", "/media/second.webp"]);

        (await client.GetAsync("/api/products/hidden", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/products/missing", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
