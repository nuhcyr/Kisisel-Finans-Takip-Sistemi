using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Models;

namespace KisiselFinans.Business.Models;

public class DashboardSummaryDto
{
    public decimal TotalNetWorthTry { get; init; }
    public string SecondaryCurrenciesSummary { get; init; } = string.Empty;
    public int ActiveAccountCount { get; init; }

    public decimal CurrentMonthIncome { get; init; }
    public int CurrentMonthIncomeCount { get; init; }

    public decimal CurrentMonthExpense { get; init; }
    public int CurrentMonthExpenseCount { get; init; }

    public decimal CurrentMonthNetFlow => CurrentMonthIncome - CurrentMonthExpense;
    public decimal MonthlyChangePercentage { get; init; }

    public int ActiveBudgetWarningCount { get; init; }
    public int ExceededBudgetCount { get; init; }

    public List<CategoryExpenseChartItem> CategoryExpenses { get; init; } = new();
    public List<MonthlyCashFlowChartItem> MonthlyCashFlows { get; init; } = new();
    public List<NetWorthTrendPoint> NetWorthTrend { get; init; } = new();
    public List<SubscriptionItemDto> ActiveSubscriptions { get; init; } = new();
    public List<SavingsGoal> SavingsGoals { get; init; } = new();
    public List<TransactionListItemDto> RecentTransactions { get; init; } = new();
    public List<BudgetStatusSummary> BudgetAlerts { get; init; } = new();
}

public class CategoryExpenseChartItem
{
    public string CategoryName { get; init; } = string.Empty;
    public decimal TotalAmount { get; init; }
    public decimal Percentage { get; init; }
    public string ColorHex { get; init; } = "#2563EB";
}

public class MonthlyCashFlowChartItem
{
    public int Year { get; init; }
    public int Month { get; init; }
    public string PeriodLabel { get; init; } = string.Empty;
    public decimal TotalIncome { get; init; }
    public decimal TotalExpense { get; init; }
    public decimal NetFlow => TotalIncome - TotalExpense;
}

public class NetWorthTrendPoint
{
    public string PeriodLabel { get; init; } = string.Empty;
    public decimal BalanceValue { get; init; }
    public decimal NetFlow { get; init; }
}

public class SubscriptionItemDto
{
    public int TransactionId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string CategoryColorHex { get; init; } = "#4F46E5";
    public decimal Amount { get; init; }
    public DateTime LastDate { get; init; }
}
