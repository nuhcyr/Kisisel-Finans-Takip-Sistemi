using System.Globalization;
using KisiselFinans.Business.Models;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class DashboardService
{
    private readonly AppDbContext _context;
    private readonly BudgetService _budgetService;

    public DashboardService(
        AppDbContext context,
        BudgetService budgetService)
    {
        _context = context;
        _budgetService = budgetService;
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(DateTime? referenceDate = null, int monthsBack = 6)
    {
        var anchor = referenceDate ?? DateTime.Today;
        var totalMonths = Math.Max(2, monthsBack);
        var currentMonthStart = new DateTime(anchor.Year, anchor.Month, 1);
        var nextMonthStart = currentMonthStart.AddMonths(1);
        var chartWindowStart = currentMonthStart.AddMonths(-(totalMonths - 1));

        // 1. Aktif hesap bakiyeleri (yalnızca gerekli alanlar)
        var activeAccountBalances = await _context.Accounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => new { a.Currency, a.Balance })
            .ToListAsync()
            .ConfigureAwait(false);

        var totalTry = activeAccountBalances
            .Where(a => a.Currency == CurrencyCode.TRY)
            .Sum(a => a.Balance);

        var otherCurrencies = activeAccountBalances
            .Where(a => a.Currency != CurrencyCode.TRY)
            .GroupBy(a => a.Currency)
            .Select(g => $"{g.Sum(x => x.Balance):N2} {g.Key.GetSymbol()}")
            .ToList();

        var secondarySummary = otherCurrencies.Count > 0
            ? $"Ek Döviz: {string.Join(" • ", otherCurrencies)}"
            : $"{activeAccountBalances.Count} aktif TL hesabı";

        // 2. Son 6 Ay Gelir Kayıtları
        var incomeRows = await _context.IncomeTransactions
            .AsNoTracking()
            .Where(i => i.TransactionDate >= chartWindowStart &&
                        i.TransactionDate < nextMonthStart &&
                        i.Account != null &&
                        i.Account.Currency == CurrencyCode.TRY)
            .Select(i => new
            {
                i.TransactionDate.Year,
                i.TransactionDate.Month,
                i.Amount,
                i.TaxOrDeductionRate
            })
            .ToListAsync()
            .ConfigureAwait(false);

        // 3. Son 6 Ay Gider Kayıtları
        var expenseRows = await _context.ExpenseTransactions
            .AsNoTracking()
            .Where(e => e.TransactionDate >= chartWindowStart &&
                        e.TransactionDate < nextMonthStart &&
                        e.Account != null &&
                        e.Account.Currency == CurrencyCode.TRY)
            .Select(e => new
            {
                e.Id,
                e.TransactionDate,
                e.TransactionDate.Year,
                e.TransactionDate.Month,
                TotalOutflow = e.Amount + (((decimal?)e.ExtraFee) ?? 0m),
                e.Description,
                e.PayeeOrMerchant,
                IsRecurringExpense = ((bool?)e.IsRecurringExpense) ?? false,
                CategoryName = e.Category != null ? e.Category.Name : "Diğer",
                ColorHex = e.Category != null ? e.Category.ColorHex : "#2563EB"
            })
            .ToListAsync()
            .ConfigureAwait(false);

        var curYear = currentMonthStart.Year;
        var curMonth = currentMonthStart.Month;

        var currentMonthIncomes = incomeRows
            .Where(i => i.Year == curYear && i.Month == curMonth)
            .ToList();

        var currentMonthExpenses = expenseRows
            .Where(e => e.Year == curYear && e.Month == curMonth)
            .ToList();

        static decimal CalcNetIncome(decimal amount, decimal taxRate) =>
            taxRate > 0 ? Math.Round(amount * (1m - (taxRate / 100m)), 2) : amount;

        var totalMonthIncome = currentMonthIncomes.Sum(i => CalcNetIncome(i.Amount, i.TaxOrDeductionRate));
        var totalMonthExpense = currentMonthExpenses.Sum(e => Math.Round(e.TotalOutflow, 2));
        var currentNetFlow = totalMonthIncome - totalMonthExpense;

        // Aylık değişim yüzdesi
        var previousNetWorthEstimate = totalTry - currentNetFlow;
        var changePct = Math.Abs(previousNetWorthEstimate) > 0.01m
            ? Math.Round((currentNetFlow / Math.Abs(previousNetWorthEstimate)) * 100m, 1)
            : (currentNetFlow > 0 ? 100m : 0m);

        // 4. Kategori Bazlı Gider Dağılımı
        var categoryExpenses = currentMonthExpenses
            .GroupBy(e => new { e.CategoryName, e.ColorHex })
            .Select(g =>
            {
                var sum = g.Sum(x => Math.Round(x.TotalOutflow, 2));
                return new CategoryExpenseChartItem
                {
                    CategoryName = g.Key.CategoryName,
                    ColorHex = g.Key.ColorHex,
                    TotalAmount = sum,
                    Percentage = totalMonthExpense > 0 ? Math.Round((sum / totalMonthExpense) * 100m, 1) : 0m
                };
            })
            .OrderByDescending(x => x.TotalAmount)
            .ToList();

        // 5. Son 6 Ay Aylık Gelir-Gider Serisi + Net Varlık Spline Trend Serisi
        var trCulture = CultureInfo.GetCultureInfo("tr-TR");
        var monthlyFlows = new List<MonthlyCashFlowChartItem>(totalMonths);

        for (int idx = 0; idx < totalMonths; idx++)
        {
            var mDate = chartWindowStart.AddMonths(idx);
            var mYear = mDate.Year;
            var mMonth = mDate.Month;

            var mIncome = incomeRows
                .Where(x => x.Year == mYear && x.Month == mMonth)
                .Sum(x => CalcNetIncome(x.Amount, x.TaxOrDeductionRate));

            var mExpense = expenseRows
                .Where(x => x.Year == mYear && x.Month == mMonth)
                .Sum(x => Math.Round(x.TotalOutflow, 2));

            monthlyFlows.Add(new MonthlyCashFlowChartItem
            {
                Year = mYear,
                Month = mMonth,
                PeriodLabel = mDate.ToString("MMM yy", trCulture),
                TotalIncome = mIncome,
                TotalExpense = mExpense
            });
        }

        // Güncel net varlıktan geriye doğru aylık net akışları düşerek kümülatif spline varlık eğrisini üret
        var trendPoints = new NetWorthTrendPoint[totalMonths];
        decimal runningWorth = totalTry;
        for (int idx = totalMonths - 1; idx >= 0; idx--)
        {
            var flow = monthlyFlows[idx];
            trendPoints[idx] = new NetWorthTrendPoint
            {
                PeriodLabel = flow.PeriodLabel,
                BalanceValue = runningWorth,
                NetFlow = flow.NetFlow
            };
            runningWorth = Math.Round(runningWorth - flow.NetFlow, 2);
        }

        // 6. Aktif Abonelikler & Düzenli Ödemeler (En güncel tekil düzenli giderler)
        var subscriptions = expenseRows
            .Where(e => e.IsRecurringExpense ||
                        e.CategoryName.Contains("Abonelik", StringComparison.OrdinalIgnoreCase) ||
                        e.CategoryName.Contains("Fatura", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.TransactionDate)
            .GroupBy(e => e.Description.Trim().ToLowerInvariant())
            .Select(g =>
            {
                var latest = g.First();
                return new SubscriptionItemDto
                {
                    TransactionId = latest.Id,
                    Title = latest.Description,
                    Subtitle = string.IsNullOrWhiteSpace(latest.PayeeOrMerchant)
                        ? latest.CategoryName
                        : $"{latest.PayeeOrMerchant} • {latest.CategoryName}",
                    CategoryColorHex = latest.ColorHex,
                    Amount = Math.Round(latest.TotalOutflow, 2),
                    LastDate = latest.TransactionDate
                };
            })
            .Take(6)
            .ToList();

        // 7. Birikim Kumbaraları & Hedefler
        var savingsGoals = await _context.SavingsGoals
            .AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Id)
            .ToListAsync()
            .ConfigureAwait(false);

        // 8. Aktif Bütçe Uyarıları ve Son İşlemler
        var budgetAlerts = await _budgetService
            .GetActiveBudgetWarningsAsync(anchor.Year, anchor.Month)
            .ConfigureAwait(false);

        var recentList = await QueryProjectedTransactionsAsync(maxCount: 10)
            .ConfigureAwait(false);

        return new DashboardSummaryDto
        {
            TotalNetWorthTry = totalTry,
            SecondaryCurrenciesSummary = secondarySummary,
            ActiveAccountCount = activeAccountBalances.Count,
            CurrentMonthIncome = totalMonthIncome,
            CurrentMonthIncomeCount = currentMonthIncomes.Count,
            CurrentMonthExpense = totalMonthExpense,
            CurrentMonthExpenseCount = currentMonthExpenses.Count,
            MonthlyChangePercentage = changePct,
            ActiveBudgetWarningCount = budgetAlerts.Count,
            ExceededBudgetCount = budgetAlerts.Count(b => b.AlertLevel == BudgetAlertLevel.Exceeded),
            CategoryExpenses = categoryExpenses,
            MonthlyCashFlows = monthlyFlows,
            NetWorthTrend = trendPoints.ToList(),
            ActiveSubscriptions = subscriptions,
            SavingsGoals = savingsGoals,
            RecentTransactions = recentList,
            BudgetAlerts = budgetAlerts
        };
    }

    private async Task<List<TransactionListItemDto>> QueryProjectedTransactionsAsync(int maxCount)
    {
        var raw = await _context.Transactions
            .AsNoTracking()
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id)
            .Take(maxCount)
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
                        ? $"Hedef: {r.TargetAccountName ?? "-"} (+{r.TransferFee:N2} {symbol})"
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
                IsEssential = r.IsEssential,
                IsRecurring = isRec,
                InstallmentCount = inst
            };
        }).ToList();
    }
}
