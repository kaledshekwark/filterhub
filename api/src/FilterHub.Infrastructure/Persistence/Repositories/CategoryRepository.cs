using FilterHub.Application.Catalogue;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct) =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.NameAr, c.NameEn, c.Slug, c.SortOrder))
            .ToListAsync(ct);

    public Task<Category?> GetByIdAsync(int id, CancellationToken ct) => db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ExistsAsync(int id, CancellationToken ct) => db.Categories.AnyAsync(c => c.Id == id, ct);

    public Task<bool> SlugExistsAsync(string slug, int exceptId, CancellationToken ct) =>
        db.Categories.AnyAsync(c => c.Slug == slug && c.Id != exceptId, ct);

    public Task<bool> HasProductsAsync(int id, CancellationToken ct) => db.Products.AnyAsync(p => p.CategoryId == id, ct);

    public void Add(Category category) => db.Categories.Add(category);

    public void Remove(Category category) => db.Categories.Remove(category);
}
