using KisiselFinans.Core.Enums;

namespace KisiselFinans.Business.Models;

public class TransactionListItemDto
{
    public int Id { get; init; }
    public DateTime TransactionDate { get; init; }
    public TransactionType TransactionType { get; init; }
    public string TransactionTypeDisplay { get; init; } = string.Empty;
    public int AccountId { get; init; }
    public string AccountName { get; init; } = string.Empty;
    public string CurrencySymbol { get; init; } = "₺";
    public int? CategoryId { get; init; }
    public string CategoryOrTargetDisplay { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string CounterpartyOrDetail { get; init; } = string.Empty;
    public decimal GrossAmount { get; init; }
    public decimal EffectiveAmount { get; init; }
    public decimal SignedImpact { get; init; }
    public decimal IncomeAmount => TransactionType == TransactionType.Income ? EffectiveAmount : 0m;
    public decimal ExpenseAmount => TransactionType == TransactionType.Expense ? EffectiveAmount : 0m;
    public bool? IsEssential { get; init; }
    public bool IsRecurring { get; init; }
    public int InstallmentCount { get; init; } = 1;
}
