using System.Net;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Views.Grid;
using KisiselFinans.Core.Enums;

namespace KisiselFinans.UI.Theme;

/// <summary>
/// Görsel referanslarla birebir eşleşen WXI Açık Tema tasarım sistemi:
/// Zemin #F6F8FB, Kartlar #FFFFFF, İnce Sınırlar #E6ECF5, Yazı Tipi Segoe UI,
/// Gelir #16A34A, Gider #DC2626, Vurgu #4F46E5.
/// </summary>
public static class UiTheme
{
    // Ana Yüzey ve Sınır Renkleri (Görsellerle Birebir)
    public static readonly Color CanvasBackground = ColorTranslator.FromHtml("#F6F8FB");
    public static readonly Color CardBackground = ColorTranslator.FromHtml("#FFFFFF");
    public static readonly Color CardBorder = ColorTranslator.FromHtml("#E6ECF5");
    public static readonly Color HeaderBackground = ColorTranslator.FromHtml("#F6F8FB");
    public static readonly Color SidebarBackground = ColorTranslator.FromHtml("#FFFFFF");
    public static readonly Color SubtleSurface = ColorTranslator.FromHtml("#F8FAFC");

    // Tipografi Renkleri
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#0F172A");
    public static readonly Color TextSecondary = ColorTranslator.FromHtml("#64748B");
    public static readonly Color TextMuted = ColorTranslator.FromHtml("#94A3B8");

    // Anlamsal Renkler (Gelir #16A34A, Gider #DC2626, Vurgu #4F46E5)
    public static readonly Color PrimaryIndigo = ColorTranslator.FromHtml("#4F46E5");
    public static readonly Color PrimaryBlue = ColorTranslator.FromHtml("#4F46E5");
    public static readonly Color PrimarySoftBg = ColorTranslator.FromHtml("#EEF2FF");

    public static readonly Color IncomeGreen = ColorTranslator.FromHtml("#16A34A");
    public static readonly Color IncomeChartBar = ColorTranslator.FromHtml("#22C55E");
    public static readonly Color IncomeSoftBg = ColorTranslator.FromHtml("#DCFCE7");
    public static readonly Color IncomeDarkText = ColorTranslator.FromHtml("#16A34A");

    public static readonly Color ExpenseRed = ColorTranslator.FromHtml("#DC2626");
    public static readonly Color ExpenseSoftBg = ColorTranslator.FromHtml("#FEE2E2");
    public static readonly Color ExpenseDarkText = ColorTranslator.FromHtml("#DC2626");

    public static readonly Color TransferBlue = ColorTranslator.FromHtml("#2563EB");
    public static readonly Color TransferSoftBg = ColorTranslator.FromHtml("#DBEAFE");
    public static readonly Color TransferDarkText = ColorTranslator.FromHtml("#2563EB");

    public static readonly Color WarningAmber = ColorTranslator.FromHtml("#F59E0B");
    public static readonly Color WarningSoftBg = ColorTranslator.FromHtml("#FEF3C7");
    public static readonly Color WarningDarkText = ColorTranslator.FromHtml("#B45309");

    // Segoe UI Tutarlı Tipografi Sistemi
    public const string PrimaryFontFamily = "Segoe UI";

    public static readonly Font FontPageTitle = new(PrimaryFontFamily, 17F, FontStyle.Bold);
    public static readonly Font FontSectionTitle = new(PrimaryFontFamily, 11.5F, FontStyle.Bold);
    public static readonly Font FontCardValue = new(PrimaryFontFamily, 18F, FontStyle.Bold);
    public static readonly Font FontCardLabel = new(PrimaryFontFamily, 8.75F, FontStyle.Bold);
    public static readonly Font FontSubtitle = new(PrimaryFontFamily, 9.25F, FontStyle.Regular);
    public static readonly Font FontRegular = new(PrimaryFontFamily, 9.5F, FontStyle.Regular);
    public static readonly Font FontBold = new(PrimaryFontFamily, 9.5F, FontStyle.Bold);

    public static PanelControl CreateCard(Padding? padding = null)
    {
        var panel = new PanelControl
        {
            BorderStyle = BorderStyles.Simple,
            Padding = padding ?? new Padding(18)
        };
        panel.LookAndFeel.UseDefaultLookAndFeel = false;
        panel.LookAndFeel.Style = LookAndFeelStyle.Flat;
        panel.Appearance.BackColor = CardBackground;
        panel.Appearance.BorderColor = CardBorder;
        panel.Appearance.Options.UseBackColor = true;
        panel.Appearance.Options.UseBorderColor = true;
        return panel;
    }

    public static HtmlContentControl CreateHtmlPanel(string css, EventHandler<DxHtmlElementMouseEventArgs>? onElementClick = null)
    {
        var html = new HtmlContentControl
        {
            Dock = DockStyle.Fill,
            BackColor = CanvasBackground
        };
        html.Appearance.BackColor = CanvasBackground;
        html.Appearance.Options.UseBackColor = true;
        html.HtmlTemplate.Styles = css;
        if (onElementClick is not null)
        {
            html.ElementMouseClick += (_, e) => onElementClick(html, e);
        }
        return html;
    }

    public static string? FindClickedId(DxHtmlElementMouseEventArgs e)
    {
        var id = !string.IsNullOrEmpty(e.ElementId) ? e.ElementId : e.Element?.Id;
        if (!string.IsNullOrEmpty(id))
        {
            e.CancelBubble = true;
            return id;
        }
        return null;
    }

    public static string HtmlEncode(string? text)
    {
        var decoded = WebUtility.HtmlDecode(text ?? string.Empty);
        // DevExpress HtmlContentControl "&amp;" dizisini ham metin gibi gösterebildiği için
        // "&" karakterini koruyup yalnızca etiket karakterlerini güvenli hale getiriyoruz.
        return decoded
            .Replace("<", "‹")
            .Replace(">", "›");
    }

    public static SimpleButton CreateActionButton(
        string text,
        Color backColor,
        int width = 144,
        int height = 36,
        SvgImage? svgIcon = null)
    {
        var btn = new SimpleButton
        {
            Text = text,
            Size = new Size(width, height),
            Cursor = Cursors.Hand
        };
        btn.Appearance.BackColor = backColor;
        btn.Appearance.ForeColor = Color.White;
        btn.Appearance.BorderColor = backColor;
        btn.Appearance.Font = FontBold;
        btn.Appearance.Options.UseBackColor = true;
        btn.Appearance.Options.UseForeColor = true;
        btn.Appearance.Options.UseBorderColor = true;
        btn.Appearance.Options.UseFont = true;

        if (svgIcon is not null)
        {
            btn.ImageOptions.SvgImage = svgIcon;
            btn.ImageOptions.SvgImageSize = new Size(15, 15);
            btn.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
            btn.ImageOptions.ImageToTextIndent = 6;
        }
        return btn;
    }

    public static SimpleButton CreateOutlineButton(
        string text,
        int width = 120,
        int height = 36,
        SvgImage? svgIcon = null)
    {
        var btn = new SimpleButton
        {
            Text = text,
            Size = new Size(width, height),
            Cursor = Cursors.Hand
        };
        btn.Appearance.BackColor = CardBackground;
        btn.Appearance.BorderColor = CardBorder;
        btn.Appearance.Font = FontBold;
        btn.Appearance.ForeColor = TextPrimary;
        btn.Appearance.Options.UseBackColor = true;
        btn.Appearance.Options.UseBorderColor = true;
        btn.Appearance.Options.UseFont = true;
        btn.Appearance.Options.UseForeColor = true;

        if (svgIcon is not null)
        {
            btn.ImageOptions.SvgImage = svgIcon;
            btn.ImageOptions.SvgImageSize = new Size(15, 15);
            btn.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
            btn.ImageOptions.ImageToTextIndent = 6;
        }
        return btn;
    }

    public static void StyleGridView(
        GridView view,
        bool showGroupPanel = false,
        bool showFindPanel = false,
        bool showAutoFilter = false,
        bool showFooter = false,
        bool columnAutoWidth = true)
    {
        view.BeginUpdate();
        try
        {
            view.BorderStyle = BorderStyles.NoBorder;
            view.OptionsBehavior.Editable = false;
            view.OptionsBehavior.ReadOnly = true;
            view.OptionsSelection.EnableAppearanceFocusedCell = false;
            view.FocusRectStyle = DrawFocusRectStyle.RowFullFocus;

            view.OptionsView.ColumnAutoWidth = columnAutoWidth;
            view.OptionsView.ShowIndicator = false;
            view.OptionsView.ShowGroupPanel = showGroupPanel;
            view.OptionsView.ShowAutoFilterRow = showAutoFilter;
            view.OptionsView.ShowFooter = showFooter;
            view.OptionsView.EnableAppearanceEvenRow = false;
            view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
            view.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
            view.OptionsView.RowAutoHeight = false;

            view.RowHeight = 42;
            view.ColumnPanelRowHeight = 40;
            view.FooterPanelHeight = 42;
            view.GroupRowHeight = 38;

            if (showGroupPanel)
                view.GroupPanelText = "Gruplamak istediğiniz sütunu buraya sürükleyin";

            if (showFindPanel)
            {
                view.OptionsFind.AlwaysVisible = true;
                view.OptionsFind.FindNullPrompt = "Açıklama, mekan veya kurum ara...";
                view.OptionsFind.ShowClearButton = true;
            }

            view.Appearance.Empty.BackColor = CardBackground;
            view.Appearance.Empty.Options.UseBackColor = true;

            view.Appearance.HeaderPanel.BackColor = SubtleSurface;
            view.Appearance.HeaderPanel.Font = FontBold;
            view.Appearance.HeaderPanel.ForeColor = TextSecondary;
            view.Appearance.HeaderPanel.Options.UseBackColor = true;
            view.Appearance.HeaderPanel.Options.UseFont = true;
            view.Appearance.HeaderPanel.Options.UseForeColor = true;

            view.Appearance.GroupPanel.BackColor = SubtleSurface;
            view.Appearance.GroupPanel.ForeColor = TextSecondary;
            view.Appearance.GroupPanel.Options.UseBackColor = true;
            view.Appearance.GroupPanel.Options.UseForeColor = true;

            view.Appearance.Row.BackColor = CardBackground;
            view.Appearance.Row.Font = FontRegular;
            view.Appearance.Row.ForeColor = TextPrimary;
            view.Appearance.Row.Options.UseBackColor = true;
            view.Appearance.Row.Options.UseFont = true;
            view.Appearance.Row.Options.UseForeColor = true;

            view.Appearance.FocusedRow.BackColor = PrimarySoftBg;
            view.Appearance.FocusedRow.ForeColor = TextPrimary;
            view.Appearance.FocusedRow.Options.UseBackColor = true;
            view.Appearance.FocusedRow.Options.UseForeColor = true;

            view.Appearance.HorzLine.BackColor = CardBorder;
            view.Appearance.HorzLine.Options.UseBackColor = true;

            view.Appearance.FooterPanel.BackColor = SubtleSurface;
            view.Appearance.FooterPanel.Font = FontBold;
            view.Appearance.FooterPanel.ForeColor = TextPrimary;
            view.Appearance.FooterPanel.Options.UseBackColor = true;
            view.Appearance.FooterPanel.Options.UseFont = true;
            view.Appearance.FooterPanel.Options.UseForeColor = true;
        }
        finally
        {
            view.EndUpdate();
        }
    }

    public static Color ParseColorOrDefault(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;
        try { return ColorTranslator.FromHtml(hex); }
        catch { return fallback; }
    }

    public static string GetAccountTypeDisplay(AccountType type) => type switch
    {
        AccountType.Cash => "Nakit • Cüzdan",
        AccountType.BankAccount => "Vadesiz Hesap",
        AccountType.CreditCard => "Kredi Kartı",
        AccountType.Savings => "Birikim • Yatırım",
        _ => type.ToString()
    };

    public static string GetBudgetAlertDisplay(BudgetAlertLevel level) => level switch
    {
        BudgetAlertLevel.Normal => "Normal",
        BudgetAlertLevel.ApproachingLimit => "Sınırda",
        BudgetAlertLevel.LimitReached => "Sınırda",
        BudgetAlertLevel.Exceeded => "Aşım!",
        _ => level.ToString()
    };

    public static void ShowError(IWin32Window? owner, string message, string title = "İş Kuralı / Giriş Uyarısı")
    {
        XtraMessageBox.Show(owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    public static void ShowInfo(IWin32Window? owner, string message, string title = "Bilgi")
    {
        XtraMessageBox.Show(owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public static bool Confirm(IWin32Window? owner, string question, string title = "İşlem Onayı")
    {
        return XtraMessageBox.Show(owner, question, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question)
               == DialogResult.Yes;
    }
}
