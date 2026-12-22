using FilterHub.Application.Abstractions;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;

namespace FilterHub.Application.Catalogue;

public sealed class ProductService(
    IProductRepository products,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IProductService
{
    public Task<PagedResult<ProductListItemDto>> SearchAsync(ProductListQuery query, CancellationToken ct) =>
        products.SearchAsync(query, clock.GetUtcNow(), ct);

    public async Task<ProductDetailsDto> GetBySlugAsync(string slug, CancellationToken ct)
    {
        var product = await products.GetActiveBySlugAsync(slug, ct) ?? throw new NotFoundException($"Product '{slug}' was not found.");
        return ProductDetailsDto.From(product, clock.GetUtcNow());
    }

    public Task<PagedResult<AdminProductListItemDto>> SearchAdminAsync(AdminProductListQuery query, CancellationToken ct) =>
        products.SearchAdminAsync(query, ct);

    public async Task<AdminProductDto> GetAsync(int id, CancellationToken ct) => AdminProductDto.From(await FindAsync(id, ct));

    public async Task<AdminProductDto> CreateAsync(ProductRequest request, CancellationToken ct)
    {
        await EnsureCategoryAsync(request.CategoryId, ct);
        var product = new Product
        {
            Slug = await Slugs.ResolveAsync(request.Slug, request.NameEn, "product", s => products.SlugExistsAsync(s, 0, ct)),
            CreatedAt = clock.GetUtcNow(),
        };
        Apply(product, request);
        products.Add(product);
        await unitOfWork.SaveChangesAsync(ct);
        return AdminProductDto.From(product);
    }

    public async Task<AdminProductDto> UpdateAsync(int id, ProductRequest request, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        await EnsureCategoryAsync(request.CategoryId, ct);
        if (request.Slug is not null)
        {
            product.Slug = await Slugs.ResolveAsync(request.Slug, request.NameEn, "product", s => products.SlugExistsAsync(s, id, ct));
        }

        Apply(product, request);
        await unitOfWork.SaveChangesAsync(ct);
        return AdminProductDto.From(product);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        if (await products.HasOrdersAsync(id, ct))
        {
            throw new ConflictException("The product has orders. Set isActive to false to hide it instead.");
        }

        products.Remove(product);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Product> FindAsync(int id, CancellationToken ct) =>
        await products.GetByIdAsync(id, ct) ?? throw new NotFoundException($"Product {id} was not found.");

    private async Task EnsureCategoryAsync(int id, CancellationToken ct)
    {
        if (!await categories.ExistsAsync(id, ct))
        {
            throw new InvalidInputException($"Category {id} does not exist.");
        }
    }

    private void Apply(Product product, ProductRequest request)
    {
        product.CategoryId = request.CategoryId;
        product.NameAr = request.NameAr.Trim();
        product.NameEn = request.NameEn.Trim();
        product.DescriptionAr = request.DescriptionAr?.Trim();
        product.DescriptionEn = request.DescriptionEn?.Trim();
        product.Specs = [.. (request.Specs ?? []).Select(s => new ProductSpec { NameAr = s.NameAr.Trim(), NameEn = s.NameEn.Trim(), Value = s.Value.Trim() })];
        product.Price = request.Price;
        product.OfferPrice = request.OfferPrice;
        product.OfferEndsAt = request.OfferEndsAt;
        product.Stock = request.Stock;
        product.IsActive = request.IsActive;
        product.UpdatedAt = clock.GetUtcNow();

        product.Images.Clear();
        product.Images.AddRange((request.Images ?? []).Select((image, index) =>
            new ProductImage { Url = image.Url, Width = image.Width, Height = image.Height, SortOrder = index }));
    }
}
