using System.Net;
using System.Net.Http.Json;
using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace FilterHub.IntegrationTests.Catalogue;

public class CatalogueAdminTests(ApiFactory factory) : IntegrationTest(factory)
{
    [Fact]
    public async Task Editor_manages_a_category()
    {
        var editor = await ClientForAsync(UserRole.Editor);

        var created = await editor.PostAsJsonAsync("/api/admin/categories", new CategoryRequest("أباريق", "Filter Pitchers"), Json.Options, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var category = await ReadAsync<CategoryDto>(created);
        category.Slug.ShouldBe("filter-pitchers");

        (await editor.PostAsJsonAsync("/api/admin/categories", new CategoryRequest("أ", "A", "filter-pitchers"), Json.Options, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var url = $"/api/admin/categories/{category.Id}";
        (await editor.PutAsJsonAsync(url, new CategoryRequest("أباريق", "Jugs", "jugs", 2), Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<List<CategoryDto>>(await CreateClient().GetAsync("/api/categories", Ct)))
            .ShouldHaveSingleItem().ShouldBe(category with { NameEn = "Jugs", Slug = "jugs", SortOrder = 2 });

        (await editor.DeleteAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await editor.DeleteAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_category_with_products_returns_409_on_delete()
    {
        var category = Data.Category();
        await SaveAsync(Data.Product(category, "one"));
        var editor = await ClientForAsync(UserRole.Editor);

        (await editor.DeleteAsync($"/api/admin/categories/{category.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Editor_manages_a_product()
    {
        var category = Data.Category();
        await SaveAsync(category);
        var editor = await ClientForAsync(UserRole.Editor);
        var request = new ProductRequest(category.Id, "فلتر", "Carbon Filter", 100m, 5,
            Specs: [new("العمر", "Life", "6 months")],
            Images: [new("/media/a.webp", 800, 600), new("/media/b.webp", 400, 300)]);

        var created = await editor.PostAsJsonAsync("/api/admin/products", request, Json.Options, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var product = await ReadAsync<AdminProductDto>(await editor.GetAsync(created.Headers.Location, Ct));
        product.Slug.ShouldBe("carbon-filter");
        product.Specs.ShouldBe([new("العمر", "Life", "6 months")]);
        product.Images.Select(i => i.Width).ShouldBe([800, 400]);

        // The second product with the same name gets its own slug.
        (await ReadAsync<AdminProductDto>(await editor.PostAsJsonAsync("/api/admin/products", request, Json.Options, Ct))).Slug.ShouldBe("carbon-filter-2");

        var url = $"/api/admin/products/{product.Id}";
        var update = request with { IsActive = false, Specs = null, Images = [new("/media/c.webp", 10, 10)] };
        (await editor.PutAsJsonAsync(url, update, Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        product = await ReadAsync<AdminProductDto>(await editor.GetAsync(url, Ct));
        product.Specs.ShouldBeEmpty();
        product.Images.ShouldHaveSingleItem().Url.ShouldBe("/media/c.webp");

        var inactive = await ReadAsync<PagedResult<AdminProductListItemDto>>(
            await editor.GetAsync($"/api/admin/products?isActive=false&q=carbon&categoryId={category.Id}", Ct));
        inactive.Items.ShouldHaveSingleItem().Id.ShouldBe(product.Id);

        (await editor.DeleteAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await editor.GetAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_ordered_product_returns_409_on_delete()
    {
        var product = Data.Product(Data.Category(), "ordered");
        await SaveAsync(new Order
        {
            Number = "TEST-1", CustomerName = "x", Phone = "1", Address = "x", CreatedAt = DateTimeOffset.UtcNow,
            Items = [new() { Product = product, ProductName = "x", Quantity = 1, UnitPrice = 1 }],
        });
        var editor = await ClientForAsync(UserRole.Editor);

        (await editor.DeleteAsync($"/api/admin/products/{product.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_products_return_400_with_the_json_path()
    {
        var editor = await ClientForAsync(UserRole.Editor);
        var request = new ProductRequest(1, "ف", "F", 0m, 5, Images: [new("https://evil.example/x.webp", 1, 1)]);

        var response = await editor.PostAsJsonAsync("/api/admin/products", request, Json.Options, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<ValidationProblemDetails>(response)).Errors.Keys.ShouldBe(["price", "images[0].url"], ignoreOrder: true);
        (await editor.PostAsJsonAsync("/api/admin/products", request with { Price = 1m, Images = null }, Json.Options, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest); // the category does not exist
    }

    [Fact]
    public async Task Editor_manages_banners_and_visitors_see_only_active_ones()
    {
        var editor = await ClientForAsync(UserRole.Editor);
        var now = DateTimeOffset.UtcNow;
        var active = new BannerRequest("الآن", "Now", "/media/a.webp", now.AddHours(-1), now.AddHours(1), "/products");

        var created = await editor.PostAsJsonAsync("/api/admin/banners", active, Json.Options, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        await editor.PostAsJsonAsync("/api/admin/banners", active with { TitleEn = "Later", StartsAt = now.AddHours(1), EndsAt = now.AddHours(2) }, Json.Options, Ct);

        (await ReadAsync<List<BannerDto>>(await CreateClient().GetAsync("/api/banners/active", Ct))).ShouldHaveSingleItem().TitleEn.ShouldBe("Now");
        (await ReadAsync<List<BannerDto>>(await editor.GetAsync("/api/admin/banners", Ct))).Count.ShouldBe(2);

        var url = $"/api/admin/banners/{(await ReadAsync<BannerDto>(created)).Id}";
        (await editor.PutAsJsonAsync(url, active with { EndsAt = now.AddMinutes(-1) }, Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync<List<BannerDto>>(await CreateClient().GetAsync("/api/banners/active", Ct))).ShouldBeEmpty();
        (await editor.DeleteAsync(url, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
