namespace FilterHub.Domain.Entities;

public class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? DescriptionAr { get; set; }
    public string? DescriptionEn { get; set; }

    /// <summary>Technical specifications, stored as one JSON column.</summary>
    public List<ProductSpec> Specs { get; set; } = [];

    public decimal Price { get; set; }
    public decimal? OfferPrice { get; set; }
    public DateTimeOffset? OfferEndsAt { get; set; }
    public int Stock { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<ProductImage> Images { get; set; } = [];

    public bool HasActiveOffer(DateTimeOffset now) => OfferPrice is not null && OfferEndsAt > now;

    /// <summary>The price a customer pays right now: the offer price while the offer runs, otherwise the list price.</summary>
    public decimal CurrentPrice(DateTimeOffset now) => HasActiveOffer(now) ? OfferPrice!.Value : Price;
}
