using System.Globalization;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Theme;
using KisiselFinans.UI.Views;

namespace KisiselFinans.UI;

/// <summary>
/// WXI Açık Tema Ana Kabuk (MainForm):
/// - Sol tarafta #FFFFFF zeminli sade marka başlığı ("Kişisel Finans") ve 6 modüllü AccordionControl menü.
/// - Sağ tarafta önbellekli (cached) NavigationFrame ile anlık sayfa geçişleri (UserControl yeniden oluşturulmaz).
/// - Bütçe sınırına yaklaşım ve aşım bildirimleri için DevExpress AlertControl.
/// </summary>
public partial class MainForm : XtraForm
{
    private const int SidebarWidth = 246;

    private AccordionControl _accordion = null!;
    private AccordionControlElement _itemDashboard = null!;
    private AccordionControlElement _itemTransactions = null!;
    private AccordionControlElement _itemAccounts = null!;
    private AccordionControlElement _itemSubscriptions = null!;
    private AccordionControlElement _itemBudgets = null!;
    private AccordionControlElement _itemAnalytics = null!;
    private AccordionControlElement _itemAiAssistant = null!;

    private HtmlContentControl _footerStatusHtml = null!;
    private NavigationFrame _navigationFrame = null!;
    private AlertControl _alertControl = null!;

    private readonly Dictionary<AccordionControlElement, (NavigationPage Page, IModuleView View)> _routes = new();
    private readonly HashSet<IModuleView> _dirtyViews = new();
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private readonly AppUser? _currentUser;
    private IModuleView? _activeView;
    private bool _initialLoadCompleted;

    public bool LogoutRequested { get; private set; }

    public MainForm(AppUser? currentUser = null)
    {
        _currentUser = currentUser;
        InitializeComponent();
        BuildShellUi();
        Shown += async (_, _) => await InitializeFirstLoadAsync();
    }

    private void BuildShellUi()
    {
        SuspendLayout();

        Text = "Kişisel Finans ve Bütçe Takip Sistemi";
        ClientSize = new Size(1460, 900);
        MinimumSize = new Size(1220, 750);
        StartPosition = FormStartPosition.CenterScreen;
        Appearance.BackColor = UiTheme.CanvasBackground;
        Appearance.Options.UseBackColor = true;

        // 1. Bütçe Uyarıları için DevExpress AlertControl (tekil, üst üste yığılmaz)
        _alertControl = new AlertControl(components)
        {
            AutoFormDelay = 4500,
            FormMaxCount = 1,
            AutoHeight = true,
            FormLocation = AlertFormLocation.BottomRight,
            FormShowingEffect = AlertFormShowingEffect.SlideVertical,
            AllowHotTrack = false
        };
        _alertControl.AppearanceCaption.Font = UiTheme.FontBold;
        _alertControl.AppearanceText.Font = UiTheme.FontRegular;

        // 2. Sol Açık Renk (#FFFFFF) Kenar Çubuğu
        var sidebarPanel = new PanelControl
        {
            Dock = DockStyle.Left,
            Width = SidebarWidth,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(10, 12, 10, 12)
        };
        sidebarPanel.LookAndFeel.UseDefaultLookAndFeel = false;
        sidebarPanel.LookAndFeel.Style = LookAndFeelStyle.Flat;
        sidebarPanel.Appearance.BackColor = UiTheme.SidebarBackground;
        sidebarPanel.Appearance.Options.UseBackColor = true;

        // Sade Marka Alanı ("ParaKöşem" veya sahte kullanıcı adı kullanılmaz)
        var brandHtml = UiTheme.CreateHtmlPanel(BrandCss);
        brandHtml.Dock = DockStyle.Top;
        brandHtml.Height = 68;
        brandHtml.BackColor = UiTheme.SidebarBackground;
        brandHtml.Appearance.BackColor = UiTheme.SidebarBackground;
        brandHtml.HtmlTemplate.Template =
            """
            <div class="brand-box">
                <div class="logo-sq">₺</div>
                <div class="brand-txt">
                    <div class="b-title">Kişisel Finans</div>
                    <div class="b-sub">Bütçe & Varlık Yönetimi</div>
                </div>
            </div>
            """;

        // Alt Kullanıcı & Çıkış Kartı
        _footerStatusHtml = UiTheme.CreateHtmlPanel(FooterCss, OnFooterHtmlClick);
        _footerStatusHtml.Dock = DockStyle.Bottom;
        _footerStatusHtml.Height = 76;
        _footerStatusHtml.BackColor = UiTheme.SidebarBackground;
        _footerStatusHtml.Appearance.BackColor = UiTheme.SidebarBackground;
        RenderSidebarFooter();

        // Sol AccordionControl Menü (6 Ana Modül)
        _accordion = new AccordionControl
        {
            Dock = DockStyle.Fill,
            ViewType = AccordionControlViewType.Standard,
            ScrollBarMode = ScrollBarMode.Touch,
            AllowItemSelection = true,
            ExpandElementMode = ExpandElementMode.Multiple,
            AnimationType = AnimationType.None,
            ShowFilterControl = ShowFilterControl.Never
        };
        _accordion.LookAndFeel.UseDefaultLookAndFeel = false;
        _accordion.LookAndFeel.SetSkinStyle(SkinStyle.WXI, SkinSvgPalette.WXI.Default);
        _accordion.Appearance.AccordionControl.BackColor = UiTheme.SidebarBackground;
        _accordion.Appearance.AccordionControl.Options.UseBackColor = true;

        _accordion.Appearance.Item.Normal.Font = UiTheme.FontRegular;
        _accordion.Appearance.Item.Normal.ForeColor = UiTheme.TextSecondary;
        _accordion.Appearance.Item.Normal.Options.UseFont = true;
        _accordion.Appearance.Item.Normal.Options.UseForeColor = true;

        _accordion.Appearance.Item.Hovered.Font = UiTheme.FontBold;
        _accordion.Appearance.Item.Hovered.ForeColor = UiTheme.TextPrimary;
        _accordion.Appearance.Item.Hovered.Options.UseFont = true;
        _accordion.Appearance.Item.Hovered.Options.UseForeColor = true;

        _accordion.Appearance.Item.Pressed.Font = UiTheme.FontBold;
        _accordion.Appearance.Item.Pressed.ForeColor = UiTheme.PrimaryIndigo;
        _accordion.Appearance.Item.Pressed.BackColor = UiTheme.PrimarySoftBg;
        _accordion.Appearance.Item.Pressed.Options.UseFont = true;
        _accordion.Appearance.Item.Pressed.Options.UseForeColor = true;
        _accordion.Appearance.Item.Pressed.Options.UseBackColor = true;

        _accordion.Appearance.Group.Normal.Font = UiTheme.FontCardLabel;
        _accordion.Appearance.Group.Normal.ForeColor = UiTheme.TextMuted;
        _accordion.Appearance.Group.Normal.Options.UseFont = true;
        _accordion.Appearance.Group.Normal.Options.UseForeColor = true;

        var grpMenu = new AccordionControlElement
        {
            Text = "MENÜ",
            Style = ElementStyle.Group,
            Expanded = true
        };

        _itemDashboard = CreateMenuItem("Genel Durum", SvgIcons.Dashboard("#4F46E5"));
        _itemTransactions = CreateMenuItem("İşlemler", SvgIcons.Transactions("#16A34A"));
        _itemAccounts = CreateMenuItem("Hesaplar ve Virman", SvgIcons.Wallet("#2563EB"));
        _itemSubscriptions = CreateMenuItem("Abonelikler ve Ödemeler", SvgIcons.Subscriptions("#7C3AED"));
        _itemBudgets = CreateMenuItem("Bütçe ve Birikim", SvgIcons.BudgetBag("#D97706"));
        _itemAnalytics = CreateMenuItem("Analizler ve Raporlar", SvgIcons.Analytics("#0284C7"));
        _itemAiAssistant = CreateMenuItem("Finans Asistanı", SvgIcons.Sparkle("#4F46E5"));

        grpMenu.Elements.AddRange(new[]
        {
            _itemDashboard,
            _itemTransactions,
            _itemAccounts,
            _itemSubscriptions,
            _itemBudgets,
            _itemAnalytics,
            _itemAiAssistant
        });
        _accordion.Elements.Add(grpMenu);

        sidebarPanel.Controls.Add(_accordion);
        sidebarPanel.Controls.Add(_footerStatusHtml);
        sidebarPanel.Controls.Add(brandHtml);

        var sidebarBorder = new PanelControl
        {
            Dock = DockStyle.Left,
            Width = 1,
            BorderStyle = BorderStyles.NoBorder
        };
        sidebarBorder.LookAndFeel.UseDefaultLookAndFeel = false;
        sidebarBorder.LookAndFeel.Style = LookAndFeelStyle.Flat;
        sidebarBorder.Appearance.BackColor = UiTheme.CardBorder;
        sidebarBorder.Appearance.Options.UseBackColor = true;

        // 3. Sağ Önbellekli NavigationFrame
        _navigationFrame = new NavigationFrame
        {
            Dock = DockStyle.Fill,
            AllowTransitionAnimation = DefaultBoolean.False
        };
        _navigationFrame.Appearance.BackColor = UiTheme.CanvasBackground;
        _navigationFrame.Appearance.Options.UseBackColor = true;

        // 4. Tüm Modül UserControl Örneklerini Tek Seferlik Önbelleğe Al
        var dashboardView = new DashboardView(
            navigateToSubscriptions: () => _accordion.SelectedElement = _itemSubscriptions,
            navigateToBudgets: () => _accordion.SelectedElement = _itemBudgets,
            showBudgetAlert: ShowBudgetAlert,
            notifyDataMutated: NotifyDataMutatedByActiveView);

        var transactionsView = new TransactionsView(ShowBudgetAlert, NotifyDataMutatedByActiveView);
        var accountsView = new AccountsView(NotifyDataMutatedByActiveView);
        var subscriptionsView = new SubscriptionsView(ShowBudgetAlert, NotifyDataMutatedByActiveView);
        var budgetsView = new BudgetsView(ShowBudgetAlert, NotifyDataMutatedByActiveView);
        var analyticsView = new AnalyticsReportView();
        var aiAssistantView = new AiAssistantView();

        RegisterModule(_itemDashboard, dashboardView);
        RegisterModule(_itemTransactions, transactionsView);
        RegisterModule(_itemAccounts, accountsView);
        RegisterModule(_itemSubscriptions, subscriptionsView);
        RegisterModule(_itemBudgets, budgetsView);
        RegisterModule(_itemAnalytics, analyticsView);
        RegisterModule(_itemAiAssistant, aiAssistantView);

        _accordion.SelectedElementChanged += async (_, e) =>
        {
            if (!_initialLoadCompleted)
                return;

            if (e.Element is not null && _routes.TryGetValue(e.Element, out var route))
            {
                await NavigateToAsync(route.Page, route.View);
            }
        };

        Controls.Clear();
        Controls.Add(_navigationFrame);
        Controls.Add(sidebarBorder);
        Controls.Add(sidebarPanel);

        _accordion.SelectedElement = _itemDashboard;
        _activeView = dashboardView;
        _navigationFrame.SelectedPage = _routes[_itemDashboard].Page;

        ResumeLayout(false);
    }

    private static AccordionControlElement CreateMenuItem(string caption, DevExpress.Utils.Svg.SvgImage icon)
    {
        var item = new AccordionControlElement
        {
            Text = $"  {caption}",
            Style = ElementStyle.Item,
            Height = 42
        };
        item.ImageOptions.SvgImage = icon;
        item.ImageOptions.SvgImageSize = new Size(19, 19);
        return item;
    }

    private void RegisterModule(AccordionControlElement element, XtraUserControl viewControl)
    {
        var module = (IModuleView)viewControl;
        viewControl.Dock = DockStyle.Fill;

        var page = new NavigationPage { Caption = module.ModuleTitle };
        page.Appearance.BackColor = UiTheme.CanvasBackground;
        page.Appearance.Options.UseBackColor = true;
        page.Controls.Add(viewControl);

        _navigationFrame.Pages.Add(page);
        _routes[element] = (page, module);
        _dirtyViews.Add(module);
    }

    private void RenderSidebarFooter()
    {
        var userName = _currentUser?.FullName ?? "Kullanıcı";
        var userHandle = _currentUser is not null ? $"@{_currentUser.Username}" : "PostgreSQL • NtpProje";
        _footerStatusHtml.HtmlTemplate.Template =
            $"""
            <div class="foot-card">
                <div class="f-top">
                    <div class="f-info">
                        <div class="f-db">{UiTheme.HtmlEncode(userName)}</div>
                        <div class="f-sub">{UiTheme.HtmlEncode(userHandle)}</div>
                    </div>
                    <div id="btn_logout" class="logout-btn">Çıkış</div>
                </div>
            </div>
            """;
    }

    private void OnFooterHtmlClick(object? sender, DxHtmlElementMouseEventArgs e)
    {
        if (UiTheme.FindClickedId(e) == "btn_logout")
        {
            if (UiTheme.Confirm(this, "Oturumu kapatıp giriş ekranına dönmek istiyor musunuz?", "Çıkış Yap"))
            {
                LogoutRequested = true;
                Close();
            }
        }
    }

    private void NotifyDataMutatedByActiveView()
    {
        foreach (var entry in _routes.Values)
        {
            if (!ReferenceEquals(entry.View, _activeView))
            {
                _dirtyViews.Add(entry.View);
            }
        }
    }

    private async Task NavigateToAsync(NavigationPage page, IModuleView view)
    {
        _activeView = view;
        _navigationFrame.SelectedPage = page;
        await RefreshViewIfNeededAsync(view, force: false);
    }

    private async Task RefreshViewIfNeededAsync(IModuleView view, bool force)
    {
        if (!force && !_dirtyViews.Contains(view))
            return;

        if (!await _refreshGate.WaitAsync(0))
            return;

        try
        {
            await view.RefreshDataAsync();
            _dirtyViews.Remove(view);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task InitializeFirstLoadAsync()
    {
        _initialLoadCompleted = true;

        if (_activeView is not null)
        {
            await RefreshViewIfNeededAsync(_activeView, force: true);
        }
    }

    public void ShowBudgetAlert(BudgetStatusSummary status)
    {
        if (!status.HasWarning)
            return;

        var caption = status.AlertLevel switch
        {
            BudgetAlertLevel.Exceeded => $"Bütçe Aşıldı — {status.CategoryName}",
            BudgetAlertLevel.LimitReached => $"Bütçe Sınırına Ulaşıldı — {status.CategoryName}",
            _ => $"Bütçe Sınırına Yaklaşıldı — {status.CategoryName}"
        };

        _alertControl.Show(this, caption, status.AlertMessage);
    }

    private const string BrandCss = """
        .brand-box {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 11px;
            padding: 6px 8px;
        }
        .logo-sq {
            width: 38px;
            height: 38px;
            border-radius: 11px;
            background-color: #4F46E5;
            color: #FFFFFF;
            font-size: 14pt;
            font-weight: bold;
            text-align: center;
            padding-top: 6px;
        }
        .brand-txt { display: flex; flex-direction: column; }
        .b-title { font-size: 11.5pt; font-weight: bold; color: #0F172A; }
        .b-sub { font-size: 8pt; color: #64748B; }
        """;

    private const string FooterCss = """
        .foot-card {
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 10px;
            padding: 9px 11px;
        }
        .f-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            gap: 8px;
        }
        .f-info { flex: 1 1 0; min-width: 0; overflow: hidden; }
        .f-db {
            font-size: 8.8pt;
            font-weight: bold;
            color: #0F172A;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .f-sub {
            font-size: 7.8pt;
            color: #64748B;
            margin-top: 2px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .logout-btn {
            background-color: #FEE2E2;
            color: #DC2626;
            font-size: 8pt;
            font-weight: bold;
            padding: 4px 9px;
            border-radius: 7px;
            cursor: pointer;
            flex-shrink: 0;
        }
        .logout-btn:hover { background-color: #FECACA; }
        """;
}
