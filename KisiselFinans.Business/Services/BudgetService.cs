using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class BudgetService
{
    private readonly AppDbContext _context;

    public BudgetService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<BudgetLimit> SetMonthlyBudgetAsync(
        int categoryId,
        int year,
        int month,
        decimal limitAmount,
        decimal warningThresholdPercentage = 80m,
        string? notes = null)
    {
        var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == categoryId)
            ?? throw new DomainException("Bütçe tanımlanacak kategori bulunamadı.");

        if (category.CategoryType != CategoryType.Expense)
            throw new DomainException("Aylık bütçe sınırı yalnızca gider kategorileri için belirlenebilir.");

        var existing = await _context.BudgetLimits
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.CategoryId == categoryId && b.Year == year && b.Month == month);

        if (existing is not null)
        {
            existing.LimitAmount = Math.Round(limitAmount, 2);
            existing.WarningThresholdPercentage = warningThresholdPercentage;
            existing.Notes = notes;
            existing.ValidateRules();

            await _context.SaveChangesAsync();
            return existing;
        }

        var budgetLimit = new BudgetLimit
        {
            CategoryId = categoryId,
            Category = category,
            Year = year,
            Month = month,
            LimitAmount = Math.Round(limitAmount, 2),
            WarningThresholdPercentage = warningThresholdPercentage,
            Notes = notes
        };

        budgetLimit.ValidateRules();

        _context.BudgetLimits.Add(budgetLimit);
        await _context.SaveChangesAsync();
        return budgetLimit;
    }

    public async Task<BudgetStatusSummary?> EvaluateCategoryBudgetAsync(int categoryId, int year, int month)
    {
        var budgetLimit = await _context.BudgetLimits
            .AsNoTracking()
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.CategoryId == categoryId && b.Year == year && b.Month == month);

        if (budgetLimit is null)
            return null;

        var periodStart = new DateTime(year, month, 1);
        var periodEnd = periodStart.AddMonths(1);

        var totalSpent = await _context.ExpenseTransactions
            .AsNoTracking()
            .Where(e => e.CategoryId == categoryId &&
                        e.TransactionDate >= periodStart &&
                        e.TransactionDate < periodEnd)
            .SumAsync(e => (decimal?)(e.Amount + e.ExtraFee)) ?? 0m;

        return budgetLimit.EvaluateStatus(totalSpent);
    }

    public async Task<List<BudgetStatusSummary>> GetPeriodBudgetStatusesAsync(int year, int month)
    {
        var budgetLimits = await _context.BudgetLimits
            .AsNoTracking()
            .Include(b => b.Category)
            .Where(b => b.Year == year && b.Month == month)
            .ToListAsync();

        if (budgetLimits.Count == 0)
            return new List<BudgetStatusSummary>();

        var periodStart = new DateTime(year, month, 1);
        var periodEnd = periodStart.AddMonths(1);

        var spentByCategory = await _context.ExpenseTransactions
            .AsNoTracking()
            .Where(e => e.CategoryId.HasValue &&
                        e.TransactionDate >= periodStart &&
                        e.TransactionDate < periodEnd)
            .GroupBy(e => e.CategoryId!.Value)
            .Select(g => new
            {
                CategoryId = g.Key,
                TotalSpent = g.Sum(e => e.Amount + e.ExtraFee)
            })
            .ToDictionaryAsync(x => x.CategoryId, x => x.TotalSpent);

        return budgetLimits
            .Select(limit =>
            {
                var spent = spentByCategory.GetValueOrDefault(limit.CategoryId, 0m);
                return limit.EvaluateStatus(spent);
            })
            .OrderByDescending(s => s.UsagePercentage)
            .ToList();
    }

    public async Task<List<BudgetStatusSummary>> GetActiveBudgetWarningsAsync(int year, int month)
    {
        var allStatuses = await GetPeriodBudgetStatusesAsync(year, month);
        return allStatuses.Where(s => s.HasWarning).ToList();
    }
}
