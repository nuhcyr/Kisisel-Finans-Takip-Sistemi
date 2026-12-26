namespace KisiselFinans.Core.Enums;

public enum CurrencyCode
{
    TRY = 1,
    USD = 2,
    EUR = 3,
    GBP = 4
}

public static class CurrencyCodeExtensions
{
    public static string GetSymbol(this CurrencyCode currency) => currency switch
    {
        CurrencyCode.TRY => "₺",
        CurrencyCode.USD => "$",
        CurrencyCode.EUR => "€",
        CurrencyCode.GBP => "£",
        _ => currency.ToString()
    };
}
