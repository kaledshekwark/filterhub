using FilterHub.Application.Common;
using FilterHub.Application.Media;
using FluentValidation;

namespace FilterHub.Application.Catalogue;

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0);
        RuleFor(x => x.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug).Slug();
        RuleFor(x => x.DescriptionAr).MaximumLength(4000);
        RuleFor(x => x.DescriptionEn).MaximumLength(4000);
        RuleFor(x => x.Price).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.OfferPrice).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .LessThan(x => x.Price).WithMessage("The offer price must be lower than the price.");
        RuleFor(x => x.OfferEndsAt)
            .Must((x, endsAt) => endsAt.HasValue == x.OfferPrice.HasValue)
            .WithMessage("Set the offer price and its end date together, or neither.");
        RuleFor(x => x.Stock).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Specs).Must(s => s is null || s.Count <= 30).WithMessage("At most 30 specifications.");
        RuleForEach(x => x.Specs).NotNull().ChildRules(spec =>
        {
            spec.RuleFor(s => s.NameAr).NotEmpty().MaximumLength(100);
            spec.RuleFor(s => s.NameEn).NotEmpty().MaximumLength(100);
            spec.RuleFor(s => s.Value).NotEmpty().MaximumLength(200);
        });
        RuleFor(x => x.Images).Must(i => i is null || i.Count <= 10).WithMessage("At most 10 images.");
        RuleForEach(x => x.Images).NotNull().ChildRules(image =>
        {
            image.RuleFor(i => i.Url).UploadedImageUrl();
            image.RuleFor(i => i.Width).GreaterThan(0);
            image.RuleFor(i => i.Height).GreaterThan(0);
        });
    }
}

public sealed class ProductListQueryValidator : PagedQueryValidator<ProductListQuery>
{
    public ProductListQueryValidator()
    {
        RuleFor(x => x.Q).MaximumLength(100);
        RuleFor(x => x.CategorySlug).MaximumLength(Slugs.MaxLength);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice!.Value).When(x => x.MinPrice.HasValue && x.MaxPrice.HasValue);
        RuleFor(x => x.Sort).Must(s => ProductSort.All.Contains(s)).WithMessage($"Use one of: {string.Join(", ", ProductSort.All)}.");
        RuleFor(x => x.Lang).Must(Languages.IsSupported).WithMessage("Use ar or en.");
    }
}

public sealed class AdminProductListQueryValidator : PagedQueryValidator<AdminProductListQuery>
{
    public AdminProductListQueryValidator() => RuleFor(x => x.Q).MaximumLength(100);
}
