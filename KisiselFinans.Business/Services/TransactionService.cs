using KisiselFinans.Business.Models;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class TransactionService
{
    private readonly AppDbContext _context;
    private readonly BudgetService _budgetService;

    public TransactionService(AppDbContext context, BudgetService budgetService)
    {
        _context = context;
        _budgetService = budgetService;
    }

    public async Task<TransactionOperationResult> AddIncomeAsync(IncomeTransaction income)
    {
        await using var dbTx = await _context.Database.BeginTransactionAsync();

        var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Id == income.AccountId)
            ?? throw new DomainException("Gelir eklenecek hesap bulunamadı.");

        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == income.CategoryId)
            ?? throw new DomainException("Gelir kategorisi bulunamadı.");

        income.Account = account;
        income.Category = category;

        income.ApplyToAccounts();

        _context.IncomeTransactions.Add(income);
        await _context.SaveChangesAsync();
        await dbTx.CommitAsync();

        return new TransactionOperationResult
        {
            Transaction = income
        };
    }

    public async Task<TransactionOperationResult> AddExpenseAsync(ExpenseTransaction expense)
    {
        await using var dbTx = await _context.Database.BeginTransactionAsync();

        var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Id == expense.AccountId)
            ?? throw new DomainException("Harcama yapılacak hesap bulunamadı.");

        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == expense.CategoryId)
            ?? throw new DomainException("Gider kategorisi bulunamadı.");

        expense.Account = account;
        expense.Category = category;

        expense.ApplyToAccounts();

        _context.ExpenseTransactions.Add(expense);
        await _context.SaveChangesAsync();
        await dbTx.CommitAsync();

        var budgetStatus = await _budgetService.EvaluateCategoryBudgetAsync(
            category.Id,
            expense.TransactionDate.Year,
            expense.TransactionDate.Month);

        return new TransactionOperationResult
        {
            Transaction = expense,
            BudgetStatus = budgetStatus
        };
    }

    public async Task<TransactionOperationResult> AddTransferAsync(TransferTransaction transfer)
    {
        await using var dbTx = await _context.Database.BeginTransactionAsync();

        var sourceAccount = await _context.Accounts.FirstOrDefaultAsync(a => a.Id == transfer.AccountId)
            ?? throw new DomainException("Transfer için kaynak hesap bulunamadı.");

        var targetAccount = await _context.Accounts.FirstOrDefaultAsync(a => a.Id == transfer.TargetAccountId)
            ?? throw new DomainException("Transfer için hedef hesap bulunamadı.");

        transfer.Account = sourceAccount;
        transfer.TargetAccount = targetAccount;
        transfer.CategoryId = null;

        transfer.ApplyToAccounts();

        _context.TransferTransactions.Add(transfer);
        await _context.SaveChangesAsync();
        await dbTx.CommitAsync();

        return new TransactionOperationResult
        {
            Transaction = transfer
        };
    }

    public async Task DeleteTransactionAsync(int transactionId)
    {
        await using var dbTx = await _context.Database.BeginTransactionAsync();

        var transaction = await _context.Transactions
            .Include(t => t.Account)
            .FirstOrDefaultAsync(t => t.Id == transactionId)
            ?? throw new DomainException("Silinecek işlem kaydı bulunamadı.");

        if (transaction is TransferTransaction transfer)
        {
            await _context.Entry(transfer)
                .Reference(tr => tr.TargetAccount)
                .LoadAsync();
        }

        transaction.RevertFromAccounts();

        _context.Transactions.Remove(transaction);
        await _context.SaveChangesAsync();
        await dbTx.CommitAsync();
    }

    public async Task<List<FinancialTransaction>> GetTransactionsAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        int? accountId = null,
        int? categoryId = null)
    {
        var query = _context.Transactions
            .AsNoTracking()
            .Include(t => t.Account)
            .Include(t => t.Category)
            .AsQueryable();

        if (startDate.HasValue)
            query = query.Where(t => t.TransactionDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(t => t.TransactionDate <= endDate.Value);

        if (accountId.HasValue)
        {
            query = query.Where(t =>
                t.AccountId == accountId.Value ||
                (t is TransferTransaction && ((TransferTransaction)t).TargetAccountId == accountId.Value));
        }

        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        return await query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id)
            .ToListAsync();
    }

    public async Task<List<TransactionListItemDto>> GetTransactionListItemsAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        int? accountId = null,
        int? categoryId = null,
        TransactionType? transactionType = null,
        int? maxCount = null)
    {
        var query = _context.Transactions
            .AsNoTracking()
            .AsQueryable();

        if (startDate.HasValue)
            query = query.Where(t => t.TransactionDate >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(t => t.TransactionDate <= endDate.Value);

        if (accountId.HasValue)
        {
            query = query.Where(t =>
                t.AccountId == accountId.Value ||
                (t is TransferTransaction && ((TransferTransaction)t).TargetAccountId == accountId.Value));
        }

        if (categoryId.HasValue)
            query = query.Where(t => t.CategoryId == categoryId.Value);

        if (transactionType.HasValue)
            query = query.Where(t => t.TransactionType == transactionType.Value);

        var ordered = query
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id);

        var bounded = maxCount.HasValue ? ordered.Take(maxCount.Value) : ordered;

        var raw = await bounded
            .Select(t => new
            {
                t.Id,
                t.TransactionDate,
                t.TransactionType,
                t.AccountId,
                AccountName = t.Account != null ? t.Account.Name : "-",
                Currency = t.Account != null ? t.Account.Currency : CurrencyCode.TRY,
                t.CategoryId,
                CategoryName = t.Category != null ? t.Category.Name : null,
                t.Description,
                t.Amount,
                TaxRate = t is IncomeTransaction ? (((decimal?)((IncomeTransaction)t).TaxOrDeductionRate) ?? 0m) : 0m,
                PayerSource = t is IncomeTransaction ? ((IncomeTransaction)t).PayerOrSource : null,
                IsRecurringInc = t is IncomeTransaction && (((bool?)((IncomeTransaction)t).IsRecurring) ?? false),
                ExtraFee = t is ExpenseTransaction ? (((decimal?)((ExpenseTransaction)t).ExtraFee) ?? 0m) : 0m,
                Installments = t is ExpenseTransaction ? (((int?)((ExpenseTransaction)t).InstallmentCount) ?? 1) : 1,
                Merchant = t is ExpenseTransaction ? ((ExpenseTransaction)t).PayeeOrMerchant : null,
                IsEssential = t is ExpenseTransaction ? (bool?)((ExpenseTransaction)t).IsEssential : null,
                IsRecurringExp = t is ExpenseTransaction && (((bool?)((ExpenseTransaction)t).IsRecurringExpense) ?? false),
                TargetAccountName = t is TransferTransaction && ((TransferTransaction)t).TargetAccount != null
                    ? ((TransferTransaction)t).TargetAccount!.Name
                    : null,
                TransferFee = t is TransferTransaction ? (((decimal?)((TransferTransaction)t).TransferFee) ?? 0m) : 0m
            })
            .ToListAsync()
            .ConfigureAwait(false);

        return raw.Select(r =>
        {
            var symbol = r.Currency.GetSymbol();
            decimal effective;
            decimal signed;
            string typeDisplay;
            string catOrTarget;
            string detail;
            bool isRec = false;
            int inst = 1;

            switch (r.TransactionType)
            {
                case TransactionType.Income:
                    effective = r.TaxRate > 0 ? Math.Round(r.Amount * (1m - (r.TaxRate / 100m)), 2) : r.Amount;
                    signed = effective;
                    typeDisplay = "Gelir";
                    catOrTarget = r.CategoryName ?? "Gelir";
                    detail = r.TaxRate > 0
                        ? $"{r.PayerSource ?? "-"} (%{r.TaxRate:N0} kesinti)"
                        : (r.PayerSource ?? "-");
                    isRec = r.IsRecurringInc;
                    break;

                case TransactionType.Expense:
                    effective = Math.Round(r.Amount + r.ExtraFee, 2);
                    signed = -effective;
                    typeDisplay = "Gider";
                    catOrTarget = r.CategoryName ?? "Gider";
                    inst = Math.Max(1, r.Installments);
                    isRec = r.IsRecurringExp;
                    detail = inst > 1
                        ? $"{r.Merchant ?? "-"} ({inst} Taksit)"
                        : isRec
                            ? $"{r.Merchant ?? "-"} (Düzenli)"
                            : (r.Merchant ?? "-");
                    break;

                default:
                    effective = Math.Round(r.Amount + r.TransferFee, 2);
                    signed = -effective;
                    typeDisplay = "Virman";
                    catOrTarget = $"→ {r.TargetAccountName ?? "-"}";
                    detail = r.TransferFee > 0
                        ? $"Hedef: {r.TargetAccountName ?? "-"} (+{r.TransferFee:N2} {symbol} masraf)"
                        : $"Hedef: {r.TargetAccountName ?? "-"}";
                    break;
            }

            return new TransactionListItemDto
            {
                Id = r.Id,
                TransactionDate = r.TransactionDate,
                TransactionType = r.TransactionType,
                TransactionTypeDisplay = typeDisplay,
                AccountId = r.AccountId,
                AccountName = r.AccountName,
                CurrencySymbol = symbol,
                CategoryId = r.CategoryId,
                CategoryOrTargetDisplay = catOrTarget,
                Description = r.Description,
                CounterpartyOrDetail = detail,
                GrossAmount = r.Amount,
                EffectiveAmount = effective,
                SignedImpact = signed,
                IsEssential = isEssentialValue(r.TransactionType, r.IsEssential),
                IsRecurring = isRec,
                InstallmentCount = inst
            };
        }).ToList();

        static bool? isEssentialValue(TransactionType type, bool? val) =>
            type == TransactionType.Expense ? val : null;
    }
}
