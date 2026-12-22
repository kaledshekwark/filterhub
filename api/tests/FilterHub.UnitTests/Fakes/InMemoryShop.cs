using FilterHub.Application.Abstractions;
using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using FilterHub.Application.Settings;
using FilterHub.Domain.Entities;

namespace FilterHub.UnitTests.Fakes;

/// <summary>In-memory stand-ins for the shop repositories. List queries are SQL and are covered by integration tests.</summary>
public sealed class InMemoryShop : ICategoryRepository, IProductRepository, IBannerRepository, IOrderRepository, ISettingRepository, IUnitOfWork
{
    public List<Category> Categories { get; } = [];
    public List<Product> Products { get; } = [];
    public List<Banner> Banners { get; } = [];
    public List<Order> Orders { get; } = [];
    public Dictionary<string, string> Settings { get; } = [];
    public HashSet<int> OrderedProductIds { get; } = [];
    public int SaveCount { get; private set; }

    public Category AddCategory(string slug = "filters")
    {
        var category = new Category { Id = Categories.Count + 1, NameAr = "فلاتر", NameEn = "Filters", Slug = slug };
        Categories.Add(category);
        return category;
    }

    Task<IReadOnlyList<CategoryDto>> ICategoryRepository.ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CategoryDto>>([.. Categories.Select(CategoryDto.From)]);

    Task<Category?> ICategoryRepository.GetByIdAsync(int id, CancellationToken ct) => Task.FromResult(Categories.Find(c => c.Id == id));

    Task<bool> ICategoryRepository.ExistsAsync(int id, CancellationToken ct) => Task.FromResult(Categories.Exists(c => c.Id == id));

    Task<bool> ICategoryRepository.SlugExistsAsync(string slug, int exceptId, CancellationToken ct) =>
        Task.FromResult(Categories.Exists(c => c.Slug == slug && c.Id != exceptId));

    Task<bool> ICategoryRepository.HasProductsAsync(int id, CancellationToken ct) => Task.FromResult(Products.Exists(p => p.CategoryId == id));

    void ICategoryRepository.Add(Category category)
    {
        category.Id = Categories.Count + 1;
        Categories.Add(category);
    }

    void ICategoryRepository.Remove(Category category) => Categories.Remove(category);

    Task<PagedResult<ProductListItemDto>> IProductRepository.SearchAsync(ProductListQuery query, DateTimeOffset now, CancellationToken ct) =>
        throw new NotSupportedException();

    Task<PagedResult<AdminProductListItemDto>> IProductRepository.SearchAdminAsync(AdminProductListQuery query, CancellationToken ct) =>
        throw new NotSupportedException();

    Task<Product?> IProductRepository.GetActiveBySlugAsync(string slug, CancellationToken ct)
    {
        var product = Products.Find(p => p.Slug == slug && p.IsActive);
        product?.Category = Categories.Single(c => c.Id == product.CategoryId);
        return Task.FromResult(product);
    }

    Task<Product?> IProductRepository.GetByIdAsync(int id, CancellationToken ct) => Task.FromResult(Products.Find(p => p.Id == id));

    Task<bool> IProductRepository.SlugExistsAsync(string slug, int exceptId, CancellationToken ct) =>
        Task.FromResult(Products.Exists(p => p.Slug == slug && p.Id != exceptId));

    Task<bool> IProductRepository.HasOrdersAsync(int id, CancellationToken ct) => Task.FromResult(OrderedProductIds.Contains(id));

    void IProductRepository.Add(Product product)
    {
        product.Id = Products.Count + 1;
        Products.Add(product);
    }

    void IProductRepository.Remove(Product product) => Products.Remove(product);

    Task<IReadOnlyList<Product>> IProductRepository.ListByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Product>>([.. Products.Where(p => ids.Contains(p.Id))]);

    Task<bool> IProductRepository.TryTakeStockAsync(int id, int quantity, CancellationToken ct)
    {
        var product = Products.Single(p => p.Id == id);
        if (product.Stock < quantity)
        {
            return Task.FromResult(false);
        }

        product.Stock -= quantity;
        return Task.FromResult(true);
    }

    Task IProductRepository.ReturnStockAsync(int id, int quantity, CancellationToken ct)
    {
        Products.Single(p => p.Id == id).Stock += quantity;
        return Task.CompletedTask;
    }

    Task<string?> IOrderRepository.LockLastNumberAsync(string prefix, CancellationToken ct) =>
        Task.FromResult(Orders.Select(o => o.Number).Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Max());

    Task<Order?> IOrderRepository.GetByIdAsync(int id, CancellationToken ct) => Task.FromResult(Orders.Find(o => o.Id == id));

    Task<PagedResult<OrderDto>> IOrderRepository.SearchAsync(OrderListQuery query, CancellationToken ct) => throw new NotSupportedException();

    void IOrderRepository.Add(Order order)
    {
        order.Id = Orders.Count + 1;
        Orders.Add(order);
    }

    Task<string?> ISettingRepository.GetAsync(string key, CancellationToken ct) => Task.FromResult(Settings.GetValueOrDefault(key));

    Task ISettingRepository.SetAsync(string key, string value, CancellationToken ct)
    {
        Settings[key] = value;
        return Task.CompletedTask;
    }

    /// <summary>No rollback here; that a failed order changes nothing is proven against SQL Server.</summary>
    Task<T> IUnitOfWork.InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);

    Task<IReadOnlyList<BannerDto>> IBannerRepository.ListActiveAsync(DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BannerDto>>([.. Banners.Where(b => b.IsActive(now)).Select(BannerDto.From)]);

    Task<IReadOnlyList<BannerDto>> IBannerRepository.ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BannerDto>>([.. Banners.Select(BannerDto.From)]);

    Task<Banner?> IBannerRepository.GetByIdAsync(int id, CancellationToken ct) => Task.FromResult(Banners.Find(b => b.Id == id));

    void IBannerRepository.Add(Banner banner)
    {
        banner.Id = Banners.Count + 1;
        Banners.Add(banner);
    }

    void IBannerRepository.Remove(Banner banner) => Banners.Remove(banner);

    Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        SaveCount++;
        return Task.CompletedTask;
    }
}
