using FilterHub.Application.Common;
using FilterHub.Application.Media;
using FilterHub.Domain.Entities;

namespace FilterHub.Infrastructure.Persistence.Seed;

/// <summary>
/// Generates the demo catalogue. Everything derives from the product's index, so two runs give the same data
/// and performance measurements can be repeated. Brands are invented.
/// </summary>
internal static class DemoCatalogue
{
    private static readonly (string Ar, string En)[] Brands =
        [("كلير فلو", "ClearFlow"), ("بيور سبرينغ", "PureSpring"), ("بلو دروب", "BlueDrop"), ("نوفا فيلتر", "NovaFilter"), ("هايدرو ماكس", "HydroMax"), ("كريستا", "Crista"), ("ريفيرا", "Rivera")];

    private static readonly (string Ar, string En)[] Types =
        [("جهاز تناضح عكسي 7 مراحل", "7-Stage RO System"), ("شمعة فلتر كربون", "Carbon Cartridge"), ("إبريق تنقية", "Filter Pitcher"), ("فلتر منزل كامل", "Whole House Filter"), ("صنبور مياه مفلترة", "Filtered Water Tap")];

    public static List<Category> Categories() =>
    [
        new() { NameAr = "أجهزة التناضح العكسي", NameEn = "Reverse Osmosis Systems", Slug = "reverse-osmosis-systems", SortOrder = 1 },
        new() { NameAr = "الشمعات وقطع الغيار", NameEn = "Cartridges and Spare Parts", Slug = "cartridges-and-spare-parts", SortOrder = 2 },
        new() { NameAr = "أباريق التنقية", NameEn = "Filter Pitchers", Slug = "filter-pitchers", SortOrder = 3 },
        new() { NameAr = "فلاتر المنزل الكامل", NameEn = "Whole House Filters", Slug = "whole-house-filters", SortOrder = 4 },
        new() { NameAr = "الصنابير والملحقات", NameEn = "Taps and Accessories", Slug = "taps-and-accessories", SortOrder = 5 },
    ];

    /// <param name="images">One picture per category, in category order.</param>
    public static IEnumerable<Product> Products(int count, IReadOnlyList<Category> categories, IReadOnlyList<StoredImage> images, DateTimeOffset now)
    {
        for (var i = 0; i < count; i++)
        {
            var kind = i % categories.Count;
            var brand = Brands[i % Brands.Length];
            var type = Types[kind];
            var model = $"FH-{i + 1:D4}";
            var nameEn = $"{brand.En} {type.En} {model}";
            var price = 50m + (i * 37 % 950) + 0.5m;
            var offer = i % 7 < 2; // 2 of 7 products have an offer; every second one of those has expired
            var createdAt = now.AddMinutes(-i);

            yield return new Product
            {
                Category = categories[kind],
                NameAr = $"{type.Ar} {brand.Ar} {model}",
                NameEn = nameEn,
                Slug = Slugs.Generate(nameEn),
                DescriptionAr = $"{type.Ar} من {brand.Ar}. منتج تجريبي لعرض المتجر: يحسّن طعم الماء ويقلل الكلور والرواسب، سهل التركيب والصيانة، ومناسب للاستخدام اليومي في المنزل والمكتب.",
                DescriptionEn = $"{type.En} by {brand.En}. Demo product for the store: improves taste, reduces chlorine and sediment, is easy to install and maintain, and suits daily use at home or in the office.",
                Specs =
                [
                    new() { NameAr = "الموديل", NameEn = "Model", Value = model },
                    new() { NameAr = "عمر الفلتر (شهر)", NameEn = "Filter life (months)", Value = $"{3 + (i % 4 * 3)}" },
                    new() { NameAr = "الضمان (سنة)", NameEn = "Warranty (years)", Value = $"{1 + (i % 3)}" },
                ],
                Price = price,
                OfferPrice = offer ? decimal.Round(price * 0.85m, 2) : null,
                OfferEndsAt = offer ? now.AddDays(i % 7 == 0 ? 30 : -1) : null,
                Stock = i % 11 == 0 ? 0 : 5 + (i * 7 % 60),
                IsActive = i % 24 != 23,
                CreatedAt = createdAt,
                UpdatedAt = createdAt,
                Images = [.. Enumerable.Range(0, 1 + (i % 3)).Select(n =>
                {
                    var image = images[(kind + n) % images.Count];
                    return new ProductImage { Url = image.Url, Width = image.Width, Height = image.Height, SortOrder = n };
                })],
            };
        }
    }
}
