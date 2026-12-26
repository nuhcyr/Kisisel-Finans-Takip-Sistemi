using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Data.Context;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<BudgetLimit> BudgetLimits => Set<BudgetLimit>();
    public DbSet<FinancialTransaction> Transactions => Set<FinancialTransaction>();
    public DbSet<IncomeTransaction> IncomeTransactions => Set<IncomeTransaction>();
    public DbSet<ExpenseTransaction> ExpenseTransactions => Set<ExpenseTransaction>();
    public DbSet<TransferTransaction> TransferTransactions => Set<TransferTransaction>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();
    public DbSet<AppUser> Users => Set<AppUser>();

    private int? CurrentUserId => UserSession.CurrentUserId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Kullanıcı bazlı veri izolasyonu (Global Query Filters)
        modelBuilder.Entity<Account>().HasQueryFilter(e => CurrentUserId == null || e.UserId == CurrentUserId);
        modelBuilder.Entity<FinancialTransaction>().HasQueryFilter(e => CurrentUserId == null || e.UserId == CurrentUserId);
        modelBuilder.Entity<BudgetLimit>().HasQueryFilter(e => CurrentUserId == null || e.UserId == CurrentUserId);
        modelBuilder.Entity<SavingsGoal>().HasQueryFilter(e => CurrentUserId == null || e.UserId == CurrentUserId);

        modelBuilder.Entity<Account>().HasIndex(e => e.UserId);
        modelBuilder.Entity<FinancialTransaction>().HasIndex(e => e.UserId);
        modelBuilder.Entity<SavingsGoal>().HasIndex(e => e.UserId);
        modelBuilder.Entity<BudgetLimit>().HasIndex(b => new { b.UserId, b.CategoryId, b.Year, b.Month }).IsUnique();
    }

    public override int SaveChanges()
    {
        ApplyAuditTimestamps();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyAuditTimestamps()
    {
        var utcNow = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = entry.Entity.CreatedAt == default
                    ? utcNow
                    : entry.Entity.CreatedAt.Kind == DateTimeKind.Utc
                        ? entry.Entity.CreatedAt
                        : entry.Entity.CreatedAt.ToUniversalTime();

                if (CurrentUserId.HasValue)
                {
                    switch (entry.Entity)
                    {
                        case Account acc when !acc.UserId.HasValue:
                            acc.UserId = CurrentUserId.Value;
                            break;
                        case FinancialTransaction tx when !tx.UserId.HasValue:
                            tx.UserId = CurrentUserId.Value;
                            break;
                        case BudgetLimit bl when !bl.UserId.HasValue:
                            bl.UserId = CurrentUserId.Value;
                            break;
                        case SavingsGoal sg when !sg.UserId.HasValue:
                            sg.UserId = CurrentUserId.Value;
                            break;
                    }
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = utcNow;
            }
        }
    }
}
