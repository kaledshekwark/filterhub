using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FilterHub.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(p => p.NameAr).HasMaxLength(200).IsRequired();
        builder.Property(p => p.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(220).IsUnicode(false).IsRequired();
        builder.Property(p => p.DescriptionAr).HasMaxLength(4000);
        builder.Property(p => p.DescriptionEn).HasMaxLength(4000);
        builder.Property(p => p.Price).HasPrecision(18, 2);
        builder.Property(p => p.OfferPrice).HasPrecision(18, 2);

        // Specs are read and written as a whole with the product, never queried alone: one JSON column.
        builder.ComplexCollection(p => p.Specs, s => s.ToJson());

        builder.HasIndex(p => p.Slug).IsUnique();
        builder.HasIndex(p => new { p.CategoryId, p.IsActive });

        // The public list: active products, already in "newest" order, with every column the cards, search and price
        // filters need. Queries read this narrow index instead of full rows with descriptions and specifications.
        builder.HasIndex(p => new { p.CreatedAt, p.Id }).IsDescending()
            .HasFilter("[IsActive] = 1")
            .IncludeProperties(p => new { p.CategoryId, p.NameAr, p.NameEn, p.Slug, p.Price, p.OfferPrice, p.OfferEndsAt, p.Stock });

        builder.HasIndex(p => p.NameAr);
        builder.HasIndex(p => p.NameEn);

        builder.HasOne(p => p.Category).WithMany(c => c.Products).HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Products_Price", "[Price] >= 0");
            t.HasCheckConstraint("CK_Products_OfferPrice", "[OfferPrice] IS NULL OR [OfferPrice] >= 0");
            t.HasCheckConstraint("CK_Products_Stock", "[Stock] >= 0");
        });
    }
}
