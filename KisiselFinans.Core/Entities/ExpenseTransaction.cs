using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

public class ExpenseTransaction : FinancialTransaction
{
    public ExpenseTransaction()
    {
        TransactionType = TransactionType.Expense;
    }

    /// <summary>
    /// Harcamanın yapıldığı mağaza, kurum veya kişi (örn. Migros, BEDAŞ, Akaryakıt İstasyonu).
    /// </summary>
    public string? PayeeOrMerchant { get; set; }

    /// <summary>
    /// Zorunlu ihtiyaç harcaması mı (kira, fatura, temel gıda) yoksa isteğe bağlı harcama mı.
    /// </summary>
    public bool IsEssential { get; set; } = true;

    /// <summary>
    /// Kredi kartı vb. harcamalarda taksit sayısı (peşin işlemlerde 1).
    /// </summary>
    public int InstallmentCount { get; set; } = 1;

    /// <summary>
    /// Varsa ek işlem ücreti, komisyon veya gecikme bedeli.
    /// </summary>
    public decimal ExtraFee { get; set; }

    /// <summary>
    /// Aylık düzenli tekrarlanan gider veya aktif abonelik ödemesi mi (Netflix, Kira, İnternet vb.).
    /// </summary>
    public bool IsRecurringExpense { get; set; }

    public decimal CalculateTotalOutflow()
    {
        return Math.Round(Amount + ExtraFee, 2);
    }

    public decimal CalculateMonthlyInstallmentAmount()
    {
        var count = InstallmentCount > 1 ? InstallmentCount : 1;
        return Math.Round(CalculateTotalOutflow() / count, 2);
    }

    public override decimal CalculateEffectiveAmount() => CalculateTotalOutflow();

    public override decimal GetSignedAccountImpact() => -CalculateTotalOutflow();

    public override void ValidateBasicRules()
    {
        base.ValidateBasicRules();

        if (CategoryId is null && Category is null)
            throw new DomainException("Gider işlemi için bir gider kategorisi seçilmelidir.");

        if (Category is not null && Category.CategoryType != CategoryType.Expense)
            throw new DomainException($"'{Category.Name}' bir gider kategorisi değildir.");

        if (InstallmentCount < 1 || InstallmentCount > 120)
            throw new DomainException("Taksit sayısı 1 ile 120 arasında olmalıdır.");

        if (ExtraFee < 0)
            throw new DomainException("Ek ücret/komisyon negatif olamaz.");
    }

    public override void ApplyToAccounts()
    {
        ValidateBasicRules();

        if (Account is null)
            throw new DomainException("Gider düşülecek hesap nesnesi yüklenmemiş.");

        Account.Withdraw(CalculateTotalOutflow());
    }

    public override void RevertFromAccounts()
    {
        if (Account is null)
            throw new DomainException("Gider geri alınacak hesap nesnesi yüklenmemiş.");

        Account.Deposit(CalculateTotalOutflow());
    }
}
