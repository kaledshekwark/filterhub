using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FilterHub.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.Number).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.Property(o => o.CustomerName).HasMaxLength(100).IsRequired();
        builder.Property(o => o.Phone).HasMaxLength(30).IsUnicode(false).IsRequired();
        builder.Property(o => o.Address).HasMaxLength(500).IsRequired();
        builder.Property(o => o.Notes).HasMaxLength(1000);
        builder.Property(o => o.Total).HasPrecision(18, 2);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20)
            .IsConcurrencyToken(); // two people changing the status at once: the second gets a 409, so stock is never returned twice
        builder.HasIndex(o => o.Number).IsUnique();
        builder.HasIndex(o => new { o.Status, o.CreatedAt });
    }
}
