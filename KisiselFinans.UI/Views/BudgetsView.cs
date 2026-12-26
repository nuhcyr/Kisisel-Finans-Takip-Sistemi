using System.Globalization;
using System.Text;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 5. Bütçe ve Birikim Hedefleri Ekranı (bütçe birikim.jpeg birebir eşleşmesi):
/// - Varsayılan dönem her zaman güncel ay ve yıldır (DateTime.Today.Month / Year).
/// - Üstte genel aylık bütçe doluluk özeti ve uyarı rozeti.
/// - Ortada kategori bazlı aylık bütçe ilerleme çubukları (satıra tıklandığında limit düzenleme açılır).
/// - Altta Birikim Kumbaraları & Finansal Hedefler kartları (+ Kumbaraya Para Ekle).
/// </summary>
public sealed class BudgetsView : XtraUserControl, IModuleView
{
    private readonly Action<BudgetStatusSummary> _showBudgetAlert;
    private readonly Action _notifyDataMutated;

    private ComboBoxEdit _cmbMonth = null!;
    private SpinEdit _spnYear = null!;
    private bool _suppressPeriodChange;

    private HtmlContentControl _periodHeroHtml = null!;
    private HtmlContentControl _categoryBudgetsHtml = null!;
    private HtmlContentControl _savingsGoalsHtml = null!;

    private List<BudgetStatusSummary> _budgetStatuses = new();
    private List<SavingsGoal> _goals = new();

    public string ModuleTitle => "Bütçe ve Birikim Hedefleri";
    public string ModuleSubtitle => "Aylık kategori harcama limitlerinizi takip edin ve birikim kumbaralarınızı büyütün";

    public BudgetsView(Action<BudgetStatusSummary> showBudgetAlert, Action notifyDataMutated)
    {
        _showBudgetAlert = showBudgetAlert;
        _notifyDataMutated = notifyDataMutated;
        BuildUi();
    }

    private int SelectedMonth => Math.Clamp(_cmbMonth.SelectedIndex + 1, 1, 12);
    private int SelectedYear => (int)_spnYear.Value;

    private void BuildUi()
    {
        SuspendLayout();

        BackColor = UiTheme.CanvasBackground;
        Padding = new Padding(22, 14, 22, 18);

        var root = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        root.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 58F)); // Header
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 96F)); // Top Period Summary Card
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 14F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 56F)); // Category Budget Bars
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 14F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 44F)); // Savings Goals

        var header = BuildHeaderBar();

        var heroCard = UiTheme.CreateCard(new Padding(18, 12, 18, 12));
        heroCard.Dock = DockStyle.Fill;
        _periodHeroHtml = UiTheme.CreateHtmlPanel(PeriodHeroCss);
        _periodHeroHtml.BackColor = UiTheme.CardBackground;
        _periodHeroHtml.Appearance.BackColor = UiTheme.CardBackground;
        heroCard.Controls.Add(_periodHeroHtml);

        var budgetsCard = UiTheme.CreateCard(new Padding(18, 14, 18, 14));
        budgetsCard.Dock = DockStyle.Fill;
        _categoryBudgetsHtml = UiTheme.CreateHtmlPanel(CategoryBudgetsCss, OnCategoryBudgetClicked);
        _categoryBudgetsHtml.BackColor = UiTheme.CardBackground;
        _categoryBudgetsHtml.Appearance.BackColor = UiTheme.CardBackground;
        budgetsCard.Controls.Add(_categoryBudgetsHtml);

        var goalsCard = UiTheme.CreateCard(new Padding(18, 14, 18, 14));
        goalsCard.Dock = DockStyle.Fill;
        _savingsGoalsHtml = UiTheme.CreateHtmlPanel(GoalsSectionCss, OnGoalsHtmlClicked);
        _savingsGoalsHtml.BackColor = UiTheme.CardBackground;
        _savingsGoalsHtml.Appearance.BackColor = UiTheme.CardBackground;
        goalsCard.Controls.Add(_savingsGoalsHtml);

        root.Controls.Add(header);
        root.SetCell(header, 0, 0);
        root.Controls.Add(heroCard);
        root.SetCell(heroCard, 2, 0);
        root.Controls.Add(budgetsCard);
        root.SetCell(budgetsCard, 4, 0);
        root.Controls.Add(goalsCard);
        root.SetCell(goalsCard, 6, 0);

        Controls.Add(root);
        ResumeLayout(false);
    }

    private TablePanel BuildHeaderBar()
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

        // Varsayılan dönem her zaman güncel ay ve yıl
        _suppressPeriodChange = true;
        _cmbMonth = new ComboBoxEdit { Size = new Size(116, 34) };
        _cmbMonth.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        for (int m = 1; m <= 12; m++)
        {
            _cmbMonth.Properties.Items.Add(tr.DateTimeFormat.GetMonthName(m));
        }
        _cmbMonth.SelectedIndex = DateTime.Today.Month - 1;
        _cmbMonth.Margin = new Padding(0, 10, 6, 0);
        _cmbMonth.SelectedIndexChanged += async (_, _) =>
        {
            if (!_suppressPeriodChange) await RefreshDataAsync();
        };

        _spnYear = new SpinEdit { Value = DateTime.Today.Year, Size = new Size(86, 34) };
        _spnYear.Properties.MinValue = 2020;
        _spnYear.Properties.MaxValue = 2100;
        _spnYear.Properties.IsFloatValue = false;
        _spnYear.Margin = new Padding(0, 10, 10, 0);
        _spnYear.EditValueChanged += async (_, _) =>
        {
            if (!_suppressPeriodChange) await RefreshDataAsync();
        };
        _suppressPeriodChange = false;

        var btnNewBudget = UiTheme.CreateOutlineButton("+ Yeni Bütçe Limiti", 156, 36);
        btnNewBudget.Margin = new Padding(0, 9, 8, 0);
        btnNewBudget.Click += async (_, _) => await OpenBudgetDialogAsync(null);

        var btnNewGoal = UiTheme.CreateActionButton("+ Yeni Kumbara / Hedef", UiTheme.PrimaryIndigo, 182, 36);
        btnNewGoal.Margin = new Padding(0, 9, 0, 0);
        btnNewGoal.Click += async (_, _) => await OpenGoalDialogAsync(null, null);

        actions.Controls.AddRange(new Control[] { _cmbMonth, _spnYear, btnNewBudget, btnNewGoal });

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(actions);
        bar.SetCell(actions, 0, 1);
        bar.SetRowSpan(actions, 2);

        return bar;
    }

    public async Task RefreshDataAsync()
    {
        int year = SelectedYear;
        int month = SelectedMonth;

        try
        {
            var data = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                var statuses = await scope.Budgets.GetPeriodBudgetStatusesAsync(year, month).ConfigureAwait(false);
                var goals = await scope.Goals.GetActiveGoalsAsync().ConfigureAwait(false);
                var cats = await scope.Categories.GetCategoriesAsync(CategoryType.Expense, onlyActive: false).ConfigureAwait(false);
                return (statuses, goals, cats);
            });

            _budgetStatuses = data.statuses;
            _goals = data.goals;
            var colorMap = data.cats.ToDictionary(c => c.Id, c => c.ColorHex);

            RenderPeriodHero(year, month);
            RenderCategoryBudgets(colorMap);
            RenderSavingsGoals();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Bütçe ve kumbara verileri yüklenemedi:\n{ex.Message}");
        }
    }

    private void RenderPeriodHero(int year, int month)
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var periodName = new DateTime(year, month, 1).ToString("MMMM yyyy", tr);

        decimal totalLimit = _budgetStatuses.Sum(b => b.LimitAmount);
        decimal totalSpent = _budgetStatuses.Sum(b => b.SpentAmount);
        decimal remaining = Math.Max(0m, totalLimit - totalSpent);
        decimal pct = totalLimit > 0 ? Math.Round((totalSpent / totalLimit) * 100m, 1) : 0m;
        int barW = (int)Math.Clamp(Math.Round(pct), 0, 100);

        int exceeded = _budgetStatuses.Count(b => b.AlertLevel == BudgetAlertLevel.Exceeded);
        int warning = _budgetStatuses.Count(b =>
            b.AlertLevel == BudgetAlertLevel.ApproachingLimit || b.AlertLevel == BudgetAlertLevel.LimitReached);

        string badgeHtml = (exceeded > 0 || warning > 0)
            ? $"""<div class="warn-pill">⚠ {exceeded} Kategori Aşımda • {warning} Sınırda</div>"""
            : """<div class="ok-pill">✓ Tüm Kategoriler Güvenli Sınırda</div>""";

        string barColor = pct > 100m ? "#DC2626" : pct >= 80m ? "#F59E0B" : "#4F46E5";

        _periodHeroHtml.HtmlTemplate.Template =
            $"""
            <div class="p-wrap">
                <div class="p-top">
                    <div>
                        <div class="p-title">{UiTheme.HtmlEncode(periodName)} Aylık Bütçe Durumu</div>
                        <div class="p-sub">
                            Toplam Limit: <b>₺{totalLimit:N2}</b>  •  Harcanan: <b class="exp">₺{totalSpent:N2}</b>  •  Kalan: <b class="inc">₺{remaining:N2}</b>
                        </div>
                    </div>
                    <div class="p-right">
                        {badgeHtml}
                        <div class="p-pct">%{pct:N1}</div>
                    </div>
                </div>
                <div class="p-track">
                    <div class="p-fill" style="width:{barW}%; background-color:{barColor};"></div>
                </div>
            </div>
            """;
    }

    private void RenderCategoryBudgets(Dictionary<int, string> colorMap)
    {
        var sb = new StringBuilder();
        sb.Append(
            """
            <div class="sec-head">
                <div>
                    <div class="s-title">Kategori Bazlı Aylık Bütçeler</div>
                    <div class="s-sub">Limiti güncellemek için ilgili kategori satırına tıklayın</div>
                </div>
                <div id="add_budget_inline" class="inline-btn">+ Limit Tanımla</div>
            </div>
            <div class="rows-scroll">
            """);

        if (_budgetStatuses.Count == 0)
        {
            sb.Append("""<div class="empty">Seçili ay için henüz kategori bütçe limiti tanımlanmamış. "+ Yeni Bütçe Limiti" butonundan hemen ekleyebilirsiniz.</div>""");
        }
        else
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            foreach (var b in _budgetStatuses)
            {
                string catHex = colorMap.GetValueOrDefault(b.CategoryId, "#4F46E5");
                string initial = string.IsNullOrWhiteSpace(b.CategoryName) ? "K" : b.CategoryName.Trim()[..1].ToUpper(tr);
                int fillW = (int)Math.Clamp(Math.Round(b.UsagePercentage), 2, 100);

                (string barColor, string pillCls, string pillText) = b.AlertLevel switch
                {
                    BudgetAlertLevel.Exceeded => ("#DC2626", "st-err", "Aşım!"),
                    BudgetAlertLevel.LimitReached or BudgetAlertLevel.ApproachingLimit => ("#F59E0B", "st-warn", "Sınırda"),
                    _ => ("#16A34A", "st-ok", "Normal")
                };

                sb.Append(
                    $"""
                    <div id="bcat_{b.CategoryId}" class="b-row">
                        <div class="b-ico" style="background-color:{catHex};">{UiTheme.HtmlEncode(initial)}</div>
                        <div class="b-name">{UiTheme.HtmlEncode(b.CategoryName)}</div>
                        <div class="b-bar-col">
                            <div class="b-track">
                                <div class="b-fill" style="width:{fillW}%; background-color:{barColor};"></div>
                            </div>
                        </div>
                        <div class="b-amounts">₺{b.SpentAmount:N0} <span class="muted">/ ₺{b.LimitAmount:N0}</span></div>
                        <div class="b-pct">%{b.UsagePercentage:N0}</div>
                        <div class="{pillCls}">{pillText}</div>
                    </div>
                    """);
            }
        }

        sb.Append("</div>");
        _categoryBudgetsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private void RenderSavingsGoals()
    {
        var sb = new StringBuilder();
        sb.Append(
            """
            <div class="sec-head">
                <div>
                    <div class="s-title">Birikim Kumbaraları & Finansal Hedefler</div>
                    <div class="s-sub">Düzenli birikim hedeflerinizi takip edin ve anında kumbaraya ekleme yapın</div>
                </div>
            </div>
            <div class="goals-scroll">
            """);

        if (_goals.Count == 0)
        {
            sb.Append("""<div class="empty">Henüz birikim kumbarası oluşturulmadı.</div>""");
        }
        else
        {
            for (int i = 0; i < _goals.Count; i += 3)
            {
                sb.Append("""<div class="g-row">""");
                for (int j = 0; j < 3; j++)
                {
                    sb.Append("""<div class="col-3">""");
                    if (i + j < _goals.Count)
                        AppendGoalCard(sb, _goals[i + j]);
                    sb.Append("</div>");
                }
                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
        _savingsGoalsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private static void AppendGoalCard(StringBuilder sb, SavingsGoal g)
    {
        string hex = string.IsNullOrWhiteSpace(g.ColorHex) ? "#4F46E5" : g.ColorHex;
        int w = (int)Math.Clamp(Math.Round(g.ProgressPercentage), 3, 100);

        sb.Append(
            $"""
            <div class="g-card">
                <div class="g-top">
                    <div class="g-title">{UiTheme.HtmlEncode(g.Title)}</div>
                    <div class="g-pct" style="color:{hex};">%{g.ProgressPercentage:N0}</div>
                </div>
                <div class="g-vals">₺{g.CurrentAmount:N0} <span class="muted">/ ₺{g.TargetAmount:N0}</span></div>
                <div class="g-track">
                    <div class="g-fill" style="width:{w}%; background-color:{hex};"></div>
                </div>
                <div class="g-foot">
                    <div id="contribute_{g.Id}" class="g-add">+ Kumbaraya Para Ekle</div>
                    <div id="delgoal_{g.Id}" class="g-del">Sil</div>
                </div>
            </div>
            """);
    }

    private async void OnCategoryBudgetClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        if (id == "add_budget_inline")
        {
            await OpenBudgetDialogAsync(null);
            return;
        }

        if (id.StartsWith("bcat_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(5), out int catId))
        {
            var existing = _budgetStatuses.FirstOrDefault(b => b.CategoryId == catId);
            await OpenBudgetDialogAsync(existing);
        }
    }

    private async void OnGoalsHtmlClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        if (id.StartsWith("contribute_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(11), out int goalId))
        {
            var goal = _goals.FirstOrDefault(g => g.Id == goalId);
            await OpenGoalDialogAsync(goalId, goal?.Title);
            return;
        }

        if (id.StartsWith("delgoal_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(8), out int delId))
        {
            var goal = _goals.FirstOrDefault(g => g.Id == delId);
            if (goal is null)
                return;

            if (!UiTheme.Confirm(FindForm(), $"'{goal.Title}' kumbarasını silmek istediğinize emin misiniz?"))
                return;

            try
            {
                await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    await scope.Goals.DeleteGoalAsync(delId).ConfigureAwait(false);
                });

                _notifyDataMutated();
                await RefreshDataAsync();
            }
            catch (Exception ex)
            {
                UiTheme.ShowError(FindForm(), $"Kumbara silinemedi:\n{ex.Message}");
            }
        }
    }

    private async Task OpenBudgetDialogAsync(BudgetStatusSummary? existing)
    {
        using var dlg = new BudgetLimitEditDialog(
            year: SelectedYear,
            month: SelectedMonth,
            categoryId: existing?.CategoryId,
            initialLimit: existing?.LimitAmount ?? 5000m,
            initialWarningPct: existing?.WarningThresholdPercentage ?? 80m);

        if (dlg.ShowDialog(FindForm()) == DialogResult.OK && dlg.SavedBudgetLimit is not null)
        {
            _notifyDataMutated();
            await RefreshDataAsync();

            var updatedStatus = _budgetStatuses.FirstOrDefault(s => s.CategoryId == dlg.SavedBudgetLimit.CategoryId);
            if (updatedStatus is { HasWarning: true })
            {
                _showBudgetAlert(updatedStatus);
            }
        }
    }

    private async Task OpenGoalDialogAsync(int? existingGoalId, string? title)
    {
        using var dlg = new GoalEditDialog(existingGoalId, title);
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
        {
            _notifyDataMutated();
            await RefreshDataAsync();
        }
    }

    private const string PeriodHeroCss = """
        .p-wrap {
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            height: 100%;
        }
        .p-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 8px;
        }
        .p-title { font-size: 11.5pt; font-weight: bold; color: #0F172A; }
        .p-sub { font-size: 8.8pt; color: #64748B; margin-top: 2px; }
        .exp { color: #DC2626; }
        .inc { color: #16A34A; }
        .p-right {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
        }
        .warn-pill {
            background-color: #FEF3C7;
            color: #B45309;
            font-size: 8.4pt;
            font-weight: bold;
            padding: 4px 11px;
            border-radius: 12px;
        }
        .ok-pill {
            background-color: #DCFCE7;
            color: #16A34A;
            font-size: 8.4pt;
            font-weight: bold;
            padding: 4px 11px;
            border-radius: 12px;
        }
        .p-pct { font-size: 13pt; font-weight: bold; color: #4F46E5; }
        .p-track {
            height: 11px;
            background-color: #EEF2F6;
            border-radius: 6px;
        }
        .p-fill {
            height: 11px;
            border-radius: 6px;
        }
        """;

    private const string CategoryBudgetsCss = """
        .sec-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 10px;
        }
        .s-title { font-size: 10.8pt; font-weight: bold; color: #0F172A; }
        .s-sub { font-size: 8.3pt; color: #64748B; }
        .inline-btn {
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 8.4pt;
            font-weight: bold;
            padding: 4px 11px;
            border-radius: 12px;
            cursor: pointer;
        }
        .inline-btn:hover { background-color: #E0E7FF; }
        .rows-scroll {
            display: flex;
            flex-direction: column;
            gap: 8px;
            overflow: auto;
        }
        .b-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 12px;
            padding: 9px 12px;
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 11px;
            cursor: pointer;
        }
        .b-row:hover { background-color: #F1F5F9; border-color: #CBD5E1; }
        .b-ico {
            width: 30px;
            height: 30px;
            border-radius: 15px;
            color: #FFFFFF;
            font-size: 9.5pt;
            font-weight: bold;
            text-align: center;
            padding-top: 5px;
        }
        .b-name {
            width: 170px;
            font-size: 9.5pt;
            font-weight: bold;
            color: #0F172A;
        }
        .b-bar-col { flex: 1 1 0; }
        .b-track {
            height: 10px;
            background-color: #E2E8F0;
            border-radius: 5px;
        }
        .b-fill {
            height: 10px;
            border-radius: 5px;
        }
        .b-amounts {
            width: 155px;
            text-align: right;
            font-size: 9.2pt;
            font-weight: bold;
            color: #0F172A;
        }
        .muted { color: #64748B; font-weight: normal; }
        .b-pct {
            width: 48px;
            text-align: right;
            font-size: 9.2pt;
            font-weight: bold;
            color: #334155;
        }
        .st-ok {
            width: 66px;
            text-align: center;
            background-color: #DCFCE7;
            color: #16A34A;
            font-size: 8pt;
            font-weight: bold;
            padding: 3px 6px;
            border-radius: 10px;
        }
        .st-warn {
            width: 66px;
            text-align: center;
            background-color: #FEF3C7;
            color: #B45309;
            font-size: 8pt;
            font-weight: bold;
            padding: 3px 6px;
            border-radius: 10px;
        }
        .st-err {
            width: 66px;
            text-align: center;
            background-color: #FEE2E2;
            color: #DC2626;
            font-size: 8pt;
            font-weight: bold;
            padding: 3px 6px;
            border-radius: 10px;
        }
        .empty { color: #94A3B8; font-size: 9pt; padding: 12px 4px; }
        """;

    private const string GoalsSectionCss = """
        .sec-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 10px;
        }
        .s-title { font-size: 10.8pt; font-weight: bold; color: #0F172A; }
        .s-sub { font-size: 8.3pt; color: #64748B; }
        .goals-scroll {
            display: flex;
            flex-direction: column;
            gap: 10px;
            overflow: auto;
        }
        .g-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            width: 100%;
        }
        .col-3 {
            width: 32.3%;
            padding: 0;
            border: 0;
        }
        .g-card {
            height: 124px;
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            border-radius: 12px;
            padding: 11px 13px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
        }
        .g-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            gap: 8px;
            margin-bottom: 4px;
        }
        .g-title {
            flex: 1 1 0;
            min-width: 0;
            font-size: 9.8pt;
            font-weight: bold;
            color: #0F172A;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .g-pct {
            flex-shrink: 0;
            white-space: nowrap;
            background-color: #FFFFFF;
            border: 1px solid #E2E8F0;
            border-radius: 10px;
            padding: 1px 8px;
            font-size: 8.2pt;
            font-weight: bold;
        }
        .g-vals { font-size: 10.2pt; font-weight: bold; color: #0F172A; margin-bottom: 7px; }
        .muted { font-size: 8.4pt; font-weight: normal; color: #64748B; }
        .g-track {
            height: 8px;
            background-color: #E2E8F0;
            border-radius: 4px;
            margin-bottom: 9px;
        }
        .g-fill { height: 8px; border-radius: 4px; }
        .g-foot {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
        }
        .g-add {
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 8.2pt;
            font-weight: bold;
            padding: 4px 10px;
            border-radius: 8px;
            cursor: pointer;
        }
        .g-add:hover { background-color: #E0E7FF; }
        .g-del {
            color: #94A3B8;
            font-size: 8pt;
            font-weight: bold;
            padding: 3px 6px;
            cursor: pointer;
        }
        .g-del:hover { color: #DC2626; }
        .empty { color: #94A3B8; font-size: 9pt; padding: 10px 4px; }
        """;
}
