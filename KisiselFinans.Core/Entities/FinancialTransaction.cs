using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

/// <summary>
/// Gelir, Gider ve Hesaplar Arası Transfer işlemlerinin ortak özellik ve davranışlarını
/// barındıran soyut temel finansal işlem sınıfı.
/// </summary>
public abstract class FinancialTransaction : BaseEntity
{
    public int? UserId { get; set; }

    public decimal Amount { get; set; }

    public DateTime TransactionDate { get; set; } = DateTime.Now;

    public string Description { get; set; } = string.Empty;

    public int AccountId { get; set; }

    public Account? Account { get; set; }

    public int? CategoryId { get; set; }

    public Category? Category { get; set; }

    public TransactionType TransactionType { get; protected set; }

    public virtual void ValidateBasicRules()
    {
        if (Amount <= 0)
            throw new DomainException("İşlem tutarı sıfırdan büyük olmalıdır.");

        if (AccountId <= 0 && Account is null)
            throw new DomainException("İşlem için geçerli bir hesap seçilmelidir.");
    }

    /// <summary>
    /// Kesinti, komisyon veya ek ücretler dahil işlemin hesaba yansıyan gerçek tutarını hesaplar.
    /// </summary>
    public abstract decimal CalculateEffectiveAmount();

    /// <summary>
    /// Ana hesaba yönlü etkisini döner (Gelir için pozitif, Gider ve Transfer çıkışı için negatif).
    /// </summary>
    public abstract decimal GetSignedAccountImpact();

    /// <summary>
    /// İşlemin bakiye etkisini ilgili hesap(lar) üzerine uygular.
    /// </summary>
    public abstract void ApplyToAccounts();

    /// <summary>
    /// İşlem silindiğinde veya güncellendiğinde bakiye etkisini ilgili hesap(lar)dan geri alır.
    /// </summary>
    public abstract void RevertFromAccounts();
}
