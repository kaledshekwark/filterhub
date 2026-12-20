using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FilterHub.Infrastructure.Persistence.Configurations;

public class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.Property(s => s.Key).HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(s => s.Value).HasMaxLength(2000).IsRequired();
        builder.HasIndex(s => s.Key).IsUnique();
    }
}
