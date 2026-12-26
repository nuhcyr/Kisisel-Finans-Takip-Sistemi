using System.Globalization;
using System.Text;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Controls;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Services;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 1. Genel Durum (Dashboard) Ekranı (genel durum.jpeg birebir eşleşmesi):
/// - Üstte başlık/alt başlık + "+ Gelir Ekle", "- Gider Ekle" ve Bütçe Uyarı zili.
/// - Sol ana alanda:
///   * Üst kart: Net Varlık & Durum (sol: toplam net varlık, % değişim, gelen/giden; sağ: Varlık Kırılımı 3 kutu + Aylık Tasarruf)
///     ve altında tam genişlik yumuşak SplineArea ChartControl.
///   * Alt yan yana 2 kart: Aktif Abonelikler & Düzenli Ödemeler (2 sütun kart) ve Birikim Kumbaraları & Hedefler (2 sütun ilerleme kartı).
/// - Sağ sabit panelde: Hızlı İşlem Ekle (QuickTransactionPanel).
/// </summary>
public sealed class DashboardView : XtraUserControl, IModuleView
{
    private readonly Action _navigateToSubscriptions;
    private readonly Action _navigateToBudgets;
    private readonly Action<BudgetStatusSummary> _showBudgetAlert;
    private readonly Action _notifyDataMutated;

    private SimpleButton _btnAlertBell = null!;
    private HtmlContentControl _heroHeaderHtml = null!;
    private ChartControl _netWorthChart = null!;
    private Series _seriesNetWorth = null!;
    private HtmlContentControl _subscriptionsHtml = null!;
    private HtmlContentControl _goalsHtml = null!;
    private QuickTransactionPanel _quickPanel = null!;

    private List<BudgetStatusSummary> _latestAlerts = new();
    private readonly HashSet<string> _readAlertKeys = new(StringComparer.Ordinal);
    private List<SavingsGoal> _latestGoals = new();

    public string ModuleTitle => "Genel Durum";
    public string ModuleSubtitle => "Varlıklarınızın, bütçenizin ve ödemelerinizin anlık özeti";

    public DashboardView(
        Action navigateToSubscriptions,
        Action navigateToBudgets,
        Action<BudgetStatusSummary> showBudgetAlert,
        Action notifyDataMutated)
    {
        _navigateToSubscriptions = navigateToSubscriptions;
        _navigateToBudgets = navigateToBudgets;
        _showBudgetAlert = showBudgetAlert;
        _notifyDataMutated = notifyDataMutated;

        BuildUi();
    }

    private void BuildUi()
    {
        SuspendLayout();

        BackColor = UiTheme.CanvasBackground;
        Padding = new Padding(22, 14, 22, 18);

        var rootTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        rootTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        rootTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 58F));
        rootTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        rootTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        // Üst Bar
        var headerBar = BuildTopHeaderBar();
        rootTable.Controls.Add(headerBar);
        rootTable.SetCell(headerBar, 0, 0);

        // Gövde: Sol Ana Alan + Sağ Hızlı İşlem Paneli (344px)
        var bodySplit = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        bodySplit.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        bodySplit.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 16F));
        bodySplit.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 344F));
        bodySplit.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var leftMain = BuildLeftMainArea();
        _quickPanel = new QuickTransactionPanel(OnQuickTransactionSavedAsync)
        {
            Dock = DockStyle.Fill
        };

        bodySplit.Controls.Add(leftMain);
        bodySplit.SetCell(leftMain, 0, 0);
        bodySplit.Controls.Add(_quickPanel);
        bodySplit.SetCell(_quickPanel, 0, 2);

        rootTable.Controls.Add(bodySplit);
        rootTable.SetCell(bodySplit, 2, 0);

        Controls.Add(rootTable);
        ResumeLayout(false);
    }

    private TablePanel BuildTopHeaderBar()
    {
        var bar = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        bar.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        bar.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 0F));
        bar.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 32F));
        bar.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 24F));

        var lblTitle = new LabelControl
        {
            Text = ModuleTitle,
            Font = UiTheme.FontPageTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        var lblSub = new LabelControl
        {
            Text = ModuleSubtitle,
            Font = UiTheme.FontSubtitle,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };

        var actions = new StackPanel
        {
            LayoutDirection = StackPanelLayoutDirection.LeftToRight,
            AutoSize = true,
            BackColor = UiTheme.CanvasBackground,
            Dock = DockStyle.Fill
        };

        var btnAddIncome = UiTheme.CreateActionButton("+ Gelir Ekle", UiTheme.IncomeGreen, 132, 36);
        btnAddIncome.Margin = new Padding(0, 8, 10, 0);
        btnAddIncome.Click += async (_, _) => await OpenTransactionDialogAsync(TransactionType.Income);

        var btnAddExpense = UiTheme.CreateActionButton("- Gider Ekle", UiTheme.ExpenseRed, 132, 36);
        btnAddExpense.Margin = new Padding(0, 8, 10, 0);
        btnAddExpense.Click += async (_, _) => await OpenTransactionDialogAsync(TransactionType.Expense);

        _btnAlertBell = UiTheme.CreateOutlineButton("Uyarılar (0)", 118, 36, SvgIcons.Bell("#4F46E5"));
        _btnAlertBell.Margin = new Padding(0, 8, 0, 0);
        _btnAlertBell.Click += (_, _) => ShowAllActiveAlerts();

        actions.Controls.AddRange(new Control[] { btnAddIncome, btnAddExpense, _btnAlertBell });

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(actions);
        bar.SetCell(actions, 0, 1);
        bar.SetRowSpan(actions, 2);

        return bar;
    }

    private TablePanel BuildLeftMainArea()
    {
        var leftGrid = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        leftGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        leftGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 56F));
        leftGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 16F));
        leftGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 44F));

        // 1. Üst Kart: Net Varlık & Durum + Tam Genişlik SplineArea Grafik
        var heroCard = UiTheme.CreateCard(new Padding(18, 14, 18, 12));
        heroCard.Dock = DockStyle.Fill;

        var heroTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        heroTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        heroTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 132F));
        heroTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _heroHeaderHtml = UiTheme.CreateHtmlPanel(HeroCss);
        _heroHeaderHtml.BackColor = UiTheme.CardBackground;
        _heroHeaderHtml.Appearance.BackColor = UiTheme.CardBackground;

        _netWorthChart = BuildSplineAreaChart();

        heroTable.Controls.Add(_heroHeaderHtml);
        heroTable.SetCell(_heroHeaderHtml, 0, 0);
        heroTable.Controls.Add(_netWorthChart);
        heroTable.SetCell(_netWorthChart, 1, 0);
        heroCard.Controls.Add(heroTable);

        // 2. Alt Yan Yana 2 Kart: Aktif Abonelikler & Birikim Kumbaraları
        var bottomRow = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        bottomRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 50F));
        bottomRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 16F));
        bottomRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 50F));
        bottomRow.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var subsCard = UiTheme.CreateCard(new Padding(16, 14, 16, 14));
        subsCard.Dock = DockStyle.Fill;
        _subscriptionsHtml = UiTheme.CreateHtmlPanel(BottomCardsCss, OnSubscriptionsHtmlClick);
        _subscriptionsHtml.BackColor = UiTheme.CardBackground;
        _subscriptionsHtml.Appearance.BackColor = UiTheme.CardBackground;
        subsCard.Controls.Add(_subscriptionsHtml);

        var goalsCard = UiTheme.CreateCard(new Padding(16, 14, 16, 14));
        goalsCard.Dock = DockStyle.Fill;
        _goalsHtml = UiTheme.CreateHtmlPanel(BottomCardsCss, OnGoalsHtmlClick);
        _goalsHtml.BackColor = UiTheme.CardBackground;
        _goalsHtml.Appearance.BackColor = UiTheme.CardBackground;
        goalsCard.Controls.Add(_goalsHtml);

        bottomRow.Controls.Add(subsCard);
        bottomRow.SetCell(subsCard, 0, 0);
        bottomRow.Controls.Add(goalsCard);
        bottomRow.SetCell(goalsCard, 0, 2);

        leftGrid.Controls.Add(heroCard);
        leftGrid.SetCell(heroCard, 0, 0);
        leftGrid.Controls.Add(bottomRow);
        leftGrid.SetCell(bottomRow, 2, 0);

        return leftGrid;
    }

    private ChartControl BuildSplineAreaChart()
    {
        var chart = new ChartControl
        {
            Dock = DockStyle.Fill,
            BorderOptions = { Visibility = DefaultBoolean.False },
            BackColor = UiTheme.CardBackground
        };
        chart.Legend.Visibility = DefaultBoolean.False;
        chart.Padding.All = 0;

        _seriesNetWorth = new Series("Net Varlık", ViewType.SplineArea)
        {
            ArgumentScaleType = ScaleType.Qualitative,
            LabelsVisibility = DefaultBoolean.False
        };

        var view = (SplineAreaSeriesView)_seriesNetWorth.View;
        view.Color = Color.FromArgb(42, 79, 70, 229);
        view.Transparency = 195;
        view.Border.Visibility = DefaultBoolean.True;
        view.Border.Color = UiTheme.PrimaryIndigo;
        view.Border.Thickness = 3;
        view.MarkerVisibility = DefaultBoolean.True;
        view.LineTensionPercent = 75;
        if (view.MarkerOptions is not null)
        {
            view.MarkerOptions.Kind = MarkerKind.Circle;
            view.MarkerOptions.Size = 7;
        }

        chart.Series.Add(_seriesNetWorth);

        if (chart.Diagram is XYDiagram diagram)
        {
            diagram.DefaultPane.BackColor = UiTheme.CardBackground;
            diagram.DefaultPane.BorderVisible = false;
            diagram.Margins.All = 4;

            diagram.AxisX.GridLines.Visible = false;
            diagram.AxisX.Tickmarks.MinorVisible = false;
            diagram.AxisX.Label.Font = new Font(UiTheme.PrimaryFontFamily, 8.5F, FontStyle.Regular);
            diagram.AxisX.Label.TextColor = UiTheme.TextSecondary;
            diagram.AxisX.Color = UiTheme.CardBorder;

            diagram.AxisY.WholeRange.AlwaysShowZeroLevel = false;
            diagram.AxisY.GridLines.Visible = true;
            diagram.AxisY.GridLines.Color = ColorTranslator.FromHtml("#EEF2F6");
            diagram.AxisY.Tickmarks.MinorVisible = false;
            diagram.AxisY.Label.Font = new Font(UiTheme.PrimaryFontFamily, 8.25F, FontStyle.Regular);
            diagram.AxisY.Label.TextColor = UiTheme.TextMuted;
            diagram.AxisY.Label.TextPattern = "₺{V:N0}";
            diagram.AxisY.Color = Color.Transparent;
        }

        return chart;
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            var payload = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                var summary = await scope.Dashboard.GetDashboardSummaryAsync().ConfigureAwait(false);
                var accounts = await scope.Accounts.GetAccountsAsync(onlyActive: true).ConfigureAwait(false);
                var expCats = await scope.Categories.GetCategoriesAsync(CategoryType.Expense, onlyActive: true).ConfigureAwait(false);
                var incCats = await scope.Categories.GetCategoriesAsync(CategoryType.Income, onlyActive: true).ConfigureAwait(false);
                var breakdown = await UiDataBridge.GetAssetBreakdownAsync().ConfigureAwait(false);
                var subCards = await UiDataBridge.GetSubscriptionCardsAsync().ConfigureAwait(false);
                return (summary, accounts, expCats, incCats, breakdown, subCards);
            });

            _latestAlerts = payload.summary.BudgetAlerts;
            _latestGoals = payload.summary.SavingsGoals;

            UpdateAlertBellText();

            RenderHeroHeader(payload.summary, payload.breakdown);
            BindSplineChart(payload.summary.NetWorthTrend);
            RenderSubscriptionsCard(payload.subCards);
            RenderGoalsCard(payload.summary.SavingsGoals);

            _quickPanel.BindLookupsAndRecent(
                payload.accounts,
                payload.expCats,
                payload.incCats,
                payload.summary.RecentTransactions);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Genel durum verileri yüklenirken hata oluştu:\n{ex.Message}");
        }
    }

    private void RenderHeroHeader(DashboardSummaryDto summary, AssetBreakdownDto breakdown)
    {
        bool posChange = summary.MonthlyChangePercentage >= 0;
        string pctCls = posChange ? "pill-inc" : "pill-exp";
        string pctArrow = posChange ? "↗ +" : "↘ ";
        decimal savingsAmt = summary.CurrentMonthNetFlow;
        decimal savingsRate = summary.CurrentMonthIncome > 0
            ? Math.Round((savingsAmt / summary.CurrentMonthIncome) * 100m, 0)
            : 0m;
        string savBadgeCls = savingsAmt >= 0 ? "sav-pos" : "sav-neg";

        _heroHeaderHtml.HtmlTemplate.Template =
            $"""
            <div class="hero-top">
                <div class="hero-left">
                    <div class="eyebrow">NET VARLIK & DURUM</div>
                    <div class="worth-row">
                        <div class="worth-val">₺{summary.TotalNetWorthTry:N2}</div>
                        <div class="{pctCls}">{pctArrow}{summary.MonthlyChangePercentage:N1}% bu ay</div>
                    </div>
                    <div class="flow-row">
                        <div class="flow-chip">
                            <span class="dot-g">●</span>
                            <span class="fl-lbl">Bu Ay Gelen:</span>
                            <span class="fl-inc">+₺{summary.CurrentMonthIncome:N2}</span>
                        </div>
                        <div class="flow-chip">
                            <span class="dot-r">●</span>
                            <span class="fl-lbl">Bu Ay Giden:</span>
                            <span class="fl-exp">-₺{summary.CurrentMonthExpense:N2}</span>
                        </div>
                    </div>
                </div>
                <div class="hero-right">
                    <div class="br-head">
                        <span class="eyebrow">VARLIK KIRILIMI ({summary.ActiveAccountCount} HESAP)</span>
                        <span class="{savBadgeCls}">Aylık Net: {(savingsAmt >= 0 ? "+" : "")}₺{savingsAmt:N0} (%{savingsRate:N0})</span>
                    </div>
                    <div class="br-boxes">
                        <div class="br-box">
                            <div class="br-lbl">Banka & Kart</div>
                            <div class="br-val">₺{breakdown.BankAccountsTotal:N0}</div>
                            <div class="br-sub">{breakdown.BankCount} aktif hesap</div>
                        </div>
                        <div class="br-box">
                            <div class="br-lbl">Nakit & Cüzdan</div>
                            <div class="br-val">₺{breakdown.CashTotal:N0}</div>
                            <div class="br-sub">{breakdown.CashCount} nakit kasa</div>
                        </div>
                        <div class="br-box">
                            <div class="br-lbl">Birikim & Döviz</div>
                            <div class="br-val">₺{breakdown.SavingsAndFxTotal:N0}</div>
                            <div class="br-sub">{UiTheme.HtmlEncode(summary.SecondaryCurrenciesSummary)}</div>
                        </div>
                    </div>
                </div>
            </div>
            """;
    }

    private void BindSplineChart(List<NetWorthTrendPoint> points)
    {
        _netWorthChart.BeginInit();
        try
        {
            _seriesNetWorth.Points.BeginUpdate();
            _seriesNetWorth.Points.Clear();
            foreach (var pt in points)
            {
                _seriesNetWorth.Points.Add(new SeriesPoint(pt.PeriodLabel, pt.BalanceValue));
            }
            _seriesNetWorth.Points.EndUpdate();
        }
        finally
        {
            _netWorthChart.EndInit();
        }
    }

    private void RenderSubscriptionsCard(List<SubscriptionCardDto> subs)
    {
        var activeSubs = subs.Where(s => s.IsActive).ToList();
        var monthlyTotal = activeSubs.Sum(s => s.MonthlyEquivalent);
        var tr = CultureInfo.GetCultureInfo("tr-TR");

        var sb = new StringBuilder();
        sb.Append(
            $"""
            <div class="card-head">
                <div>
                    <div class="c-title">Aktif Abonelikler & Düzenli Ödemeler</div>
                    <div class="c-sub">Toplam Aylık Yük: <b>₺{monthlyTotal:N2}</b></div>
                </div>
                <div id="nav_subs" class="link-pill">Tümünü Gör →</div>
            </div>
            <div class="scroll-area">
            """);

        var displayList = activeSubs;
        if (displayList.Count == 0)
        {
            sb.Append("""<div class="empty-msg">Aktif düzenli ödeme kaydı bulunmuyor.</div>""");
        }
        else
        {
            for (int i = 0; i < displayList.Count; i += 2)
            {
                sb.Append("""<div class="pair-row">""");
                sb.Append("""<div class="col-2">""");
                AppendSubMiniCard(sb, displayList[i], tr);
                sb.Append("</div>");
                sb.Append("""<div class="col-2">""");
                if (i + 1 < displayList.Count)
                    AppendSubMiniCard(sb, displayList[i + 1], tr);
                sb.Append("</div>");
                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
        _subscriptionsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private static void AppendSubMiniCard(StringBuilder sb, SubscriptionCardDto item, CultureInfo tr)
    {
        string initial = string.IsNullOrWhiteSpace(item.Title) ? "A" : item.Title.Trim()[..1].ToUpper(tr);
        string color = string.IsNullOrWhiteSpace(item.ColorHex) ? "#4F46E5" : item.ColorHex;
        sb.Append(
            $"""
            <div id="sub_card_{item.TransactionId}" class="mini-card">
                <div class="mini-top">
                    <div class="brand-badge" style="background-color:{color};">{UiTheme.HtmlEncode(initial)}</div>
                    <div class="mini-meta">
                        <div class="m-title">{UiTheme.HtmlEncode(item.Title)}</div>
                        <div class="m-sub">{UiTheme.HtmlEncode(item.CategoryName)}</div>
                    </div>
                </div>
                <div class="mini-foot">
                    <div class="m-price">₺{item.MonthlyEquivalent:N2}<span class="per">/Ay</span></div>
                    <div class="m-date"><span class="g-dot">●</span> {item.NextRenewalDate.ToString("dd MMM", tr)}</div>
                </div>
            </div>
            """);
    }

    private void RenderGoalsCard(List<SavingsGoal> goals)
    {
        var sb = new StringBuilder();
        sb.Append(
            """
            <div class="card-head">
                <div>
                    <div class="c-title">Birikim Kumbaraları & Hedefler</div>
                    <div class="c-sub">Kumbaraya tıklayarak hızlı birikim ekleyin</div>
                </div>
                <div id="add_goal" class="link-pill">+ Yeni Hedef</div>
            </div>
            <div class="scroll-area">
            """);

        var list = goals;
        if (list.Count == 0)
        {
            sb.Append("""<div class="empty-msg">Henüz birikim kumbarası tanımlanmadı.</div>""");
        }
        else
        {
            for (int i = 0; i < list.Count; i += 2)
            {
                sb.Append("""<div class="pair-row">""");
                sb.Append("""<div class="col-2">""");
                AppendGoalMiniCard(sb, list[i]);
                sb.Append("</div>");
                sb.Append("""<div class="col-2">""");
                if (i + 1 < list.Count)
                    AppendGoalMiniCard(sb, list[i + 1]);
                sb.Append("</div>");
                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
        _goalsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private static void AppendGoalMiniCard(StringBuilder sb, SavingsGoal goal)
    {
        string color = string.IsNullOrWhiteSpace(goal.ColorHex) ? "#4F46E5" : goal.ColorHex;
        int pctWidth = (int)Math.Clamp(Math.Round(goal.ProgressPercentage), 4, 100);
        sb.Append(
            $"""
            <div id="goal_{goal.Id}" class="mini-card">
                <div class="goal-head">
                    <div class="m-title">{UiTheme.HtmlEncode(goal.Title)}</div>
                    <div class="pct-pill" style="color:{color};">%{goal.ProgressPercentage:N0}</div>
                </div>
                <div class="goal-nums">₺{goal.CurrentAmount:N0} <span class="per">/ ₺{goal.TargetAmount:N0}</span></div>
                <div class="bar-track">
                    <div class="bar-fill" style="width:{pctWidth}%; background-color:{color};"></div>
                </div>
            </div>
            """);
    }

    private void OnSubscriptionsHtmlClick(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (id == "nav_subs" || (id is not null && id.StartsWith("sub_card_", StringComparison.Ordinal)))
        {
            _navigateToSubscriptions();
        }
    }

    private async void OnGoalsHtmlClick(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        if (id == "add_goal")
        {
            using var dlg = new GoalEditDialog();
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                _notifyDataMutated();
                await RefreshDataAsync();
            }
            return;
        }

        if (id.StartsWith("goal_", StringComparison.Ordinal) && int.TryParse(id.AsSpan(5), out int goalId))
        {
            var goal = _latestGoals.FirstOrDefault(g => g.Id == goalId);
            using var dlg = new GoalEditDialog(goalId, goal?.Title);
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                _notifyDataMutated();
                await RefreshDataAsync();
            }
        }
    }

    private async Task OpenTransactionDialogAsync(TransactionType type)
    {
        using var dialog = new TransactionEditDialog(type, defaultAsSubscription: false);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK && dialog.OperationResult is not null)
        {
            _notifyDataMutated();
            await RefreshDataAsync();

            if (dialog.OperationResult.BudgetStatus is { HasWarning: true } warning)
            {
                _showBudgetAlert(warning);
            }
        }
    }

    private async Task OnQuickTransactionSavedAsync(BudgetStatusSummary? budgetStatus)
    {
        _notifyDataMutated();
        await RefreshDataAsync();

        if (budgetStatus is { HasWarning: true })
        {
            _showBudgetAlert(budgetStatus);
        }
    }

    private static string BuildAlertKey(BudgetStatusSummary a)
        => $"{a.Year}-{a.Month}-{a.CategoryId}-{a.AlertLevel}-{a.SpentAmount:F2}";

    private List<BudgetStatusSummary> GetUnreadAlerts()
        => _latestAlerts.Where(a => !_readAlertKeys.Contains(BuildAlertKey(a))).ToList();

    private void UpdateAlertBellText()
    {
        var unreadCount = GetUnreadAlerts().Count;
        _btnAlertBell.Text = unreadCount > 0
            ? $"Uyarılar ({unreadCount})"
            : "Uyarı Yok";
    }

    private void ShowAllActiveAlerts()
    {
        var unreadAlerts = GetUnreadAlerts();
        if (unreadAlerts.Count == 0)
        {
            UiTheme.ShowInfo(FindForm(), "Okunmamış yeni bütçe uyarısı bulunmuyor.", "Bütçe Uyarıları");
            return;
        }

        using var popup = new XtraForm
        {
            Text = $"Bütçe Uyarıları ({unreadAlerts.Count})",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(520, Math.Min(480, 130 + (unreadAlerts.Count * 86)))
        };
        popup.Appearance.BackColor = UiTheme.CanvasBackground;
        popup.Appearance.Options.UseBackColor = true;

        var html = UiTheme.CreateHtmlPanel(AlertPopupCss);
        html.Dock = DockStyle.Fill;
        html.Padding = new Padding(14);

        var sb = new StringBuilder();
        sb.Append("""<div class="al-list">""");
        foreach (var a in unreadAlerts)
        {
            bool exceeded = a.AlertLevel == BudgetAlertLevel.Exceeded;
            string badgeCls = exceeded ? "al-badge al-red" : "al-badge al-amber";
            string badgeTxt = exceeded ? "Bütçe Aşıldı" : "Sınırda";
            string borderHex = exceeded ? "#FECACA" : "#FDE68A";

            sb.Append(
                $"""
                <div class="al-card" style="border-color:{borderHex};">
                    <div class="al-top">
                        <span class="al-cat">{UiTheme.HtmlEncode(a.CategoryName)}</span>
                        <span class="{badgeCls}">{badgeTxt} (%{a.UsagePercentage:N0})</span>
                    </div>
                    <div class="al-msg">{UiTheme.HtmlEncode(a.AlertMessage)}</div>
                    <div class="al-nums">Harcanan: <b>₺{a.SpentAmount:N2}</b>  •  Limit: <b>₺{a.LimitAmount:N2}</b></div>
                </div>
                """);
        }
        sb.Append("</div>");
        html.HtmlTemplate.Template = sb.ToString();

        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(14, 8, 14, 8)
        };
        footer.LookAndFeel.UseDefaultLookAndFeel = false;
        footer.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
        footer.Appearance.BackColor = UiTheme.CardBackground;
        footer.Appearance.Options.UseBackColor = true;

        var btnClose = UiTheme.CreateActionButton("Okundu & Kapat", UiTheme.PrimaryIndigo, 136, 34);
        btnClose.Dock = DockStyle.Right;
        btnClose.Click += (_, _) => popup.Close();
        footer.Controls.Add(btnClose);

        popup.Controls.Add(html);
        popup.Controls.Add(footer);
        popup.ShowDialog(FindForm());

        // Pencere görüntülendikten sonra bu uyarıları okundu olarak işaretle
        foreach (var a in unreadAlerts)
        {
            _readAlertKeys.Add(BuildAlertKey(a));
        }
        UpdateAlertBellText();
    }

    private const string AlertPopupCss = """
        .al-list {
            display: flex;
            flex-direction: column;
            gap: 10px;
            padding: 12px;
            overflow: auto;
        }
        .al-card {
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 11px;
            padding: 11px 13px;
        }
        .al-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 5px;
        }
        .al-cat { font-size: 10pt; font-weight: bold; color: #0F172A; }
        .al-badge {
            font-size: 8pt;
            font-weight: bold;
            padding: 2px 9px;
            border-radius: 10px;
        }
        .al-red { background-color: #FEE2E2; color: #DC2626; }
        .al-amber { background-color: #FEF3C7; color: #B45309; }
        .al-msg { font-size: 8.7pt; color: #334155; margin-bottom: 5px; }
        .al-nums { font-size: 8.2pt; color: #64748B; }
        """;

    private const string HeroCss = """
        .hero-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: stretch;
            gap: 18px;
        }
        .hero-left {
            flex: 46 1 0;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
        }
        .hero-right {
            flex: 54 1 0;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 12px;
            padding: 10px 12px;
        }
        .eyebrow {
            font-size: 8.2pt;
            font-weight: bold;
            color: #64748B;
        }
        .worth-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
            margin-top: 3px;
            margin-bottom: 6px;
        }
        .worth-val {
            font-size: 21pt;
            font-weight: bold;
            color: #0F172A;
        }
        .pill-inc {
            background-color: #DCFCE7;
            color: #16A34A;
            font-size: 8.5pt;
            font-weight: bold;
            padding: 3px 9px;
            border-radius: 12px;
        }
        .pill-exp {
            background-color: #FEE2E2;
            color: #DC2626;
            font-size: 8.5pt;
            font-weight: bold;
            padding: 3px 9px;
            border-radius: 12px;
        }
        .flow-row {
            display: flex;
            flex-direction: row;
            gap: 10px;
        }
        .flow-chip {
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 8px;
            padding: 5px 10px;
            font-size: 8.6pt;
        }
        .dot-g { color: #16A34A; margin-right: 4px; }
        .dot-r { color: #DC2626; margin-right: 4px; }
        .fl-lbl { color: #64748B; margin-right: 4px; }
        .fl-inc { color: #16A34A; font-weight: bold; }
        .fl-exp { color: #DC2626; font-weight: bold; }
        .br-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 6px;
        }
        .sav-pos {
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 8.2pt;
            font-weight: bold;
            padding: 2px 8px;
            border-radius: 10px;
        }
        .sav-neg {
            background-color: #FEE2E2;
            color: #DC2626;
            font-size: 8.2pt;
            font-weight: bold;
            padding: 2px 8px;
            border-radius: 10px;
        }
        .br-boxes {
            display: flex;
            flex-direction: row;
            gap: 8px;
        }
        .br-box {
            flex: 1 1 0;
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 9px;
            padding: 7px 9px;
        }
        .br-lbl { font-size: 7.9pt; color: #64748B; font-weight: bold; }
        .br-val { font-size: 10.5pt; color: #0F172A; font-weight: bold; margin-top: 2px; }
        .br-sub { font-size: 7.4pt; color: #94A3B8; margin-top: 1px; }
        """;

    private const string BottomCardsCss = """
        .card-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 10px;
        }
        .c-title { font-size: 10.6pt; font-weight: bold; color: #0F172A; }
        .c-sub { font-size: 8.3pt; color: #64748B; margin-top: 1px; }
        .link-pill {
            flex-shrink: 0;
            white-space: nowrap;
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 8.3pt;
            font-weight: bold;
            padding: 4px 10px;
            border-radius: 12px;
            cursor: pointer;
        }
        .link-pill:hover { background-color: #E0E7FF; }
        .scroll-area {
            display: flex;
            flex-direction: column;
            gap: 8px;
            overflow: auto;
        }
        .pair-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            width: 100%;
        }
        .col-2 {
            width: 49%;
            padding: 0;
            border: 0;
        }
        .mini-card {
            height: 90px;
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 11px;
            padding: 10px 11px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            cursor: pointer;
        }
        .mini-card:hover { border-color: #CBD5E1; background-color: #F1F5F9; }
        .mini-top {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 9px;
            margin-bottom: 7px;
        }
        .brand-badge {
            width: 30px;
            min-width: 30px;
            height: 30px;
            flex-shrink: 0;
            border-radius: 8px;
            color: #FFFFFF;
            font-size: 10pt;
            font-weight: bold;
            text-align: center;
            padding-top: 5px;
        }
        .mini-meta { flex: 1 1 0; min-width: 0; overflow: hidden; }
        .m-title {
            font-size: 9pt;
            font-weight: bold;
            color: #0F172A;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .m-sub {
            font-size: 7.7pt;
            color: #64748B;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .mini-foot {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            gap: 6px;
        }
        .m-price { font-size: 9.6pt; font-weight: bold; color: #0F172A; white-space: nowrap; }
        .per { font-size: 7.8pt; font-weight: normal; color: #64748B; }
        .m-date { font-size: 7.8pt; color: #64748B; font-weight: bold; white-space: nowrap; flex-shrink: 0; }
        .g-dot { color: #16A34A; }
        .goal-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            gap: 8px;
            margin-bottom: 4px;
        }
        .goal-head .m-title { flex: 1 1 0; min-width: 0; }
        .pct-pill {
            flex-shrink: 0;
            white-space: nowrap;
            background-color: #FFFFFF;
            border: 1px solid #E2E8F0;
            border-radius: 10px;
            padding: 1px 7px;
            font-size: 8pt;
            font-weight: bold;
        }
        .goal-nums {
            font-size: 9.3pt;
            font-weight: bold;
            color: #0F172A;
            margin-bottom: 7px;
        }
        .bar-track {
            height: 8px;
            background-color: #E2E8F0;
            border-radius: 4px;
        }
        .bar-fill {
            height: 8px;
            border-radius: 4px;
        }
        .empty-msg { color: #94A3B8; font-size: 9pt; padding: 12px 4px; }
        """;
}
