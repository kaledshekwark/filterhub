using FilterHub.Domain.Entities;

namespace FilterHub.IntegrationTests.Infrastructure;

/// <summary>Short builders for test rows.</summary>
public static class Data
{
    public static Category Category(string slug = "filters") => new() { NameAr = "فلاتر", NameEn = "Filters", Slug = slug };

    public static Product Product(Category category, string slug, decimal price = 100m, int stock = 10) => new()
    {
        Category = category,
        NameAr = $"منتج {slug}",
        NameEn = $"Product {slug}",
        Slug = slug,
        Price = price,
        Stock = stock,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };
}
