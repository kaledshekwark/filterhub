using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FluentValidation;

namespace FilterHub.Application.Catalogue;

public sealed record CategoryDto(int Id, string NameAr, string NameEn, string Slug, int SortOrder)
{
    public static CategoryDto From(Category c) => new(c.Id, c.NameAr, c.NameEn, c.Slug, c.SortOrder);
}

/// <summary>Create or replace a category. Without a slug, one is generated on create and kept on update.</summary>
public sealed record CategoryRequest(string NameAr, string NameEn, string? Slug = null, int SortOrder = 0);

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(100);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Slug).Slug();
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct);
    Task<Category?> GetByIdAsync(int id, CancellationToken ct);
    Task<bool> ExistsAsync(int id, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, int exceptId, CancellationToken ct);
    Task<bool> HasProductsAsync(int id, CancellationToken ct);
    void Add(Category category);
    void Remove(Category category);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct);
    Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken ct);
    Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}
