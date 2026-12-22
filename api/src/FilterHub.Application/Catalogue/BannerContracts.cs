using FilterHub.Application.Media;
using FilterHub.Domain.Entities;
using FluentValidation;

namespace FilterHub.Application.Catalogue;

public sealed record BannerDto(int Id, string TitleAr, string TitleEn, string ImageUrl, string? Link, DateTimeOffset StartsAt, DateTimeOffset EndsAt)
{
    public static BannerDto From(Banner b) => new(b.Id, b.TitleAr, b.TitleEn, b.ImageUrl, b.Link, b.StartsAt, b.EndsAt);
}

public sealed record BannerRequest(string TitleAr, string TitleEn, string ImageUrl, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Link = null);

public sealed class BannerRequestValidator : AbstractValidator<BannerRequest>
{
    public BannerRequestValidator()
    {
        RuleFor(x => x.TitleAr).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImageUrl).UploadedImageUrl();
        RuleFor(x => x.StartsAt).NotEmpty();
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt);

        // The link is rendered as an href, so javascript: and protocol-relative URLs must never get in.
        RuleFor(x => x.Link).MaximumLength(500).Must(IsSafeLink).WithMessage("Use a path like /products/x or an https:// address.");
    }

    private static bool IsSafeLink(string? link) =>
        link is null
        || (link.StartsWith('/') && !link.StartsWith("//", StringComparison.Ordinal) && !link.Contains('\\', StringComparison.Ordinal))
        || (Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps);
}

public interface IBannerRepository
{
    Task<IReadOnlyList<BannerDto>> ListActiveAsync(DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<BannerDto>> ListAsync(CancellationToken ct);
    Task<Banner?> GetByIdAsync(int id, CancellationToken ct);
    void Add(Banner banner);
    void Remove(Banner banner);
}

public interface IBannerService
{
    Task<IReadOnlyList<BannerDto>> ListActiveAsync(CancellationToken ct);
    Task<IReadOnlyList<BannerDto>> ListAsync(CancellationToken ct);
    Task<BannerDto> CreateAsync(BannerRequest request, CancellationToken ct);
    Task<BannerDto> UpdateAsync(int id, BannerRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}
