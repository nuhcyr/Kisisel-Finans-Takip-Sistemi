using System.Globalization;
using System.IO;
using System.Text.Json;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;

namespace KisiselFinans.UI.Services;

public sealed class SubscriptionMetadataEntry
{
    public bool IsActive { get; set; } = true;
    public string BillingCycle { get; set; } = "Aylık";
    public bool HasAutoPay { get; set; } = true;
    public DateTime? CustomNextDate { get; set; }
}

public sealed class SubscriptionCardDto
{
    public int TransactionId { get; init; }
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public string ColorHex { get; init; } = "#4F46E5";
    public decimal RawAmount { get; init; }
    public decimal MonthlyEquivalent { get; init; }
    public string BillingCycle { get; init; } = "Aylık";
    public bool IsActive { get; init; } = true;
    public bool HasAutoPay { get; init; } = true;
    public DateTime LastPaymentDate { get; init; }
    public DateTime NextRenewalDate { get; init; }
}

public sealed class AssetBreakdownDto
{
    public decimal BankAccountsTotal { get; init; }
    public decimal CashTotal { get; init; }
    public decimal SavingsAndFxTotal { get; init; }
    public int BankCount { get; init; }
    public int CashCount { get; init; }
    public int SavingsCount { get; init; }
}

public sealed class AnalyticsReportDataDto
{
    public decimal TotalIncome { get; init; }
    public decimal TotalExpense { get; init; }
    public decimal NetFlow => TotalIncome - TotalExpense;
    public decimal SavingsRatePercent { get; init; }
    public decimal DailyAverageExpense { get; init; }
    public int DaySpan { get; init; }
    public string TopExpenseTitle { get; init; } = "Kayıt Yok";
    public string TopExpenseSub { get; init; } = "-";
    public decimal TopExpenseAmount { get; init; }

    public List<MonthlyCashFlowChartItem> TrendSeries { get; init; } = new();
    public List<BudgetStatusSummary> BudgetComparisons { get; init; } = new();
    public List<CategoryBreakdownRowDto> CategoryRows { get; init; } = new();
}

public sealed class CategoryBreakdownRowDto
{
    public string CategoryName { get; init; } = string.Empty;
    public string CategoryTypeLabel { get; init; } = string.Empty;
    public int TransactionCount { get; init; }
    public decimal TotalIncome { get; init; }
    public decimal TotalExpense { get; init; }
    public decimal NetAmount => TotalIncome - TotalExpense;
    public decimal BudgetLimit { get; init; }
    public decimal RemainingOrOver => BudgetLimit > 0 ? BudgetLimit - TotalExpense : 0m;
    public string StatusDisplay { get; init; } = "-";
}

/// <summary>
/// Mevcut DbContext, Entity ve Servis katmanını değiştirmeden UI referans görsellerindeki
/// ek alanları (abonelik aktif/pasif ToggleSwitch, yinelenme sıklığı, otomatik ödeme, varlık kırılımı
/// ve dönemsel analiz/rapor tabloları) güvenli biçimde köprüleyen yardımcı servis.
/// </summary>
public static class UiDataBridge
{
    private static readonly object FileSync = new();
    private static readonly string MetaFilePath = Path.Combine(AppContext.BaseDirectory, "ui_subscription_meta.json");
    private static Dictionary<string, SubscriptionMetadataEntry>? _cachedMeta;

    public static string NormalizeSubscriptionKey(string? title)
    {
        var userPrefix = KisiselFinans.Core.Common.UserSession.CurrentUserId ?? 0;
        return $"{userPrefix}:{(title ?? string.Empty).Trim().ToLowerInvariant()}";
    }

    public static SubscriptionMetadataEntry GetSubscriptionMeta(string? title)
    {
        var key = NormalizeSubscriptionKey(title);
        lock (FileSync)
        {
            EnsureLoadedNoLock();
            if (_cachedMeta!.TryGetValue(key, out var found))
                return found;

            return new SubscriptionMetadataEntry();
        }
    }

    public static void SaveSubscriptionMeta(string? title, bool isActive, string billingCycle = "Aylık", bool hasAutoPay = true, DateTime? nextDate = null)
    {
        var key = NormalizeSubscriptionKey(title);
        if (string.IsNullOrWhiteSpace(key))
            return;

        lock (FileSync)
        {
            EnsureLoadedNoLock();
            _cachedMeta![key] = new SubscriptionMetadataEntry
            {
                IsActive = isActive,
                BillingCycle = string.IsNullOrWhiteSpace(billingCycle) ? "Aylık" : billingCycle,
                HasAutoPay = hasAutoPay,
                CustomNextDate = nextDate
            };
            PersistNoLock();
        }
    }

    public static bool ToggleSubscriptionActive(string? title)
    {
        var key = NormalizeSubscriptionKey(title);
        lock (FileSync)
        {
            EnsureLoadedNoLock();
            if (!_cachedMeta!.TryGetValue(key, out var entry))
            {
                entry = new SubscriptionMetadataEntry { IsActive = false };
                _cachedMeta[key] = entry;
            }
            else
            {
                entry.IsActive = !entry.IsActive;
            }

            PersistNoLock();
            return entry.IsActive;
        }
    }

    private static void EnsureLoadedNoLock()
    {
        if (_cachedMeta is not null)
            return;

        try
        {
            if (File.Exists(MetaFilePath))
            {
                var json = File.ReadAllText(MetaFilePath);
                _cachedMeta = JsonSerializer.Deserialize<Dictionary<string, SubscriptionMetadataEntry>>(json)
                              ?? new Dictionary<string, SubscriptionMetadataEntry>();
                return;
            }
        }
        catch
        {
        }

        _cachedMeta = new Dictionary<string, SubscriptionMetadataEntry>();
    }

    private static void PersistNoLock()
    {
        try
        {
            var json = JsonSerializer.Serialize(_cachedMeta, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(MetaFilePath, json);
        }
        catch
        {
        }
    }

    public static DateTime ComputeNextRenewalDate(DateTime lastPaymentDate, string billingCycle, DateTime? customNextDate)
    {
        var today = DateTime.Today;
        if (customNextDate.HasValue && customNextDate.Value.Date >= today)
            return customNextDate.Value.Date;

        var candidate = lastPaymentDate.Date;
        if (candidate <= DateTime.MinValue.AddYears(1))
            candidate = today;

        int guard = 0;
        while (candidate < today && guard++ < 240)
        {
            candidate = billingCycle switch
            {
                "Haftalık" => candidate.AddDays(7),
                "Yıllık" => candidate.AddYears(1),
                _ => candidate.AddMonths(1)
            };
        }

        return candidate;
    }

    public static decimal ComputeMonthlyEquivalent(decimal amount, string billingCycle) => billingCycle switch
    {
        "Haftalık" => Math.Round(amount * 4.33m, 2),
        "Yıllık" => Math.Round(amount / 12m, 2),
        _ => Math.Round(amount, 2)
    };

    public static async Task<AssetBreakdownDto> GetAssetBreakdownAsync()
    {
        using var scope = FinanceServiceScope.Create();
        var accounts = await scope.Accounts.GetAccountsAsync(onlyActive: true).ConfigureAwait(false);

        var bankAccs = accounts.Where(a => a.AccountType == AccountType.BankAccount || a.AccountType == AccountType.CreditCard).ToList();
        var cashAccs = accounts.Where(a => a.AccountType == AccountType.Cash).ToList();
        var savAccs = accounts.Where(a => a.AccountType == AccountType.Savings || a.Currency != CurrencyCode.TRY).ToList();

        return new AssetBreakdownDto
        {
            BankAccountsTotal = bankAccs.Where(a => a.Currency == CurrencyCode.TRY).Sum(a => a.Balance),
            CashTotal = cashAccs.Where(a => a.Currency == CurrencyCode.TRY).Sum(a => a.Balance),
            SavingsAndFxTotal = accounts
                .Where(a => a.AccountType == AccountType.Savings && a.Currency == CurrencyCode.TRY)
                .Sum(a => a.Balance),
            BankCount = bankAccs.Count,
            CashCount = cashAccs.Count,
            SavingsCount = savAccs.Count
        };
    }

    public static async Task<List<SubscriptionCardDto>> GetSubscriptionCardsAsync()
    {
        using var scope = FinanceServiceScope.Create();
        var allExpenses = await scope.Transactions.GetTransactionListItemsAsync(
            startDate: DateTime.Today.AddMonths(-8),
            transactionType: TransactionType.Expense).ConfigureAwait(false);

        var categories = await scope.Categories.GetCategoriesAsync(CategoryType.Expense, onlyActive: false).ConfigureAwait(false);
        var catColorMap = categories.ToDictionary(c => c.Id, c => c.ColorHex);

        var candidates = allExpenses
            .Where(t => t.IsRecurring ||
                        t.CategoryOrTargetDisplay.Contains("Abonelik", StringComparison.OrdinalIgnoreCase) ||
                        t.CategoryOrTargetDisplay.Contains("Fatura", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id)
            .GroupBy(t => NormalizeSubscriptionKey(t.Description))
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .Select(g =>
            {
                var latest = g.First();
                var meta = GetSubscriptionMeta(latest.Description);
                var color = latest.CategoryId.HasValue && catColorMap.TryGetValue(latest.CategoryId.Value, out var hex)
                    ? hex
                    : GetBrandColor(latest.Description);

                var nextDate = ComputeNextRenewalDate(latest.TransactionDate, meta.BillingCycle, meta.CustomNextDate);
                return new SubscriptionCardDto
                {
                    TransactionId = latest.Id,
                    Key = g.Key,
                    Title = latest.Description,
                    CategoryName = latest.CategoryOrTargetDisplay,
                    AccountName = latest.AccountName,
                    ColorHex = color,
                    RawAmount = latest.EffectiveAmount,
                    MonthlyEquivalent = ComputeMonthlyEquivalent(latest.EffectiveAmount, meta.BillingCycle),
                    BillingCycle = meta.BillingCycle,
                    IsActive = meta.IsActive,
                    HasAutoPay = meta.HasAutoPay,
                    LastPaymentDate = latest.TransactionDate,
                    NextRenewalDate = nextDate
                };
            })
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.NextRenewalDate)
            .ToList();

        return candidates;
    }

    public static string GetBrandColor(string? title)
    {
        var t = (title ?? string.Empty).ToLowerInvariant();
        if (t.Contains("netflix") || t.Contains("youtube")) return "#DC2626";
        if (t.Contains("spotify")) return "#16A34A";
        if (t.Contains("icloud") || t.Contains("apple") || t.Contains("adobe")) return "#2563EB";
        if (t.Contains("amazon") || t.Contains("prime") || t.Contains("elektrik") || t.Contains("enerji")) return "#D97706";
        if (t.Contains("telekom") || t.Contains("turkcell") || t.Contains("internet") || t.Contains("fiber")) return "#0284C7";
        if (t.Contains("kira") || t.Contains("aidat")) return "#4F46E5";
        return "#6366F1";
    }

    public static async Task<AnalyticsReportDataDto> GetAnalyticsReportAsync(
        DateTime startDate,
        DateTime endDate,
        int? accountId = null,
        int? categoryId = null)
    {
        var normalizedStart = startDate.Date;
        var normalizedEnd = endDate.Date.AddDays(1).AddTicks(-1);

        using var scope = FinanceServiceScope.Create();
        var items = await scope.Transactions.GetTransactionListItemsAsync(
            startDate: normalizedStart,
            endDate: normalizedEnd,
            accountId: accountId,
            categoryId: categoryId).ConfigureAwait(false);

        // Trend grafiği için en az 6 aylık seri çekelim (seçili bitiş ayına göre son 6 ay)
        var anchorEndMonth = new DateTime(endDate.Year, endDate.Month, 1);
        var trendStartMonth = anchorEndMonth.AddMonths(-5);
        var trendEnd = anchorEndMonth.AddMonths(1).AddTicks(-1);

        var trendItems = await scope.Transactions.GetTransactionListItemsAsync(
            startDate: trendStartMonth,
            endDate: trendEnd,
            accountId: accountId,
            categoryId: categoryId).ConfigureAwait(false);

        var budgetStatuses = await scope.Budgets
            .GetPeriodBudgetStatusesAsync(endDate.Year, endDate.Month)
            .ConfigureAwait(false);

        var allCategories = await scope.Categories.GetCategoriesAsync(onlyActive: false).ConfigureAwait(false);
        var catMap = allCategories.ToDictionary(c => c.Id, c => c);

        var incomeTotal = items.Where(x => x.TransactionType == TransactionType.Income).Sum(x => x.EffectiveAmount);
        var expenseItems = items.Where(x => x.TransactionType == TransactionType.Expense).ToList();
        var expenseTotal = expenseItems.Sum(x => x.EffectiveAmount);

        var savingsRate = incomeTotal > 0
            ? Math.Round(((incomeTotal - expenseTotal) / incomeTotal) * 100m, 1)
            : 0m;

        var daySpan = Math.Max(1, (int)Math.Ceiling((endDate.Date - normalizedStart).TotalDays) + 1);
        var dailyAvg = Math.Round(expenseTotal / daySpan, 2);

        var topExp = expenseItems.OrderByDescending(e => e.EffectiveAmount).FirstOrDefault();

        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var trendList = new List<MonthlyCashFlowChartItem>(6);
        for (int i = 0; i < 6; i++)
        {
            var m = trendStartMonth.AddMonths(i);
            var mInc = trendItems
                .Where(t => t.TransactionType == TransactionType.Income &&
                            t.TransactionDate.Year == m.Year &&
                            t.TransactionDate.Month == m.Month)
                .Sum(t => t.EffectiveAmount);
            var mExp = trendItems
                .Where(t => t.TransactionType == TransactionType.Expense &&
                            t.TransactionDate.Year == m.Year &&
                            t.TransactionDate.Month == m.Month)
                .Sum(t => t.EffectiveAmount);

            trendList.Add(new MonthlyCashFlowChartItem
            {
                Year = m.Year,
                Month = m.Month,
                PeriodLabel = m.ToString("MMM yy", tr),
                TotalIncome = mInc,
                TotalExpense = mExp
            });
        }

        var budgetByCatId = budgetStatuses.ToDictionary(b => b.CategoryId, b => b);

        var groupedByCat = items
            .Where(t => t.TransactionType != TransactionType.Transfer)
            .GroupBy(t => t.CategoryId ?? -1)
            .Select(g =>
            {
                catMap.TryGetValue(g.Key, out var cat);
                budgetByCatId.TryGetValue(g.Key, out var bStat);

                var inc = g.Where(x => x.TransactionType == TransactionType.Income).Sum(x => x.EffectiveAmount);
                var exp = g.Where(x => x.TransactionType == TransactionType.Expense).Sum(x => x.EffectiveAmount);
                var limit = bStat?.LimitAmount ?? 0m;
                string statusText = limit <= 0
                    ? (inc > 0 ? "Gelir Kalemi" : "Limit Tanımsız")
                    : exp > limit
                        ? $"Aşım ({exp - limit:N0} ₺)"
                        : exp >= limit * 0.8m
                            ? "Sınırda"
                            : "Normal";

                return new CategoryBreakdownRowDto
                {
                    CategoryName = cat?.Name ?? g.First().CategoryOrTargetDisplay,
                    CategoryTypeLabel = (cat?.CategoryType == CategoryType.Income || inc > exp) ? "Gelir" : "Gider",
                    TransactionCount = g.Count(),
                    TotalIncome = inc,
                    TotalExpense = exp,
                    BudgetLimit = limit,
                    StatusDisplay = statusText
                };
            })
            .OrderByDescending(r => r.TotalExpense)
            .ThenByDescending(r => r.TotalIncome)
            .ToList();

        return new AnalyticsReportDataDto
        {
            TotalIncome = incomeTotal,
            TotalExpense = expenseTotal,
            SavingsRatePercent = savingsRate,
            DailyAverageExpense = dailyAvg,
            DaySpan = daySpan,
            TopExpenseTitle = topExp?.Description ?? "Harcama Kaydı Yok",
            TopExpenseSub = topExp is not null
                ? $"{topExp.CategoryOrTargetDisplay} • {topExp.TransactionDate:dd MMM yyyy}"
                : "Seçili aralıkta gider yok",
            TopExpenseAmount = topExp?.EffectiveAmount ?? 0m,
            TrendSeries = trendList,
            BudgetComparisons = budgetStatuses,
            CategoryRows = groupedByCat
        };
    }
}
