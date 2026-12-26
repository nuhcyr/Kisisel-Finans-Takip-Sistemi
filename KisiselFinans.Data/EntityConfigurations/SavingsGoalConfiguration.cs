using KisiselFinans.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace KisiselFinans.Data.EntityConfigurations;

public class SavingsGoalConfiguration : IEntityTypeConfiguration<SavingsGoal>
{
    public void Configure(EntityTypeBuilder<SavingsGoal> builder)
    {
        builder.ToTable("SavingsGoals");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Title)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(g => g.TargetAmount)
            .HasPrecision(18, 2);

        builder.Property(g => g.CurrentAmount)
            .HasPrecision(18, 2);

        builder.Property(g => g.ColorHex)
            .IsRequired()
            .HasMaxLength(15);

        var nullableLocalDateConverter = new ValueConverter<DateTime?, DateTime?>(
            toDb => toDb.HasValue
                ? DateTime.SpecifyKind(toDb.Value.Kind == DateTimeKind.Utc ? toDb.Value.ToLocalTime() : toDb.Value, DateTimeKind.Unspecified)
                : null,
            fromDb => fromDb.HasValue
                ? DateTime.SpecifyKind(fromDb.Value, DateTimeKind.Local)
                : null);

        builder.Property(g => g.TargetDate)
            .HasColumnType("timestamp without time zone")
            .HasConversion(nullableLocalDateConverter);

        builder.Property(g => g.Notes)
            .HasMaxLength(300);

        builder.Property(g => g.IsActive)
            .HasDefaultValue(true);

        builder.Property(g => g.CreatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(g => g.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Ignore(g => g.RemainingAmount);
        builder.Ignore(g => g.ProgressPercentage);
    }
}
