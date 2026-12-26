using System.IO;
using System.Text;
using DevExpress.Utils.Svg;

namespace KisiselFinans.UI.Theme;

/// <summary>
/// Referans görsellerle uyumlu DirectX vektör SVG ikonları.
/// </summary>
public static class SvgIcons
{
    private static SvgImage Parse(string innerSvg, string strokeHex = "#4F46E5", float strokeWidth = 2.0f)
    {
        var xml =
            $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="{strokeHex}" stroke-width="{strokeWidth.ToString(System.Globalization.CultureInfo.InvariantCulture)}" stroke-linecap="round" stroke-linejoin="round">{innerSvg}</svg>""";
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return SvgImage.FromStream(ms);
    }

    public static SvgImage Dashboard(string color = "#475569") => Parse(
        """<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/>""",
        color);

    public static SvgImage Transactions(string color = "#475569") => Parse(
        """<path d="M7 10h14l-4-4"/><path d="M17 14H3l4 4"/>""",
        color);

    public static SvgImage Wallet(string color = "#475569") => Parse(
        """<rect x="2" y="5" width="20" height="14" rx="2.5"/><path d="M2 10h20"/><path d="M6 15h4"/>""",
        color);

    public static SvgImage Subscriptions(string color = "#475569") => Parse(
        """<path d="M17 2l4 4-4 4"/><path d="M3 11v-1a4 4 0 0 1 4-4h14"/><path d="M7 22l-4-4 4-4"/><path d="M21 13v1a4 4 0 0 1-4 4H3"/>""",
        color);

    public static SvgImage BudgetBag(string color = "#475569") => Parse(
        """<circle cx="12" cy="13" r="8"/><path d="M12 5V2"/><path d="M9 3h6"/><path d="M12 10v6"/><path d="M9.5 12.5h5"/>""",
        color);

    public static SvgImage Analytics(string color = "#475569") => Parse(
        """<line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/><line x1="3" y1="20" x2="21" y2="20"/>""",
        color);

    public static SvgImage Plus(string color = "#FFFFFF") => Parse(
        """<line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/>""",
        color, 2.3f);

    public static SvgImage Minus(string color = "#FFFFFF") => Parse(
        """<line x1="5" y1="12" x2="19" y2="12"/>""",
        color, 2.3f);

    public static SvgImage Transfer(string color = "#FFFFFF") => Parse(
        """<path d="M7 10h14l-4-4"/><path d="M17 14H3l4 4"/>""",
        color, 2.1f);

    public static SvgImage Refresh(string color = "#334155") => Parse(
        """<path d="M21 12a9 9 0 1 1-2.64-6.36"/><polyline points="21 3 21 9 15 9"/>""",
        color, 2.0f);

    public static SvgImage Export(string color = "#334155") => Parse(
        """<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/>""",
        color, 2.0f);

    public static SvgImage FilterClear(string color = "#334155") => Parse(
        """<polygon points="22 3 2 3 10 12.46 10 19 14 21 14 12.46 22 3"/>""",
        color, 2.0f);

    public static SvgImage Bell(string color = "#334155") => Parse(
        """<path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/>""",
        color, 2.0f);

    public static SvgImage Trash(string color = "#DC2626") => Parse(
        """<polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6"/><path d="M14 11v6"/>""",
        color, 2.0f);

    public static SvgImage Sparkle(string color = "#4F46E5") => Parse(
        """<path d="M12 3l2.2 5.8L20 11l-5.8 2.2L12 19l-2.2-5.8L4 11l5.8-2.2L12 3z"/>""",
        color, 2.0f);
}
