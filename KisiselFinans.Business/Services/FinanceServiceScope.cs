using KisiselFinans.Data.Configuration;
using KisiselFinans.Data.Context;

namespace KisiselFinans.Business.Services;

/// <summary>
/// Arayüz katmanının doğrudan DbContext bağımlılığına girmeden kısa ömürlü (unit-of-work)
/// iş servislerine temiz şekilde erişmesini sağlar.
/// </summary>
public sealed class FinanceServiceScope : IDisposable
{
    private readonly AppDbContext _context;

    private FinanceServiceScope(AppDbContext context)
    {
        _context = context;
        Accounts = new AccountService(_context);
        Categories = new CategoryService(_context);
        Budgets = new BudgetService(_context);
        Goals = new SavingsGoalService(_context);
        Transactions = new TransactionService(_context, Budgets);
        Dashboard = new DashboardService(_context, Budgets);
        Auth = new AuthService(_context);
    }

    public AccountService Accounts { get; }
    public CategoryService Categories { get; }
    public BudgetService Budgets { get; }
    public SavingsGoalService Goals { get; }
    public TransactionService Transactions { get; }
    public DashboardService Dashboard { get; }
    public AuthService Auth { get; }

    public static FinanceServiceScope Create()
    {
        var options = DatabaseConfig.CreateDbContextOptions();
        return new FinanceServiceScope(new AppDbContext(options));
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
