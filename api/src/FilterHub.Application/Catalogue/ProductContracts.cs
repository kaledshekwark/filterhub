using FilterHub.Application.Common;
using FilterHub.Domain.Entities;

namespace FilterHub.Application.Catalogue;

public sealed record ProductImageDto(string Url, int Width, int Height);

public sealed record ProductSpecDto(string NameAr, string NameEn, string Value);

/// <summary>
/// A product card. CurrentPrice is what the customer pays now; OfferPrice and OfferEndsAt are
/// only filled while the offer runs, so clients never have to compare dates.
/// </summary>
public sealed record ProductListItemDto(
    int Id,
    string NameAr,
    string NameEn,
    string Slug,
    string CategorySlug,
    decimal Price,
    decimal? OfferPrice,
    DateTimeOffset? OfferEndsAt,
    decimal CurrentPrice,
    int Stock,
    ProductImageDto? Image);

public sealed record ProductDetailsDto(
    int Id,
    string NameAr,
    string NameEn,
    string Slug,
    CategoryDto Category,
    string? DescriptionAr,
    string? DescriptionEn,
    IReadOnlyList<ProductSpecDto> Specs,
    decimal Price,
    decimal? OfferPrice,
    DateTimeOffset? OfferEndsAt,
    decimal CurrentPrice,
    int Stock,
    IReadOnlyList<ProductImageDto> Images)
{
    public static ProductDetailsDto From(Product p, DateTimeOffset now)
    {
        var onOffer = p.HasActiveOffer(now);
        return new(
            p.Id, p.NameAr, p.NameEn, p.Slug, CategoryDto.From(p.Category), p.DescriptionAr, p.DescriptionEn,
            ProductMapping.Specs(p), p.Price, onOffer ? p.OfferPrice : null, onOffer ? p.OfferEndsAt : null,
            p.CurrentPrice(now), p.Stock, ProductMapping.Images(p));
    }
}

/// <summary>The stored values as an editor sees them: scheduled or expired offers and inactive products included.</summary>
public sealed record AdminProductDto(
    int Id,
    int CategoryId,
    string NameAr,
    string NameEn,
    string Slug,
    string? DescriptionAr,
    string? DescriptionEn,
    IReadOnlyList<ProductSpecDto> Specs,
    decimal Price,
    decimal? OfferPrice,
    DateTimeOffset? OfferEndsAt,
    int Stock,
    bool IsActive,
    IReadOnlyList<ProductImageDto> Images,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static AdminProductDto From(Product p) => new(
        p.Id, p.CategoryId, p.NameAr, p.NameEn, p.Slug, p.DescriptionAr, p.DescriptionEn, ProductMapping.Specs(p),
        p.Price, p.OfferPrice, p.OfferEndsAt, p.Stock, p.IsActive, ProductMapping.Images(p), p.CreatedAt, p.UpdatedAt);
}

public sealed record AdminProductListItemDto(
    int Id,
    int CategoryId,
    string NameAr,
    string NameEn,
    string Slug,
    decimal Price,
    decimal? OfferPrice,
    DateTimeOffset? OfferEndsAt,
    int Stock,
    bool IsActive,
    DateTimeOffset UpdatedAt);

internal static class ProductMapping
{
    public static IReadOnlyList<ProductSpecDto> Specs(Product p) => [.. p.Specs.Select(s => new ProductSpecDto(s.NameAr, s.NameEn, s.Value))];

    public static IReadOnlyList<ProductImageDto> Images(Product p) =>
        [.. p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Url, i.Width, i.Height))];
}

/// <summary>
/// Create or replace a product. Images are the results of POST /api/admin/media, in display order.
/// Without a slug, one is generated on create and kept on update.
/// </summary>
public sealed record ProductRequest(
    int CategoryId,
    string NameAr,
    string NameEn,
    decimal Price,
    int Stock,
    string? Slug = null,
    string? DescriptionAr = null,
    string? DescriptionEn = null,
    IReadOnlyList<ProductSpecDto>? Specs = null,
    decimal? OfferPrice = null,
    DateTimeOffset? OfferEndsAt = null,
    bool IsActive = true,
    IReadOnlyList<ProductImageDto>? Images = null);

public static class ProductSort
{
    public const string Newest = "newest";
    public const string PriceAsc = "price_asc";
    public const string PriceDesc = "price_desc";
    public const string Name = "name";

    public static readonly IReadOnlyList<string> All = [Newest, PriceAsc, PriceDesc, Name];
}

public sealed class ProductListQuery : PagedQuery
{
    /// <summary>Text to find in the Arabic or English name.</summary>
    public string? Q { get; set; }
    public string? CategorySlug { get; set; }

    /// <summary>Compared with the price the customer pays now, offers included.</summary>
    public decimal? MinPrice { get; set; }

    /// <summary>Compared with the price the customer pays now, offers included.</summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>newest (default), price_asc, price_desc or name.</summary>
    public string Sort { get; set; } = ProductSort.Newest;

    /// <summary>Which name sort=name uses: ar (default) or en.</summary>
    public string Lang { get; set; } = Languages.Arabic;
}

public sealed class AdminProductListQuery : PagedQuery
{
    /// <summary>Text to find in the Arabic or English name.</summary>
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public bool? IsActive { get; set; }
}

public interface IProductRepository
{
    Task<PagedResult<ProductListItemDto>> SearchAsync(ProductListQuery query, DateTimeOffset now, CancellationToken ct);
    Task<PagedResult<AdminProductListItemDto>> SearchAdminAsync(AdminProductListQuery query, CancellationToken ct);

    /// <summary>An active product with its category and images, untracked.</summary>
    Task<Product?> GetActiveBySlugAsync(string slug, CancellationToken ct);

    /// <summary>A product with its images, tracked for editing.</summary>
    Task<Product?> GetByIdAsync(int id, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, int exceptId, CancellationToken ct);
    Task<bool> HasOrdersAsync(int id, CancellationToken ct);

    /// <summary>The products with these ids, untracked and without images.</summary>
    Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct);

    /// <summary>Lowers the stock at once, in the database. Returns false, and changes nothing, when there is not enough.</summary>
    Task<bool> TryTakeStockAsync(int id, int quantity, CancellationToken ct);
    Task ReturnStockAsync(int id, int quantity, CancellationToken ct);
    void Add(Product product);
    void Remove(Product product);
}

public interface IProductService
{
    Task<PagedResult<ProductListItemDto>> SearchAsync(ProductListQuery query, CancellationToken ct);
    Task<ProductDetailsDto> GetBySlugAsync(string slug, CancellationToken ct);
    Task<PagedResult<AdminProductListItemDto>> SearchAdminAsync(AdminProductListQuery query, CancellationToken ct);
    Task<AdminProductDto> GetAsync(int id, CancellationToken ct);
    Task<AdminProductDto> CreateAsync(ProductRequest request, CancellationToken ct);
    Task<AdminProductDto> UpdateAsync(int id, ProductRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}
