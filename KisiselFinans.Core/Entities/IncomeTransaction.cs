using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

public class IncomeTransaction : FinancialTransaction
{
    public IncomeTransaction()
    {
        TransactionType = TransactionType.Income;
    }

    /// <summary>
    /// Gelirin elde edildiği kurum, müşteri veya kaynak (örn. İşveren A.Ş., Kira, Freelance).
    /// </summary>
    public string? PayerOrSource { get; set; }

    /// <summary>
    /// Varsa stopaj veya vergi/kesinti yüzdesi (0 - 100 arası, varsayılan 0).
    /// </summary>
    public decimal TaxOrDeductionRate { get; set; }

    /// <summary>
    /// Düzenli tekrarlanan bir gelir mi (örn. aylık maaş veya kira geliri).
    /// </summary>
    public bool IsRecurring { get; set; }

    public decimal CalculateDeductionAmount()
    {
        if (TaxOrDeductionRate <= 0)
            return 0m;

        return Math.Round(Amount * (TaxOrDeductionRate / 100m), 2);
    }

    public decimal CalculateNetIncome()
    {
        return Math.Round(Amount - CalculateDeductionAmount(), 2);
    }

    public override decimal CalculateEffectiveAmount() => CalculateNetIncome();

    public override decimal GetSignedAccountImpact() => CalculateNetIncome();

    public override void ValidateBasicRules()
    {
        base.ValidateBasicRules();

        if (CategoryId is null && Category is null)
            throw new DomainException("Gelir işlemi için bir gelir kategorisi seçilmelidir.");

        if (Category is not null && Category.CategoryType != CategoryType.Income)
            throw new DomainException($"'{Category.Name}' bir gelir kategorisi değildir.");

        if (TaxOrDeductionRate < 0 || TaxOrDeductionRate >= 100)
            throw new DomainException("Kesinti/vergi oranı %0 ile %99,99 arasında olmalıdır.");
    }

    public override void ApplyToAccounts()
    {
        ValidateBasicRules();

        if (Account is null)
            throw new DomainException("Gelir eklenecek hesap nesnesi yüklenmemiş.");

        Account.Deposit(CalculateNetIncome());
    }

    public override void RevertFromAccounts()
    {
        if (Account is null)
            throw new DomainException("Gelir geri alınacak hesap nesnesi yüklenmemiş.");

        Account.Withdraw(CalculateNetIncome(), allowOverdraft: true);
    }
}
