using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

public class TransferTransaction : FinancialTransaction
{
    public TransferTransaction()
    {
        TransactionType = TransactionType.Transfer;
    }

    public int TargetAccountId { get; set; }

    public Account? TargetAccount { get; set; }

    /// <summary>
    /// Varsa EFT / Havale transfer komisyonu (kaynak hesaptan düşülür).
    /// </summary>
    public decimal TransferFee { get; set; }

    public decimal CalculateTotalSourceDeduction()
    {
        return Math.Round(Amount + TransferFee, 2);
    }

    public override decimal CalculateEffectiveAmount() => CalculateTotalSourceDeduction();

    public override decimal GetSignedAccountImpact() => -CalculateTotalSourceDeduction();

    public override void ValidateBasicRules()
    {
        base.ValidateBasicRules();

        if (TargetAccountId <= 0 && TargetAccount is null)
            throw new DomainException("Transfer işlemi için geçerli bir hedef hesap seçilmelidir.");

        if (Account is not null && TargetAccount is not null && Account.Id == TargetAccount.Id && Account.Id != 0)
            throw new DomainException("Kaynak hesap ile hedef hesap aynı olamaz.");

        if (AccountId > 0 && TargetAccountId > 0 && AccountId == TargetAccountId)
            throw new DomainException("Kaynak hesap ile hedef hesap aynı olamaz.");

        if (TransferFee < 0)
            throw new DomainException("Transfer ücreti negatif olamaz.");

        if (Account is not null && TargetAccount is not null && Account.Currency != TargetAccount.Currency)
            throw new DomainException("Doğrudan transfer için kaynak ve hedef hesabın para birimi aynı olmalıdır.");
    }

    public override void ApplyToAccounts()
    {
        ValidateBasicRules();

        if (Account is null || TargetAccount is null)
            throw new DomainException("Transfer işlemi için kaynak ve hedef hesap nesneleri yüklenmemiş.");

        if (ReferenceEquals(Account, TargetAccount))
            throw new DomainException("Kaynak hesap ile hedef hesap aynı olamaz.");

        if (!TargetAccount.IsActive)
            throw new DomainException($"Hedef hesap ('{TargetAccount.Name}') pasif durumda olduğu için transfer yapılamaz.");

        Account.Withdraw(CalculateTotalSourceDeduction());
        TargetAccount.Deposit(Amount);
    }

    public override void RevertFromAccounts()
    {
        if (Account is null || TargetAccount is null)
            throw new DomainException("Transfer geri alınırken kaynak ve hedef hesap nesneleri yüklenmemiş.");

        TargetAccount.Withdraw(Amount, allowOverdraft: true);
        Account.Deposit(CalculateTotalSourceDeduction());
    }
}
