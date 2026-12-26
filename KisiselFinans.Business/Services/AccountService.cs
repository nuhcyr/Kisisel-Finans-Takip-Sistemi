using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class AccountService
{
    private readonly AppDbContext _context;

    public AccountService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<Account>> GetAccountsAsync(bool onlyActive = true)
    {
        var query = _context.Accounts.AsNoTracking().AsQueryable();

        if (onlyActive)
            query = query.Where(a => a.IsActive);

        return await query
            .OrderBy(a => a.AccountType)
            .ThenBy(a => a.Name)
            .ToListAsync();
    }

    public async Task<Account?> GetByIdAsync(int accountId)
    {
        return await _context.Accounts.FirstOrDefaultAsync(a => a.Id == accountId);
    }

    public async Task<Account> CreateAccountAsync(Account account)
    {
        if (string.IsNullOrWhiteSpace(account.Name))
            throw new DomainException("Hesap adı boş bırakılamaz.");

        if (account.CreditLimit < 0)
            throw new DomainException("Kredi / ek hesap limiti negatif olamaz.");

        if (account.AccountType == AccountType.Cash && account.InitialBalance < 0)
            throw new DomainException("Nakit hesap açılış bakiyesi negatif olamaz.");

        account.Name = account.Name.Trim();
        account.Balance = Math.Round(account.InitialBalance, 2);

        _context.Accounts.Add(account);
        await _context.SaveChangesAsync();

        return account;
    }

    public async Task<Account> UpdateAccountAsync(Account updated)
    {
        if (string.IsNullOrWhiteSpace(updated.Name))
            throw new DomainException("Hesap adı boş bırakılamaz.");

        if (updated.CreditLimit < 0)
            throw new DomainException("Kredi / ek hesap limiti negatif olamaz.");

        if (updated.AccountType == AccountType.Cash && updated.Balance < 0)
            throw new DomainException("Nakit hesap bakiyesi negatif olamaz.");

        var existing = await _context.Accounts.FirstOrDefaultAsync(a => a.Id == updated.Id)
            ?? throw new DomainException("Güncellenecek hesap bulunamadı.");

        existing.Name = updated.Name.Trim();
        existing.AccountType = updated.AccountType;
        existing.Currency = updated.Currency;
        existing.Balance = Math.Round(updated.Balance, 2);
        existing.CreditLimit = Math.Round(updated.CreditLimit, 2);
        existing.InstitutionName = string.IsNullOrWhiteSpace(updated.InstitutionName) ? null : updated.InstitutionName.Trim();
        existing.AccountNumberOrLastFour = string.IsNullOrWhiteSpace(updated.AccountNumberOrLastFour) ? null : updated.AccountNumberOrLastFour.Trim();
        existing.Description = string.IsNullOrWhiteSpace(updated.Description) ? null : updated.Description.Trim();
        existing.MarkAsUpdated();

        await _context.SaveChangesAsync();
        return existing;
    }

    public async Task<Dictionary<CurrencyCode, decimal>> GetNetWorthByCurrencyAsync()
    {
        var activeAccounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync();

        return activeAccounts
            .GroupBy(a => a.Currency)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Balance));
    }
}
