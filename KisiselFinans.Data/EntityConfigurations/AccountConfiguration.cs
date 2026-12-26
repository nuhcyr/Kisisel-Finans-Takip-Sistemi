using KisiselFinans.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace KisiselFinans.Data.EntityConfigurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("Accounts");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.AccountType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(a => a.Currency)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(10);

        builder.Property(a => a.InitialBalance)
            .HasPrecision(18, 2);

        builder.Property(a => a.Balance)
            .HasPrecision(18, 2);

        builder.Property(a => a.CreditLimit)
            .HasPrecision(18, 2);

        builder.Property(a => a.InstitutionName)
            .HasMaxLength(100);

        builder.Property(a => a.AccountNumberOrLastFour)
            .HasMaxLength(40);

        builder.Property(a => a.Description)
            .HasMaxLength(300);

        builder.Property(a => a.IsActive)
            .HasDefaultValue(true);

        builder.Property(a => a.CreatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(a => a.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Ignore(a => a.AvailableBalance);
        builder.Ignore(a => a.CurrentDebt);
    }
}
