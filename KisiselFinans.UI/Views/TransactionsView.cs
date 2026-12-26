using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 2. İşlemler (Gelir / Gider) Ekranı (işlemler gelir gider.jpeg birebir eşleşmesi):
/// - Üstte + Gelir Ekle, + Gider Ekle, Dışa Aktar ve Filtreleri Temizle aksiyonları.
/// - Tek satır kompakt filtre kartı (Tarih aralığı, Kategori, Hesap, Tür sekmeleri, Arama ve Hızlı dönem pill'leri).
/// - 4 sütunlu yatay özet şeridi (Toplam İşlemler, Toplam Gelir, Toplam Giderler, Net Akış).
/// - Renkli tür rozetleri, gruplama paneli ve alt toplam satırlı DevExpress GridControl.
/// </summary>
public sealed class TransactionsView : XtraUserControl, IModuleView
{
    private readonly Action<BudgetStatusSummary> _showBudgetAlert;
    private readonly Action _notifyDataMutated;

    private DateEdit _dtStart = null!;
    private DateEdit _dtEnd = null!;
    private LookUpEdit _lkpCategory = null!;
    private LookUpEdit _lkpAccount = null!;
    private TextEdit _txtSearch = null!;
    private HtmlContentControl _typePillsHtml = null!;
    private HtmlContentControl _summaryStripHtml = null!;

    private GridControl _gridTransactions = null!;
    private GridView _gridView = null!;

    private TransactionType? _selectedTypeFilter;
    private string _activePeriodKey = "6m";
    private bool _suppressFilterEvents;
    private List<TransactionListItemDto> _loadedItems = new();

    public string ModuleTitle => "İşlemler (Gelir / Gider)";
    public string ModuleSubtitle => "Tüm gelir, gider ve virman kayıtlarını filtreleyin, gruplayın ve yönetin";

    private sealed record FilterOption(int? Id, string Name);

    public TransactionsView(Action<BudgetStatusSummary> showBudgetAlert, Action notifyDataMutated)
    {
        _showBudgetAlert = showBudgetAlert;
        _notifyDataMutated = notifyDataMutated;
        BuildUi();
    }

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
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 10F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 118F)); // Filter card (taşmasız pill satırı)
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 74F)); // 4-metric strip
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F)); // Grid card

        var header = BuildHeaderBar();
        var filterCard = BuildFilterCard();
        var summaryCard = BuildSummaryStripCard();
        var gridCard = BuildGridCard();

        root.Controls.Add(header);
        root.SetCell(header, 0, 0);
        root.Controls.Add(filterCard);
        root.SetCell(filterCard, 2, 0);
        root.Controls.Add(summaryCard);
        root.SetCell(summaryCard, 4, 0);
        root.Controls.Add(gridCard);
        root.SetCell(gridCard, 6, 0);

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

        var btnIncome = UiTheme.CreateActionButton("+ Gelir Ekle", UiTheme.IncomeGreen, 130, 36);
        btnIncome.Margin = new Padding(0, 8, 8, 0);
        btnIncome.Click += async (_, _) => await OpenAddDialogAsync(TransactionType.Income);

        var btnExpense = UiTheme.CreateActionButton("+ Gider Ekle", UiTheme.ExpenseRed, 130, 36);
        btnExpense.Margin = new Padding(0, 8, 8, 0);
        btnExpense.Click += async (_, _) => await OpenAddDialogAsync(TransactionType.Expense);

        var btnExport = UiTheme.CreateOutlineButton("Dışa Aktar", 122, 36, SvgIcons.Export());
        btnExport.Margin = new Padding(0, 8, 8, 0);
        btnExport.Click += (_, _) => ExportTransactions();

        var btnClear = UiTheme.CreateOutlineButton("Filtreleri Temizle", 142, 36, SvgIcons.FilterClear());
        btnClear.Margin = new Padding(0, 8, 0, 0);
        btnClear.Click += async (_, _) => await ResetFiltersAsync();

        actions.Controls.AddRange(new Control[] { btnIncome, btnExpense, btnExport, btnClear });

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(actions);
        bar.SetCell(actions, 0, 1);
        bar.SetRowSpan(actions, 2);

        return bar;
    }

    private PanelControl BuildFilterCard()
    {
        var card = UiTheme.CreateCard(new Padding(14, 10, 14, 10));
        card.Dock = DockStyle.Fill;

        var tbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 124F)); // Başlangıç
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 124F)); // Bitiş
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 165F)); // Kategori
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 165F)); // Hesap
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F)); // Arama kutusu
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 118F)); // Sil butonu

        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 40F));
        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _dtStart = new DateEdit { DateTime = DateTime.Today.AddMonths(-6), Dock = DockStyle.Fill };
        _dtStart.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtStart.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtStart.Margin = new Padding(0, 3, 8, 3);
        _dtStart.EditValueChanged += async (_, _) => { if (!_suppressFilterEvents) await QueryTransactionsOnlyAsync(); };

        _dtEnd = new DateEdit { DateTime = DateTime.Today, Dock = DockStyle.Fill };
        _dtEnd.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtEnd.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtEnd.Margin = new Padding(0, 3, 8, 3);
        _dtEnd.EditValueChanged += async (_, _) => { if (!_suppressFilterEvents) await QueryTransactionsOnlyAsync(); };

        _lkpCategory = new LookUpEdit { Dock = DockStyle.Fill };
        _lkpCategory.Properties.NullText = "Tüm Kategoriler";
        _lkpCategory.Properties.ShowHeader = false;
        _lkpCategory.Margin = new Padding(0, 3, 8, 3);
        _lkpCategory.EditValueChanged += async (_, _) => { if (!_suppressFilterEvents) await QueryTransactionsOnlyAsync(); };

        _lkpAccount = new LookUpEdit { Dock = DockStyle.Fill };
        _lkpAccount.Properties.NullText = "Tüm Hesaplar";
        _lkpAccount.Properties.ShowHeader = false;
        _lkpAccount.Margin = new Padding(0, 3, 8, 3);
        _lkpAccount.EditValueChanged += async (_, _) => { if (!_suppressFilterEvents) await QueryTransactionsOnlyAsync(); };

        _txtSearch = new TextEdit { Dock = DockStyle.Fill };
        _txtSearch.Properties.NullValuePrompt = "Açıklama, kurum veya kategori içinde ara...";
        _txtSearch.Margin = new Padding(0, 3, 8, 3);
        _txtSearch.EditValueChanged += (_, _) => ApplyLocalSearchAndSummary();

        var btnDelete = UiTheme.CreateOutlineButton("Seçiliyi Sil", 114, 32, SvgIcons.Trash());
        btnDelete.Appearance.ForeColor = UiTheme.ExpenseRed;
        btnDelete.Appearance.Options.UseForeColor = true;
        btnDelete.Dock = DockStyle.Fill;
        btnDelete.Margin = new Padding(0, 3, 0, 3);
        btnDelete.Click += async (_, _) => await DeleteSelectedTransactionAsync();

        tbl.Controls.Add(_dtStart);
        tbl.SetCell(_dtStart, 0, 0);
        tbl.Controls.Add(_dtEnd);
        tbl.SetCell(_dtEnd, 0, 1);
        tbl.Controls.Add(_lkpCategory);
        tbl.SetCell(_lkpCategory, 0, 2);
        tbl.Controls.Add(_lkpAccount);
        tbl.SetCell(_lkpAccount, 0, 3);
        tbl.Controls.Add(_txtSearch);
        tbl.SetCell(_txtSearch, 0, 4);
        tbl.Controls.Add(btnDelete);
        tbl.SetCell(btnDelete, 0, 5);

        _typePillsHtml = UiTheme.CreateHtmlPanel(FilterPillsCss, OnFilterPillClick);
        _typePillsHtml.BackColor = UiTheme.CardBackground;
        _typePillsHtml.Appearance.BackColor = UiTheme.CardBackground;
        tbl.Controls.Add(_typePillsHtml);
        tbl.SetCell(_typePillsHtml, 1, 0);
        tbl.SetColumnSpan(_typePillsHtml, 6);

        card.Controls.Add(tbl);
        RenderFilterPills();
        return card;
    }

    private PanelControl BuildSummaryStripCard()
    {
        var card = UiTheme.CreateCard(new Padding(16, 10, 16, 10));
        card.Dock = DockStyle.Fill;

        _summaryStripHtml = UiTheme.CreateHtmlPanel(SummaryStripCss);
        _summaryStripHtml.BackColor = UiTheme.CardBackground;
        _summaryStripHtml.Appearance.BackColor = UiTheme.CardBackground;
        card.Controls.Add(_summaryStripHtml);

        return card;
    }

    private PanelControl BuildGridCard()
    {
        var card = UiTheme.CreateCard(new Padding(0));
        card.Dock = DockStyle.Fill;

        _gridTransactions = new GridControl { Dock = DockStyle.Fill };
        _gridView = new GridView(_gridTransactions);
        _gridTransactions.MainView = _gridView;

        UiTheme.StyleGridView(
            _gridView,
            showGroupPanel: true,
            showFindPanel: false,
            showAutoFilter: false,
            showFooter: true);

        ConfigureColumns();
        _gridView.RowCellStyle += OnGridRowCellStyle;

        card.Controls.Add(_gridTransactions);
        return card;
    }

    private void ConfigureColumns()
    {
        _gridView.Columns.Clear();

        var colDate = AddCol(nameof(TransactionListItemDto.TransactionDate), "Tarih", 92);
        colDate.DisplayFormat.FormatType = FormatType.DateTime;
        colDate.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";

        var colType = AddCol(nameof(TransactionListItemDto.TransactionTypeDisplay), "Tür", 68);
        colType.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        colType.AppearanceCell.Options.UseTextOptions = true;
        colType.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        colType.AppearanceHeader.Options.UseTextOptions = true;

        var colDesc = AddCol(nameof(TransactionListItemDto.Description), "Açıklama", 170);
        colDesc.SummaryItem.SummaryType = SummaryItemType.Count;
        colDesc.SummaryItem.DisplayFormat = "{0} Kayıt";

        AddCol(nameof(TransactionListItemDto.CategoryOrTargetDisplay), "Kategori / Hedef", 115);
        AddCol(nameof(TransactionListItemDto.AccountName), "Hesap", 115);
        AddCol(nameof(TransactionListItemDto.CounterpartyOrDetail), "Kurum / Detay", 125);

        var colInc = AddCol(nameof(TransactionListItemDto.IncomeAmount), "Gelir (+)", 88);
        colInc.DisplayFormat.FormatType = FormatType.Numeric;
        colInc.DisplayFormat.FormatString = "₺#,##0.00;;-";
        colInc.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        colInc.AppearanceCell.Options.UseTextOptions = true;
        colInc.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        colInc.AppearanceHeader.Options.UseTextOptions = true;
        colInc.SummaryItem.SummaryType = SummaryItemType.Sum;
        colInc.SummaryItem.DisplayFormat = "+₺{0:N2}";

        var colExp = AddCol(nameof(TransactionListItemDto.ExpenseAmount), "Gider (-)", 88);
        colExp.DisplayFormat.FormatType = FormatType.Numeric;
        colExp.DisplayFormat.FormatString = "₺#,##0.00;;-";
        colExp.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        colExp.AppearanceCell.Options.UseTextOptions = true;
        colExp.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        colExp.AppearanceHeader.Options.UseTextOptions = true;
        colExp.SummaryItem.SummaryType = SummaryItemType.Sum;
        colExp.SummaryItem.DisplayFormat = "-₺{0:N2}";

        var colNet = AddCol(nameof(TransactionListItemDto.SignedImpact), "Net Tutar", 98);
        colNet.DisplayFormat.FormatType = FormatType.Numeric;
        colNet.DisplayFormat.FormatString = "+₺#,##0.00;-₺#,##0.00;₺0.00";
        colNet.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        colNet.AppearanceCell.Options.UseTextOptions = true;
        colNet.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        colNet.AppearanceHeader.Options.UseTextOptions = true;
        colNet.SummaryItem.SummaryType = SummaryItemType.Sum;
        colNet.SummaryItem.DisplayFormat = "Net: ₺{0:N2}";

        _gridView.GroupSummary.Clear();
        _gridView.GroupSummary.Add(SummaryItemType.Count, nameof(TransactionListItemDto.Description), null, "({0} işlem)");
        _gridView.GroupSummary.Add(SummaryItemType.Sum, nameof(TransactionListItemDto.SignedImpact), null, " | Net: ₺{0:N2}");
    }

    private GridColumn AddCol(string field, string caption, int width)
    {
        var col = _gridView.Columns.AddVisible(field, caption);
        col.Width = width;
        return col;
    }

    private void OnGridRowCellStyle(object sender, RowCellStyleEventArgs e)
    {
        if (e.RowHandle < 0 || _gridView.GetRow(e.RowHandle) is not TransactionListItemDto row)
            return;

        if (e.Column.FieldName == nameof(TransactionListItemDto.TransactionTypeDisplay))
        {
            e.Appearance.Font = UiTheme.FontBold;
            switch (row.TransactionType)
            {
                case TransactionType.Income:
                    e.Appearance.BackColor = UiTheme.IncomeSoftBg;
                    e.Appearance.ForeColor = UiTheme.IncomeGreen;
                    break;
                case TransactionType.Expense:
                    e.Appearance.BackColor = UiTheme.ExpenseSoftBg;
                    e.Appearance.ForeColor = UiTheme.ExpenseRed;
                    break;
                default:
                    e.Appearance.BackColor = UiTheme.TransferSoftBg;
                    e.Appearance.ForeColor = UiTheme.TransferBlue;
                    break;
            }
        }
        else if (e.Column.FieldName == nameof(TransactionListItemDto.SignedImpact))
        {
            e.Appearance.Font = UiTheme.FontBold;
            e.Appearance.ForeColor = row.TransactionType switch
            {
                TransactionType.Income => UiTheme.IncomeGreen,
                TransactionType.Expense => UiTheme.ExpenseRed,
                _ => UiTheme.TransferBlue
            };
        }
        else if (e.Column.FieldName == nameof(TransactionListItemDto.IncomeAmount) && row.IncomeAmount > 0)
        {
            e.Appearance.ForeColor = UiTheme.IncomeGreen;
        }
        else if (e.Column.FieldName == nameof(TransactionListItemDto.ExpenseAmount) && row.ExpenseAmount > 0)
        {
            e.Appearance.ForeColor = UiTheme.ExpenseRed;
        }
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            _suppressFilterEvents = true;

            var start = _dtStart.DateTime.Date;
            var end = _dtEnd.DateTime.Date.AddDays(1).AddTicks(-1);
            var accId = (_lkpAccount.EditValue as int?);
            var catId = (_lkpCategory.EditValue as int?);
            var txType = _selectedTypeFilter;

            var data = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                var accs = await scope.Accounts.GetAccountsAsync(onlyActive: false).ConfigureAwait(false);
                var cats = await scope.Categories.GetCategoriesAsync(onlyActive: false).ConfigureAwait(false);
                var list = await scope.Transactions.GetTransactionListItemsAsync(start, end, accId, catId, txType)
                    .ConfigureAwait(false);
                return (accs, cats, list);
            });

            var accOpts = new List<FilterOption> { new(null, "Tüm Hesaplar") };
            accOpts.AddRange(data.accs.Select(a => new FilterOption(a.Id, a.Name)));
            BindFilterLookup(_lkpAccount, accOpts, accId);

            var catOpts = new List<FilterOption> { new(null, "Tüm Kategoriler") };
            catOpts.AddRange(data.cats.Select(c => new FilterOption(c.Id, c.Name)));
            BindFilterLookup(_lkpCategory, catOpts, catId);

            _loadedItems = data.list;
            ApplyLocalSearchAndSummary();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"İşlem listesi yüklenemedi:\n{ex.Message}");
        }
        finally
        {
            _suppressFilterEvents = false;
        }
    }

    private static void BindFilterLookup(LookUpEdit lkp, List<FilterOption> options, int? selectedId)
    {
        lkp.Properties.DataSource = options;
        lkp.Properties.DisplayMember = nameof(FilterOption.Name);
        lkp.Properties.ValueMember = nameof(FilterOption.Id);
        lkp.Properties.Columns.Clear();
        lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(FilterOption.Name), "Seçim"));
        lkp.EditValue = selectedId;
    }

    private async Task QueryTransactionsOnlyAsync()
    {
        try
        {
            var start = _dtStart.DateTime.Date;
            var end = _dtEnd.DateTime.Date.AddDays(1).AddTicks(-1);
            var accId = _lkpAccount.EditValue as int?;
            var catId = _lkpCategory.EditValue as int?;
            var txType = _selectedTypeFilter;

            _loadedItems = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Transactions.GetTransactionListItemsAsync(start, end, accId, catId, txType)
                    .ConfigureAwait(false);
            });

            ApplyLocalSearchAndSummary();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Filtreleme sırasında hata oluştu:\n{ex.Message}");
        }
    }

    private void ApplyLocalSearchAndSummary()
    {
        var q = _txtSearch.Text?.Trim();
        List<TransactionListItemDto> filtered;
        if (string.IsNullOrWhiteSpace(q))
        {
            filtered = _loadedItems;
        }
        else
        {
            filtered = _loadedItems.Where(x =>
                x.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.CategoryOrTargetDisplay.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.AccountName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.CounterpartyOrDetail.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        _gridView.BeginDataUpdate();
        try
        {
            _gridTransactions.DataSource = filtered;
        }
        finally
        {
            _gridView.EndDataUpdate();
        }

        var inc = filtered.Where(x => x.TransactionType == TransactionType.Income).Sum(x => x.EffectiveAmount);
        var exp = filtered.Where(x => x.TransactionType == TransactionType.Expense).Sum(x => x.EffectiveAmount);
        var net = inc - exp;

        _summaryStripHtml.HtmlTemplate.Template =
            $"""
            <div class="strip">
                <div class="metric">
                    <div class="m-lbl">TOPLAM İŞLEMLER</div>
                    <div class="m-val">{filtered.Count} Kayıt</div>
                </div>
                <div class="sep"></div>
                <div class="metric">
                    <div class="m-lbl">TOPLAM GELİR</div>
                    <div class="m-val inc">+₺{inc:N2}</div>
                </div>
                <div class="sep"></div>
                <div class="metric">
                    <div class="m-lbl">TOPLAM GİDERLER</div>
                    <div class="m-val exp">-₺{exp:N2}</div>
                </div>
                <div class="sep"></div>
                <div class="metric">
                    <div class="m-lbl">NET AKIŞ</div>
                    <div class="m-val net">{(net >= 0 ? "+" : "")}₺{net:N2}</div>
                </div>
            </div>
            """;
    }

    private async void OnFilterPillClick(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        bool changed = true;
        _suppressFilterEvents = true;
        try
        {
            switch (id)
            {
                case "t_all": _selectedTypeFilter = null; break;
                case "t_inc": _selectedTypeFilter = TransactionType.Income; break;
                case "t_exp": _selectedTypeFilter = TransactionType.Expense; break;
                case "t_trf": _selectedTypeFilter = TransactionType.Transfer; break;
                case "p_cur":
                    _activePeriodKey = "cur";
                    _dtStart.DateTime = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                    _dtEnd.DateTime = DateTime.Today;
                    break;
                case "p_prev":
                    _activePeriodKey = "prev";
                    var firstCur = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                    _dtStart.DateTime = firstCur.AddMonths(-1);
                    _dtEnd.DateTime = firstCur.AddDays(-1);
                    break;
                case "p_7d":
                    _activePeriodKey = "7d";
                    _dtStart.DateTime = DateTime.Today.AddDays(-7);
                    _dtEnd.DateTime = DateTime.Today;
                    break;
                case "p_6m":
                    _activePeriodKey = "6m";
                    _dtStart.DateTime = DateTime.Today.AddMonths(-6);
                    _dtEnd.DateTime = DateTime.Today;
                    break;
                default:
                    changed = false;
                    break;
            }
        }
        finally
        {
            _suppressFilterEvents = false;
        }

        if (changed)
        {
            RenderFilterPills();
            await QueryTransactionsOnlyAsync();
        }
    }

    private void RenderFilterPills()
    {
        string ClsType(TransactionType? t, string activeCls) =>
            _selectedTypeFilter == t ? $"pill {activeCls}" : "pill";
        string ClsPer(string key) =>
            _activePeriodKey == key ? "qpill q-active" : "qpill";

        _typePillsHtml.HtmlTemplate.Template =
            $"""
            <div class="bar-row">
                <div class="left-pills">
                    <div id="t_all" class="{ClsType(null, "p-indigo")}">Hepsi</div>
                    <div id="t_inc" class="{ClsType(TransactionType.Income, "p-green")}">Gelirler</div>
                    <div id="t_exp" class="{ClsType(TransactionType.Expense, "p-red")}">Giderler</div>
                    <div id="t_trf" class="{ClsType(TransactionType.Transfer, "p-blue")}">Virmanlar</div>
                </div>
                <div class="right-pills">
                    <span class="qlbl">Hızlı Dönem:</span>
                    <div id="p_cur" class="{ClsPer("cur")}">Bu Ay</div>
                    <div id="p_prev" class="{ClsPer("prev")}">Geçen Ay</div>
                    <div id="p_7d" class="{ClsPer("7d")}">Son 7 Gün</div>
                    <div id="p_6m" class="{ClsPer("6m")}">Son 6 Ay</div>
                </div>
            </div>
            """;
    }

    private async Task ResetFiltersAsync()
    {
        _suppressFilterEvents = true;
        _selectedTypeFilter = null;
        _activePeriodKey = "6m";
        _dtStart.DateTime = DateTime.Today.AddMonths(-6);
        _dtEnd.DateTime = DateTime.Today;
        _lkpAccount.EditValue = null;
        _lkpCategory.EditValue = null;
        _txtSearch.Text = string.Empty;
        _suppressFilterEvents = false;

        RenderFilterPills();
        await QueryTransactionsOnlyAsync();
    }

    private async Task OpenAddDialogAsync(TransactionType type)
    {
        using var dialog = new TransactionEditDialog(type, defaultAsSubscription: false);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK && dialog.OperationResult is not null)
        {
            _notifyDataMutated();
            await QueryTransactionsOnlyAsync();

            if (dialog.OperationResult.BudgetStatus is { HasWarning: true } warning)
            {
                _showBudgetAlert(warning);
            }
        }
    }

    private async Task DeleteSelectedTransactionAsync()
    {
        if (_gridView.GetFocusedRow() is not TransactionListItemDto row)
        {
            UiTheme.ShowInfo(FindForm(), "Lütfen silmek istediğiniz işlemi tablodan seçiniz.");
            return;
        }

        var ok = UiTheme.Confirm(
            FindForm(),
            $"'{row.Description}' ({row.EffectiveAmount:N2} {row.CurrencySymbol}) kaydını silmek istediğinize emin misiniz?\n" +
            "İlgili hesap bakiyesi otomatik olarak geri alınacaktır.");

        if (!ok)
            return;

        try
        {
            await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                await scope.Transactions.DeleteTransactionAsync(row.Id).ConfigureAwait(false);
            });

            _notifyDataMutated();
            await QueryTransactionsOnlyAsync();
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(FindForm(), dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"İşlem silinirken hata oluştu:\n{ex.Message}");
        }
    }

    private void ExportTransactions()
    {
        using var sfd = new SaveFileDialog
        {
            Title = "İşlem Listesini Dışa Aktar",
            Filter = "Excel Dosyası (*.xlsx)|*.xlsx|PDF Belgesi (*.pdf)|*.pdf",
            FileName = $"Finans_Islemler_{DateTime.Today:yyyyMMdd}"
        };

        if (sfd.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        try
        {
            if (sfd.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                _gridTransactions.ExportToPdf(sfd.FileName);
            else
                _gridTransactions.ExportToXlsx(sfd.FileName);

            UiTheme.ShowInfo(FindForm(), $"İşlem tablosu başarıyla dışa aktarıldı:\n{sfd.FileName}", "Dışa Aktarım Tamamlandı");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Dışa aktarım sırasında hata oluştu:\n{ex.Message}");
        }
    }

    private const string FilterPillsCss = """
        .bar-row {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            justify-content: space-between;
            align-items: center;
            gap: 8px;
            padding: 8px 0 4px 0;
        }
        .left-pills {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            align-items: center;
            gap: 6px;
        }
        .right-pills {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            align-items: center;
            gap: 6px;
        }
        .pill {
            padding: 5px 12px;
            border-radius: 13px;
            background-color: #F8FAFC;
            border: 1px solid #E2E8F0;
            color: #475569;
            font-size: 8.6pt;
            font-weight: bold;
            cursor: pointer;
            white-space: nowrap;
        }
        .pill:hover { background-color: #F1F5F9; }
        .p-indigo { background-color: #4F46E5; border-color: #4F46E5; color: #FFFFFF; }
        .p-indigo:hover { background-color: #4338CA; }
        .p-green { background-color: #DCFCE7; border-color: #16A34A; color: #16A34A; }
        .p-red { background-color: #FEE2E2; border-color: #DC2626; color: #DC2626; }
        .p-blue { background-color: #DBEAFE; border-color: #2563EB; color: #2563EB; }
        .qlbl { font-size: 8.3pt; color: #64748B; margin-right: 2px; white-space: nowrap; }
        .qpill {
            padding: 4px 10px;
            border-radius: 11px;
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            color: #64748B;
            font-size: 8.2pt;
            font-weight: bold;
            cursor: pointer;
            white-space: nowrap;
        }
        .qpill:hover { color: #0F172A; border-color: #CBD5E1; }
        .q-active { background-color: #EEF2FF; border-color: #4F46E5; color: #4F46E5; }
        """;

    private const string SummaryStripCss = """
        .strip {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            height: 100%;
        }
        .metric {
            flex: 1 1 0;
            padding: 2px 12px;
        }
        .sep {
            width: 1px;
            height: 38px;
            background-color: #E6ECF5;
        }
        .m-lbl {
            font-size: 8pt;
            font-weight: bold;
            color: #64748B;
            margin-bottom: 3px;
        }
        .m-val {
            font-size: 13.5pt;
            font-weight: bold;
            color: #0F172A;
        }
        .inc { color: #16A34A; }
        .exp { color: #DC2626; }
        .net { color: #4F46E5; }
        """;
}
