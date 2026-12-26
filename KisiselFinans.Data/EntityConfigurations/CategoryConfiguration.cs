using KisiselFinans.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KisiselFinans.Data.EntityConfigurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(c => c.CategoryType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(c => c.Description)
            .HasMaxLength(250);

        builder.Property(c => c.ColorHex)
            .IsRequired()
            .HasMaxLength(15);

        builder.Property(c => c.IconName)
            .HasMaxLength(50);

        builder.Property(c => c.IsActive)
            .HasDefaultValue(true);

        builder.Property(c => c.CreatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(c => c.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.HasIndex(c => new { c.Name, c.CategoryType })
            .IsUnique();
    }
}
