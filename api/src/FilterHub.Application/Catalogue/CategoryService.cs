using FilterHub.Application.Abstractions;
using FilterHub.Application.Common;
using FilterHub.Domain.Entities;

namespace FilterHub.Application.Catalogue;

public sealed class CategoryService(ICategoryRepository categories, IUnitOfWork unitOfWork) : ICategoryService
{
    public Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct) => categories.ListAsync(ct);

    public async Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken ct)
    {
        var category = new Category
        {
            Slug = await Slugs.ResolveAsync(request.Slug, request.NameEn, "category", s => categories.SlugExistsAsync(s, 0, ct)),
        };
        Apply(category, request);
        categories.Add(category);
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryDto.From(category);
    }

    public async Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        if (request.Slug is not null)
        {
            category.Slug = await Slugs.ResolveAsync(request.Slug, request.NameEn, "category", s => categories.SlugExistsAsync(s, id, ct));
        }

        Apply(category, request);
        await unitOfWork.SaveChangesAsync(ct);
        return CategoryDto.From(category);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var category = await FindAsync(id, ct);
        if (await categories.HasProductsAsync(id, ct))
        {
            throw new ConflictException("The category still has products. Move or delete them first.");
        }

        categories.Remove(category);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Category> FindAsync(int id, CancellationToken ct) =>
        await categories.GetByIdAsync(id, ct) ?? throw new NotFoundException($"Category {id} was not found.");

    private static void Apply(Category category, CategoryRequest request)
    {
        category.NameAr = request.NameAr.Trim();
        category.NameEn = request.NameEn.Trim();
        category.SortOrder = request.SortOrder;
    }
}
