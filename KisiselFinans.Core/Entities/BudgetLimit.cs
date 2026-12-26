using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;

namespace KisiselFinans.Core.Entities;

public class BudgetLimit : BaseEntity
{
    public int? UserId { get; set; }

    public int CategoryId { get; set; }

    public Category? Category { get; set; }

    public int Year { get; set; }

    public int Month { get; set; }

    public decimal LimitAmount { get; set; }

    /// <summary>
    /// Kullanıcıya "Bütçe sınırına yaklaşıldı" uyarısı verilecek eşik yüzdesi (varsayılan %80).
    /// </summary>
    public decimal WarningThresholdPercentage { get; set; } = 80m;

    public string? Notes { get; set; }

    public void ValidateRules()
    {
        if (Year < 2000 || Year > 2100)
            throw new DomainException("Geçerli bir bütçe yılı girilmelidir.");

        if (Month < 1 || Month > 12)
            throw new DomainException("Bütçe ayı 1 ile 12 arasında olmalıdır.");

        if (LimitAmount <= 0)
            throw new DomainException("Aylık bütçe limiti sıfırdan büyük olmalıdır.");

        if (WarningThresholdPercentage <= 0 || WarningThresholdPercentage > 100)
            throw new DomainException("Uyarı eşiği yüzdesi 1 ile 100 arasında olmalıdır.");

        if (Category is not null && Category.CategoryType != CategoryType.Expense)
            throw new DomainException("Aylık harcama bütçesi yalnızca Gider kategorileri için tanımlanabilir.");
    }

    public BudgetStatusSummary EvaluateStatus(decimal currentSpentAmount, string? categoryNameOverride = null)
    {
        var spent = Math.Max(0m, Math.Round(currentSpentAmount, 2));
        var categoryName = categoryNameOverride ?? Category?.Name ?? $"Kategori #{CategoryId}";
        var usagePercentage = LimitAmount > 0
            ? Math.Round((spent / LimitAmount) * 100m, 1)
            : 0m;

        BudgetAlertLevel alertLevel;
        string message;

        if (spent > LimitAmount)
        {
            var exceeded = spent - LimitAmount;
            alertLevel = BudgetAlertLevel.Exceeded;
            message = $"BÜTÇE AŞILDI: '{categoryName}' kategorisinde aylık {LimitAmount:N2} ₺ sınırı {exceeded:N2} ₺ aşıldı (%{usagePercentage:N1}).";
        }
        else if (spent == LimitAmount)
        {
            alertLevel = BudgetAlertLevel.LimitReached;
            message = $"SINIRA ULAŞILDI: '{categoryName}' kategorisi için belirlenen {LimitAmount:N2} ₺ aylık bütçenin tamamı kullanıldı.";
        }
        else if (usagePercentage >= WarningThresholdPercentage)
        {
            var remaining = LimitAmount - spent;
            alertLevel = BudgetAlertLevel.ApproachingLimit;
            message = $"SINIRA YAKLAŞILDI: '{categoryName}' bütçesinin %{usagePercentage:N1}'i harcandı. Kalan limit: {remaining:N2} ₺.";
        }
        else
        {
            var remaining = LimitAmount - spent;
            alertLevel = BudgetAlertLevel.Normal;
            message = $"'{categoryName}' bütçesi normal seviyede (%{usagePercentage:N1}). Kalan limit: {remaining:N2} ₺.";
        }

        return new BudgetStatusSummary
        {
            BudgetLimitId = Id,
            CategoryId = CategoryId,
            CategoryName = categoryName,
            Year = Year,
            Month = Month,
            LimitAmount = LimitAmount,
            SpentAmount = spent,
            UsagePercentage = usagePercentage,
            WarningThresholdPercentage = WarningThresholdPercentage,
            AlertLevel = alertLevel,
            AlertMessage = message
        };
    }
}
