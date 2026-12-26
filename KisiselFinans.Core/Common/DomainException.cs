namespace KisiselFinans.Core.Common;

/// <summary>
/// Finansal iş kuralları (yetersiz bakiye, geçersiz tutar, hatalı kategori eşleşmesi vb.)
/// ihlal edildiğinde fırlatılan alan (domain) istisnası.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}
