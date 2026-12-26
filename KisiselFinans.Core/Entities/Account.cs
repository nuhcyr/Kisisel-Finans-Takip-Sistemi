using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

public class Account : BaseEntity
{
    public int? UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public AccountType AccountType { get; set; }

    public CurrencyCode Currency { get; set; } = CurrencyCode.TRY;

    /// <summary>
    /// Hesap ilk açıldığındaki başlangıç bakiyesi.
    /// Kredi kartlarında açılış borcu varsa negatif değer olarak girilebilir.
    /// </summary>
    public decimal InitialBalance { get; set; }

    /// <summary>
    /// Hesabın güncel net bakiyesi.
    /// Nakit/Banka hesaplarında pozitif değer mevcut parayı;
    /// Kredi kartı (veya ek hesap) kullanımında negatif değer güncel borcu ifade eder.
    /// </summary>
    public decimal Balance { get; set; }

    /// <summary>
    /// Kredi kartı toplam limiti veya vadesiz banka hesabı KMH (ek hesap) limiti.
    /// Nakit hesaplarda 0 olarak kalır.
    /// </summary>
    public decimal CreditLimit { get; set; }

    public string? InstitutionName { get; set; }

    public string? AccountNumberOrLastFour { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<FinancialTransaction> Transactions { get; set; } = new List<FinancialTransaction>();

    public ICollection<TransferTransaction> IncomingTransfers { get; set; } = new List<TransferTransaction>();

    /// <summary>
    /// Harcama veya transfer için kullanılabilir toplam tutar (Bakiye + Kredi/KMH Limiti).
    /// </summary>
    public decimal AvailableBalance => Balance + CreditLimit;

    /// <summary>
    /// Bakiye sıfırın altındaysa (kredi kartı borcu veya ek hesap kullanımı) pozitif borç tutarını döner.
    /// </summary>
    public decimal CurrentDebt => Balance < 0 ? Math.Abs(Balance) : 0m;

    public bool CanWithdraw(decimal amount)
    {
        if (amount <= 0)
            return false;

        return IsActive && AvailableBalance >= amount;
    }

    public void Deposit(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("Hesaba eklenecek tutar sıfırdan büyük olmalıdır.");

        Balance = Math.Round(Balance + amount, 2);
        MarkAsUpdated();
    }

    public void Withdraw(decimal amount, bool allowOverdraft = false)
    {
        if (amount <= 0)
            throw new DomainException("Hesaptan düşülecek tutar sıfırdan büyük olmalıdır.");

        if (!allowOverdraft && !IsActive)
            throw new DomainException($"'{Name}' hesabı pasif durumda olduğu için çıkış işlemi yapılamaz.");

        if (!allowOverdraft && AvailableBalance < amount)
        {
            var symbol = Currency.GetSymbol();
            throw new DomainException(
                $"'{Name}' hesabında yeterli bakiye/limit yok. Kullanılabilir tutar: {AvailableBalance:N2} {symbol}, İstenen: {amount:N2} {symbol}");
        }

        Balance = Math.Round(Balance - amount, 2);
        MarkAsUpdated();
    }
}
