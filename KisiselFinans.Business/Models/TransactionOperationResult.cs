using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Models;

namespace KisiselFinans.Business.Models;

public class TransactionOperationResult
{
    public required FinancialTransaction Transaction { get; init; }

    public BudgetStatusSummary? BudgetStatus { get; init; }

    public bool HasBudgetWarning => BudgetStatus?.HasWarning == true;

    public string? BudgetWarningMessage => HasBudgetWarning ? BudgetStatus?.AlertMessage : null;
}
