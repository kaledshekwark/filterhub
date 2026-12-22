using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class ProductRepository(AppDbContext db) : IProductRepository
{
    public async Task<PagedResult<ProductListItemDto>> SearchAsync(ProductListQuery query, DateTimeOffset now, CancellationToken ct)
    {
        var products = WhereNameContains(db.Products.AsNoTracking().Where(p => p.IsActive), query.Q);
        if (!string.IsNullOrWhiteSpace(query.CategorySlug))
        {
            products = products.Where(p => p.Category.Slug == query.CategorySlug);
        }

        // SQL twin of Product.CurrentPrice(now): price filters and sorts must use what the customer really pays.
        var priced = products.Select(p => new PricedProduct
        {
            Product = p,
            OnOffer = p.OfferPrice != null && p.OfferEndsAt > now,
            Current = p.OfferPrice != null && p.OfferEndsAt > now ? p.OfferPrice.Value : p.Price,
        });
        if (query.MinPrice is { } min)
        {
            priced = priced.Where(x => x.Current >= min);
        }

        if (query.MaxPrice is { } max)
        {
            priced = priced.Where(x => x.Current <= max);
        }

        var total = await priced.CountAsync(ct);

        // The subquery sorts only ids and sort keys; names, prices and images are then read for one page of rows.
        // Sorting the full rows made SQL Server reserve over 10 MB per request, and requests queued for that memory.
        var page = Sort(priced, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => x.Product.Id);

        var items = await Sort(priced.Where(x => page.Contains(x.Product.Id)), query)
            .Select(x => new ProductListItemDto(
                x.Product.Id,
                x.Product.NameAr,
                x.Product.NameEn,
                x.Product.Slug,
                x.Product.Category.Slug,
                x.Product.Price,
                x.OnOffer ? x.Product.OfferPrice : null,
                x.OnOffer ? x.Product.OfferEndsAt : null,
                x.Current,
                x.Product.Stock,
                x.Product.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Url, i.Width, i.Height)).FirstOrDefault()))
            .ToListAsync(ct);

        return new PagedResult<ProductListItemDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<PagedResult<AdminProductListItemDto>> SearchAdminAsync(AdminProductListQuery query, CancellationToken ct)
    {
        var products = WhereNameContains(db.Products.AsNoTracking(), query.Q);
        if (query.CategoryId is { } categoryId)
        {
            products = products.Where(p => p.CategoryId == categoryId);
        }

        if (query.IsActive is { } isActive)
        {
            products = products.Where(p => p.IsActive == isActive);
        }

        var total = await products.CountAsync(ct);
        var items = await products
            .OrderByDescending(p => p.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(p => new AdminProductListItemDto(
                p.Id, p.CategoryId, p.NameAr, p.NameEn, p.Slug, p.Price, p.OfferPrice, p.OfferEndsAt, p.Stock, p.IsActive, p.UpdatedAt))
            .ToListAsync(ct);
        return new PagedResult<AdminProductListItemDto>(items, total, query.Page, query.PageSize);
    }

    public Task<Product?> GetActiveBySlugAsync(string slug, CancellationToken ct) =>
        db.Products.AsNoTracking().Include(p => p.Category).Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Slug == slug && p.IsActive, ct);

    public Task<Product?> GetByIdAsync(int id, CancellationToken ct) =>
        db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<bool> SlugExistsAsync(string slug, int exceptId, CancellationToken ct) =>
        db.Products.AnyAsync(p => p.Slug == slug && p.Id != exceptId, ct);

    public Task<bool> HasOrdersAsync(int id, CancellationToken ct) => db.OrderItems.AnyAsync(i => i.ProductId == id, ct);

    public async Task<IReadOnlyList<Product>> ListByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct) =>
        await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    // One UPDATE checks and lowers the stock. Reading it first and writing it back later would let two
    // customers buy the last item.
    public async Task<bool> TryTakeStockAsync(int id, int quantity, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == id && p.IsActive && p.Stock >= quantity)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.Stock, p => p.Stock - quantity), ct) == 1;

    public Task ReturnStockAsync(int id, int quantity, CancellationToken ct) =>
        db.Products.Where(p => p.Id == id).ExecuteUpdateAsync(u => u.SetProperty(p => p.Stock, p => p.Stock + quantity), ct);

    public void Add(Product product) => db.Products.Add(product);

    public void Remove(Product product) => db.Products.Remove(product);

    /// <summary>Every sort ends with the unique Id, otherwise equal rows could repeat or vanish between pages.</summary>
    private static IOrderedQueryable<PricedProduct> Sort(IQueryable<PricedProduct> products, ProductListQuery query) => query.Sort switch
    {
        ProductSort.PriceAsc => products.OrderBy(x => x.Current).ThenBy(x => x.Product.Id),
        ProductSort.PriceDesc => products.OrderByDescending(x => x.Current).ThenBy(x => x.Product.Id),
        ProductSort.Name when query.Lang == Languages.English => products.OrderBy(x => x.Product.NameEn).ThenBy(x => x.Product.Id),
        ProductSort.Name => products.OrderBy(x => x.Product.NameAr).ThenBy(x => x.Product.Id),
        _ => products.OrderByDescending(x => x.Product.CreatedAt).ThenByDescending(x => x.Product.Id),
    };

    private sealed class PricedProduct
    {
        public required Product Product { get; init; }
        public required bool OnOffer { get; init; }
        public required decimal Current { get; init; }
    }

    // EF sends the text as a parameter and escapes LIKE wildcards in it, so "50%" searches for a literal percent sign.
    private static IQueryable<Product> WhereNameContains(IQueryable<Product> products, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return products;
        }

        var term = text.Trim();
        return products.Where(p => p.NameAr.Contains(term) || p.NameEn.Contains(term));
    }
}
