using KisiselFinans.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KisiselFinans.Data.EntityConfigurations;

public class BudgetLimitConfiguration : IEntityTypeConfiguration<BudgetLimit>
{
    public void Configure(EntityTypeBuilder<BudgetLimit> builder)
    {
        builder.ToTable("BudgetLimits");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Year)
            .IsRequired();

        builder.Property(b => b.Month)
            .IsRequired();

        builder.Property(b => b.LimitAmount)
            .HasPrecision(18, 2);

        builder.Property(b => b.WarningThresholdPercentage)
            .HasPrecision(5, 2)
            .HasDefaultValue(80m);

        builder.Property(b => b.Notes)
            .HasMaxLength(300);

        builder.Property(b => b.CreatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(b => b.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.HasOne(b => b.Category)
            .WithMany(c => c.BudgetLimits)
            .HasForeignKey(b => b.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
