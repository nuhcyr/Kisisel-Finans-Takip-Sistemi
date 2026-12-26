using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace KisiselFinans.Data.EntityConfigurations;

public class FinancialTransactionConfiguration : IEntityTypeConfiguration<FinancialTransaction>
{
    public void Configure(EntityTypeBuilder<FinancialTransaction> builder)
    {
        builder.ToTable("Transactions");

        builder.HasKey(t => t.Id);

        // TPH (Table-Per-Hierarchy) Kalıtım Ayarı
        builder.HasDiscriminator(t => t.TransactionType)
            .HasValue<IncomeTransaction>(TransactionType.Income)
            .HasValue<ExpenseTransaction>(TransactionType.Expense)
            .HasValue<TransferTransaction>(TransactionType.Transfer);

        builder.Property(t => t.TransactionType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(t => t.Amount)
            .HasPrecision(18, 2);

        builder.Property(t => t.Description)
            .IsRequired()
            .HasMaxLength(300);

        // WinForms DateEdit (Local/Unspecified) ve Türkiye saat dilimi (UTC+3) kaynaklı
        // ay kaymalarını ve Npgsql DateTimeKind hatasını önlemek için yerel takvim zamanı saklanır.
        var localTimestampConverter = new ValueConverter<DateTime, DateTime>(
            toDb => toDb.Kind == DateTimeKind.Utc
                ? DateTime.SpecifyKind(toDb.ToLocalTime(), DateTimeKind.Unspecified)
                : DateTime.SpecifyKind(toDb, DateTimeKind.Unspecified),
            fromDb => DateTime.SpecifyKind(fromDb, DateTimeKind.Local));

        builder.Property(t => t.TransactionDate)
            .HasColumnType("timestamp without time zone")
            .HasConversion(localTimestampConverter);

        builder.Property(t => t.CreatedAt)
            .HasColumnType("timestamp with time zone");

        builder.Property(t => t.UpdatedAt)
            .HasColumnType("timestamp with time zone");

        builder.HasOne(t => t.Account)
            .WithMany(a => a.Transactions)
            .HasForeignKey(t => t.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Category)
            .WithMany(c => c.Transactions)
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.TransactionDate);
        builder.HasIndex(t => t.AccountId);
        builder.HasIndex(t => t.CategoryId);
    }
}

public class IncomeTransactionConfiguration : IEntityTypeConfiguration<IncomeTransaction>
{
    public void Configure(EntityTypeBuilder<IncomeTransaction> builder)
    {
        builder.Property(i => i.PayerOrSource)
            .HasMaxLength(120);

        builder.Property(i => i.TaxOrDeductionRate)
            .HasPrecision(5, 2);
    }
}

public class ExpenseTransactionConfiguration : IEntityTypeConfiguration<ExpenseTransaction>
{
    public void Configure(EntityTypeBuilder<ExpenseTransaction> builder)
    {
        builder.Property(e => e.PayeeOrMerchant)
            .HasMaxLength(120);

        builder.Property(e => e.ExtraFee)
            .HasPrecision(18, 2);
    }
}

public class TransferTransactionConfiguration : IEntityTypeConfiguration<TransferTransaction>
{
    public void Configure(EntityTypeBuilder<TransferTransaction> builder)
    {
        builder.Property(tr => tr.TransferFee)
            .HasPrecision(18, 2);

        builder.HasOne(tr => tr.TargetAccount)
            .WithMany(a => a.IncomingTransfers)
            .HasForeignKey(tr => tr.TargetAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(tr => tr.TargetAccountId);
    }
}
