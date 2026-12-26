using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Models;

/// <summary>
/// Bir gider kategorisinin belirli bir ay/yıl dönemindeki bütçe kullanım ve uyarı durumunu taşır.
/// </summary>
public class BudgetStatusSummary
{
    public int BudgetLimitId { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public int Year { get; init; }
    public int Month { get; init; }
    public decimal LimitAmount { get; init; }
    public decimal SpentAmount { get; init; }
    public decimal RemainingAmount => LimitAmount >= SpentAmount ? LimitAmount - SpentAmount : 0m;
    public decimal ExceededAmount => SpentAmount > LimitAmount ? SpentAmount - LimitAmount : 0m;
    public decimal UsagePercentage { get; init; }
    public decimal WarningThresholdPercentage { get; init; }
    public BudgetAlertLevel AlertLevel { get; init; }
    public bool HasWarning => AlertLevel != BudgetAlertLevel.Normal;
    public string AlertMessage { get; init; } = string.Empty;
}
