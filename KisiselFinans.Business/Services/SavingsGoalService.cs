using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class SavingsGoalService
{
    private readonly AppDbContext _context;

    public SavingsGoalService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<SavingsGoal>> GetActiveGoalsAsync()
    {
        return await _context.SavingsGoals
            .AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Id)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    public async Task<SavingsGoal> CreateGoalAsync(
        string title,
        decimal targetAmount,
        decimal initialAmount = 0m,
        string colorHex = "#2563EB",
        DateTime? targetDate = null,
        string? notes = null)
    {
        var goal = new SavingsGoal
        {
            Title = title?.Trim() ?? string.Empty,
            TargetAmount = Math.Round(targetAmount, 2),
            CurrentAmount = Math.Round(initialAmount, 2),
            ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "#2563EB" : colorHex,
            TargetDate = targetDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true
        };

        goal.ValidateRules();

        _context.SavingsGoals.Add(goal);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return goal;
    }

    public async Task<SavingsGoal> AddContributionAsync(int goalId, decimal amount)
    {
        var goal = await _context.SavingsGoals.FirstOrDefaultAsync(g => g.Id == goalId).ConfigureAwait(false)
            ?? throw new DomainException("Birikim eklenecek kumbara bulunamadı.");

        goal.AddContribution(amount);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return goal;
    }

    public async Task DeleteGoalAsync(int goalId)
    {
        var goal = await _context.SavingsGoals.FirstOrDefaultAsync(g => g.Id == goalId).ConfigureAwait(false)
            ?? throw new DomainException("Silinecek hedef bulunamadı.");

        _context.SavingsGoals.Remove(goal);
        await _context.SaveChangesAsync().ConfigureAwait(false);
    }
}
