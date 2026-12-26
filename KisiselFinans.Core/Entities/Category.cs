using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.Core.Entities;

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public CategoryType CategoryType { get; set; }

    public string? Description { get; set; }

    /// <summary>
    /// Grafiklerde ve kategori etiketlerinde kullanılacak HEX renk kodu (örn. #2ECC71).
    /// </summary>
    public string ColorHex { get; set; } = "#3498DB";

    public string? IconName { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<FinancialTransaction> Transactions { get; set; } = new List<FinancialTransaction>();

    public ICollection<BudgetLimit> BudgetLimits { get; set; } = new List<BudgetLimit>();
}
