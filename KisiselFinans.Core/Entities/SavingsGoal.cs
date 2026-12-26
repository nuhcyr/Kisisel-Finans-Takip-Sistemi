using KisiselFinans.Core.Common;

namespace KisiselFinans.Core.Entities;

/// <summary>
/// Kullanıcının para biriktirdiği finansal hedefleri ve birikim kumbaralarını temsil eder.
/// </summary>
public class SavingsGoal : BaseEntity
{
    public int? UserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public decimal TargetAmount { get; set; }

    public decimal CurrentAmount { get; set; }

    public string ColorHex { get; set; } = "#2563EB";

    public DateTime? TargetDate { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;

    public decimal RemainingAmount => TargetAmount > CurrentAmount
        ? Math.Round(TargetAmount - CurrentAmount, 2)
        : 0m;

    public decimal ProgressPercentage => TargetAmount > 0
        ? Math.Round(Math.Min(100m, (CurrentAmount / TargetAmount) * 100m), 1)
        : 0m;

    public void ValidateRules()
    {
        if (string.IsNullOrWhiteSpace(Title))
            throw new DomainException("Kumbara / hedef adı boş bırakılamaz.");

        if (TargetAmount <= 0)
            throw new DomainException("Hedef tutar sıfırdan büyük olmalıdır.");

        if (CurrentAmount < 0)
            throw new DomainException("Mevcut birikim tutarı negatif olamaz.");
    }

    public void AddContribution(decimal amount)
    {
        if (amount <= 0)
            throw new DomainException("Kumbaraya eklenecek tutar sıfırdan büyük olmalıdır.");

        CurrentAmount = Math.Round(CurrentAmount + amount, 2);
        MarkAsUpdated();
    }
}
