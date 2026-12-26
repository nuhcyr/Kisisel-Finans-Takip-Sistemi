using System.Text;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Services;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 6. Analizler ve Raporlar Ekranı (analiz rapor.jpeg birebir eşleşmesi):
/// - Tarih/hesap/kategori filtre çubuğu ve PDF / Excel dışa aktarım butonları.
/// - 3 KPI kartı (Tasarruf Oranı, Günlük Ortalama Harcama, En Yüksek Harcama).
/// - Orta bölüm: Sol (%64) Kalın Sütun (Gelir #16A34A / Gider #DC2626) + Spline (Net Akış #4F46E5) trend grafiği,
///   Sağ (%36) Limit vs. Gerçekleşen Bütçe Kıyası ilerleme çubukları.
/// - Alt bölüm: Kategori Bazlı Detay Kırılımı GridControl (alt toplamlı, PDF ve Excel çıktısına bağlı).
/// </summary>
public sealed class AnalyticsReportView : XtraUserControl, IModuleView
{
    private HtmlContentControl _periodPillsHtml = null!;
    private DateEdit _dtStart = null!;
    private DateEdit _dtEnd = null!;
    private LookUpEdit _lkpAccount = null!;
    private LookUpEdit _lkpCategory = null!;
    private HtmlContentControl _kpiRowHtml = null!;

    private LabelControl _lblChartTitle = null!;
    private LabelControl _lblChartTotals = null!;
    private ChartControl _trendChart = null!;
    private Series _seriesIncomeBar = null!;
    private Series _seriesExpenseBar = null!;
    private Series _seriesNetSpline = null!;

    private HtmlContentControl _budgetCompareHtml = null!;
    private GridControl _gridBreakdown = null!;
    private GridView _gridView = null!;

    private string _selectedRangeKey = "6m";
    private bool _lookupsLoaded;

    public string ModuleTitle => "Analizler ve Raporlar";
    public string ModuleSubtitle => "Gelir-gider trendlerini, tasarruf oranını ve bütçe gerçekleşmelerini analiz edin; rapor çıktısı alın";

    private sealed record LookupOpt(int? Id, string Name);

    public AnalyticsReportView()
    {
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
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 62F)); // Header
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 10F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 64F)); // Filter Bar
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 92F)); // 3 KPI Cards
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 54F)); // Chart + Budget Compare
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 46F)); // Category Breakdown Grid

        var header = BuildHeaderBar();
        var filterCard = BuildFilterBarCard();

        _kpiRowHtml = UiTheme.CreateHtmlPanel(KpiCardsCss);
        _kpiRowHtml.BackColor = UiTheme.CanvasBackground;
        _kpiRowHtml.Appearance.BackColor = UiTheme.CanvasBackground;

        var middleSplit = BuildMiddleSplit();
        var bottomGridCard = BuildBottomGridCard();

        root.Controls.Add(header);
        root.SetCell(header, 0, 0);
        root.Controls.Add(filterCard);
        root.SetCell(filterCard, 2, 0);
        root.Controls.Add(_kpiRowHtml);
        root.SetCell(_kpiRowHtml, 4, 0);
        root.Controls.Add(middleSplit);
        root.SetCell(middleSplit, 6, 0);
        root.Controls.Add(bottomGridCard);
        root.SetCell(bottomGridCard, 8, 0);

        Controls.Add(root);
        RenderPeriodPills();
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
        bar.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 28F));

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

        var btnPdf = UiTheme.CreateOutlineButton("PDF Raporu Üret", 168, 36, SvgIcons.Export("#DC2626"));
        btnPdf.Margin = new Padding(0, 9, 8, 0);
        btnPdf.Click += (_, _) => ExportReport(asPdf: true);

        var btnExcel = UiTheme.CreateOutlineButton("Excel Dışa Aktar", 168, 36, SvgIcons.Export("#16A34A"));
        btnExcel.Margin = new Padding(0, 9, 8, 0);
        btnExcel.Click += (_, _) => ExportReport(asPdf: false);

        var btnRefresh = UiTheme.CreateActionButton("Yenile", UiTheme.PrimaryIndigo, 104, 36, SvgIcons.Refresh("#FFFFFF"));
        btnRefresh.Margin = new Padding(0, 9, 0, 0);
        btnRefresh.Click += async (_, _) => await RefreshDataAsync();

        actions.Controls.AddRange(new Control[] { btnPdf, btnExcel, btnRefresh });

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(actions);
        bar.SetCell(actions, 0, 1);
        bar.SetRowSpan(actions, 2);

        return bar;
    }

    private PanelControl BuildFilterBarCard()
    {
        var card = UiTheme.CreateCard(new Padding(12, 8, 12, 8));
        card.Dock = DockStyle.Fill;

        var tbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F)); // Period pills
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 114F)); // Start
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 114F)); // End
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 148F)); // Account
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 148F)); // Category
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 134F)); // Update Btn
        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _periodPillsHtml = UiTheme.CreateHtmlPanel(RangePillsCss, OnRangePillClicked);
        _periodPillsHtml.BackColor = UiTheme.CardBackground;
        _periodPillsHtml.Appearance.BackColor = UiTheme.CardBackground;

        _dtStart = new DateEdit
        {
            DateTime = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5),
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 3, 4, 3)
        };
        _dtStart.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtStart.Properties.DisplayFormat.FormatType = FormatType.DateTime;

        _dtEnd = new DateEdit
        {
            DateTime = DateTime.Today,
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 3, 6, 3)
        };
        _dtEnd.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtEnd.Properties.DisplayFormat.FormatType = FormatType.DateTime;

        _lkpAccount = new LookUpEdit { Dock = DockStyle.Fill, Margin = new Padding(2, 3, 6, 3) };
        _lkpAccount.Properties.NullText = "Tüm Hesaplar";
        _lkpAccount.Properties.ShowHeader = false;

        _lkpCategory = new LookUpEdit { Dock = DockStyle.Fill, Margin = new Padding(2, 3, 8, 3) };
        _lkpCategory.Properties.NullText = "Tüm Kategoriler";
        _lkpCategory.Properties.ShowHeader = false;

        var btnApply = UiTheme.CreateActionButton("Raporu Güncelle", UiTheme.PrimaryIndigo, 130, 32);
        btnApply.Dock = DockStyle.Fill;
        btnApply.Margin = new Padding(0, 2, 0, 2);
        btnApply.Click += async (_, _) => await RefreshDataAsync();

        tbl.Controls.Add(_periodPillsHtml);
        tbl.SetCell(_periodPillsHtml, 0, 0);
        tbl.Controls.Add(_dtStart);
        tbl.SetCell(_dtStart, 0, 1);
        tbl.Controls.Add(_dtEnd);
        tbl.SetCell(_dtEnd, 0, 2);
        tbl.Controls.Add(_lkpAccount);
        tbl.SetCell(_lkpAccount, 0, 3);
        tbl.Controls.Add(_lkpCategory);
        tbl.SetCell(_lkpCategory, 0, 4);
        tbl.Controls.Add(btnApply);
        tbl.SetCell(btnApply, 0, 5);

        card.Controls.Add(tbl);
        return card;
    }

    private TablePanel BuildMiddleSplit()
    {
        var split = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 64F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 16F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 36F));
        split.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        // Sol: Kalın Bar + Spline Trend Grafiği
        var chartCard = UiTheme.CreateCard(new Padding(16, 12, 16, 12));
        chartCard.Dock = DockStyle.Fill;

        var chartTbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        chartTbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 52F));
        chartTbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 48F));
        chartTbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 28F));
        chartTbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _lblChartTitle = new LabelControl
        {
            Text = "Aylık Gelir - Gider & Net Akış Trendi",
            Font = UiTheme.FontSectionTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        _lblChartTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _lblChartTitle.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _lblChartTitle.Appearance.Options.UseTextOptions = true;

        _lblChartTotals = new LabelControl
        {
            AllowHtmlString = true,
            Font = UiTheme.FontRegular,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        _lblChartTotals.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        _lblChartTotals.Appearance.TextOptions.VAlignment = VertAlignment.Center;

        _trendChart = BuildBarAndSplineTrendChart();

        chartTbl.Controls.Add(_lblChartTitle);
        chartTbl.SetCell(_lblChartTitle, 0, 0);
        chartTbl.Controls.Add(_lblChartTotals);
        chartTbl.SetCell(_lblChartTotals, 0, 1);
        chartTbl.Controls.Add(_trendChart);
        chartTbl.SetCell(_trendChart, 1, 0);
        chartTbl.SetColumnSpan(_trendChart, 2);
        chartCard.Controls.Add(chartTbl);

        // Sağ: Limit vs. Gerçekleşen Bütçe Kıyası
        var compareCard = UiTheme.CreateCard(new Padding(16, 12, 16, 12));
        compareCard.Dock = DockStyle.Fill;
        _budgetCompareHtml = UiTheme.CreateHtmlPanel(BudgetCompareCss);
        _budgetCompareHtml.BackColor = UiTheme.CardBackground;
        _budgetCompareHtml.Appearance.BackColor = UiTheme.CardBackground;
        compareCard.Controls.Add(_budgetCompareHtml);

        split.Controls.Add(chartCard);
        split.SetCell(chartCard, 0, 0);
        split.Controls.Add(compareCard);
        split.SetCell(compareCard, 0, 2);

        return split;
    }

    private ChartControl BuildBarAndSplineTrendChart()
    {
        var chart = new ChartControl
        {
            Dock = DockStyle.Fill,
            BorderOptions = { Visibility = DefaultBoolean.False },
            BackColor = UiTheme.CardBackground
        };
        chart.Legend.Visibility = DefaultBoolean.True;
        chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Right;
        chart.Legend.AlignmentVertical = LegendAlignmentVertical.TopOutside;
        chart.Legend.Direction = LegendDirection.LeftToRight;
        chart.Legend.Border.Visibility = DefaultBoolean.False;
        chart.Legend.BackColor = UiTheme.CardBackground;
        chart.Legend.Font = new Font(UiTheme.PrimaryFontFamily, 8.5F, FontStyle.Bold);
        chart.Legend.MarkerMode = LegendMarkerMode.Marker;
        chart.Legend.MarkerSize = new Size(10, 10);
        chart.Legend.MarkerOffset = 4;

        _seriesIncomeBar = new Series("Gelir", ViewType.Bar)
        {
            ArgumentScaleType = ScaleType.Qualitative,
            LabelsVisibility = DefaultBoolean.False
        };
        _seriesIncomeBar.Label.TextPattern = "₺{V:N0}";

        _seriesExpenseBar = new Series("Gider", ViewType.Bar)
        {
            ArgumentScaleType = ScaleType.Qualitative,
            LabelsVisibility = DefaultBoolean.False
        };
        _seriesExpenseBar.Label.TextPattern = "₺{V:N0}";
        _seriesNetSpline = new Series("Net Akış", ViewType.Spline)
        {
            ArgumentScaleType = ScaleType.Qualitative,
            LabelsVisibility = DefaultBoolean.False
        };

        // Önce serileri Chart koleksiyonuna ekle, ardından EqualBarWidth ayarla
        chart.Series.AddRange(new[] { _seriesIncomeBar, _seriesExpenseBar, _seriesNetSpline });

        if (_seriesIncomeBar.View is SideBySideBarSeriesView incBar)
        {
            incBar.Color = UiTheme.IncomeGreen;
            incBar.FillStyle.FillMode = FillMode.Solid;
            incBar.BarWidth = 0.52;
            incBar.EqualBarWidth = true;
            incBar.Border.Visibility = DefaultBoolean.False;
        }

        if (_seriesExpenseBar.View is SideBySideBarSeriesView expBar)
        {
            expBar.Color = UiTheme.ExpenseRed;
            expBar.FillStyle.FillMode = FillMode.Solid;
            expBar.BarWidth = 0.52;
            expBar.EqualBarWidth = true;
            expBar.Border.Visibility = DefaultBoolean.False;
        }

        if (_seriesNetSpline.View is SplineSeriesView netLine)
        {
            netLine.Color = UiTheme.PrimaryIndigo;
            netLine.LineStyle.Thickness = 3;
            netLine.MarkerVisibility = DefaultBoolean.True;
            netLine.LineTensionPercent = 75;
            if (netLine.LineMarkerOptions is not null)
            {
                netLine.LineMarkerOptions.Kind = MarkerKind.Circle;
                netLine.LineMarkerOptions.Size = 8;
            }
        }

        if (chart.Diagram is XYDiagram diagram)
        {
            diagram.DefaultPane.BackColor = UiTheme.CardBackground;
            diagram.DefaultPane.BorderVisible = false;
            diagram.AxisX.GridLines.Visible = false;
            diagram.AxisX.Tickmarks.MinorVisible = false;
            diagram.AxisX.Label.Font = new Font(UiTheme.PrimaryFontFamily, 8.5F, FontStyle.Regular);
            diagram.AxisX.Label.TextColor = UiTheme.TextSecondary;

            diagram.AxisY.GridLines.Visible = true;
            diagram.AxisY.GridLines.Color = ColorTranslator.FromHtml("#EEF2F6");
            diagram.AxisY.Tickmarks.MinorVisible = false;
            diagram.AxisY.Label.Font = new Font(UiTheme.PrimaryFontFamily, 8.25F, FontStyle.Regular);
            diagram.AxisY.Label.TextColor = UiTheme.TextMuted;
            diagram.AxisY.Label.TextPattern = "₺{V:N0}";
        }

        return chart;
    }

    private PanelControl BuildBottomGridCard()
    {
        var card = UiTheme.CreateCard(new Padding(0));
        card.Dock = DockStyle.Fill;

        var headerStrip = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 38,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(16, 8, 16, 4)
        };
        headerStrip.LookAndFeel.UseDefaultLookAndFeel = false;
        headerStrip.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.Flat;
        headerStrip.Appearance.BackColor = UiTheme.CardBackground;
        headerStrip.Appearance.Options.UseBackColor = true;

        var lblGridTitle = new LabelControl
        {
            Text = "Kategori Bazlı Detay Kırılımı",
            Font = UiTheme.FontSectionTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        headerStrip.Controls.Add(lblGridTitle);

        _gridBreakdown = new GridControl { Dock = DockStyle.Fill };
        _gridView = new GridView(_gridBreakdown);
        _gridBreakdown.MainView = _gridView;

        UiTheme.StyleGridView(_gridView, showGroupPanel: false, showFindPanel: false, showAutoFilter: false, showFooter: true);
        ConfigureBreakdownColumns();
        _gridView.RowCellStyle += OnBreakdownCellStyle;

        card.Controls.Add(_gridBreakdown);
        card.Controls.Add(headerStrip);
        return card;
    }

    private void ConfigureBreakdownColumns()
    {
        _gridView.Columns.Clear();

        var colName = AddCol(nameof(CategoryBreakdownRowDto.CategoryName), "Kategori Adı", 160);
        colName.SummaryItem.SummaryType = SummaryItemType.Count;
        colName.SummaryItem.DisplayFormat = "Toplam {0} Kategori";

        var colType = AddCol(nameof(CategoryBreakdownRowDto.CategoryTypeLabel), "Tür", 72);
        colType.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        colType.AppearanceCell.Options.UseTextOptions = true;

        var colCnt = AddCol(nameof(CategoryBreakdownRowDto.TransactionCount), "İşlem Sayısı", 82);
        colCnt.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        colCnt.AppearanceCell.Options.UseTextOptions = true;
        colCnt.SummaryItem.SummaryType = SummaryItemType.Sum;
        colCnt.SummaryItem.DisplayFormat = "{0} İşlem";

        var colInc = AddMoneyCol(nameof(CategoryBreakdownRowDto.TotalIncome), "Toplam Gelir", "+₺{0:N2}");
        var colExp = AddMoneyCol(nameof(CategoryBreakdownRowDto.TotalExpense), "Toplam Gider", "-₺{0:N2}");
        var colNet = AddMoneyCol(nameof(CategoryBreakdownRowDto.NetAmount), "Net Durum", "₺{0:N2}");
        var colLim = AddMoneyCol(nameof(CategoryBreakdownRowDto.BudgetLimit), "Bütçe Limiti", "₺{0:N2}");
        var colRem = AddMoneyCol(nameof(CategoryBreakdownRowDto.RemainingOrOver), "Kalan / Aşım", "₺{0:N2}");

        var colStat = AddCol(nameof(CategoryBreakdownRowDto.StatusDisplay), "Durum", 105);
        colStat.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        colStat.AppearanceCell.Options.UseTextOptions = true;
    }

    private GridColumn AddCol(string field, string caption, int width)
    {
        var c = _gridView.Columns.AddVisible(field, caption);
        c.Width = width;
        return c;
    }

    private GridColumn AddMoneyCol(string field, string caption, string sumFormat)
    {
        var c = _gridView.Columns.AddVisible(field, caption);
        c.Width = 104;
        c.DisplayFormat.FormatType = FormatType.Numeric;
        c.DisplayFormat.FormatString = "₺#,##0.00";
        c.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        c.AppearanceCell.Options.UseTextOptions = true;
        c.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        c.AppearanceHeader.Options.UseTextOptions = true;
        c.SummaryItem.SummaryType = SummaryItemType.Sum;
        c.SummaryItem.DisplayFormat = sumFormat;
        return c;
    }

    private void OnBreakdownCellStyle(object sender, RowCellStyleEventArgs e)
    {
        if (e.RowHandle < 0 || _gridView.GetRow(e.RowHandle) is not CategoryBreakdownRowDto row)
            return;

        if (e.Column.FieldName == nameof(CategoryBreakdownRowDto.TotalIncome) && row.TotalIncome > 0)
        {
            e.Appearance.ForeColor = UiTheme.IncomeGreen;
            e.Appearance.Font = UiTheme.FontBold;
        }
        else if (e.Column.FieldName == nameof(CategoryBreakdownRowDto.TotalExpense) && row.TotalExpense > 0)
        {
            e.Appearance.ForeColor = UiTheme.ExpenseRed;
            e.Appearance.Font = UiTheme.FontBold;
        }
        else if (e.Column.FieldName == nameof(CategoryBreakdownRowDto.NetAmount))
        {
            e.Appearance.Font = UiTheme.FontBold;
            e.Appearance.ForeColor = row.NetAmount >= 0 ? UiTheme.IncomeGreen : UiTheme.ExpenseRed;
        }
        else if (e.Column.FieldName == nameof(CategoryBreakdownRowDto.RemainingOrOver) && row.BudgetLimit > 0)
        {
            e.Appearance.Font = UiTheme.FontBold;
            e.Appearance.ForeColor = row.RemainingOrOver >= 0 ? UiTheme.IncomeGreen : UiTheme.ExpenseRed;
        }
        else if (e.Column.FieldName == nameof(CategoryBreakdownRowDto.StatusDisplay))
        {
            if (row.StatusDisplay.StartsWith("Aşım", StringComparison.Ordinal))
            {
                e.Appearance.BackColor = UiTheme.ExpenseSoftBg;
                e.Appearance.ForeColor = UiTheme.ExpenseRed;
                e.Appearance.Font = UiTheme.FontBold;
            }
            else if (row.StatusDisplay == "Sınırda")
            {
                e.Appearance.BackColor = UiTheme.WarningSoftBg;
                e.Appearance.ForeColor = UiTheme.WarningDarkText;
                e.Appearance.Font = UiTheme.FontBold;
            }
            else if (row.StatusDisplay == "Normal")
            {
                e.Appearance.BackColor = UiTheme.IncomeSoftBg;
                e.Appearance.ForeColor = UiTheme.IncomeGreen;
                e.Appearance.Font = UiTheme.FontBold;
            }
        }
    }

    public async Task RefreshDataAsync()
    {
        try
        {
            var start = _dtStart.DateTime.Date;
            var end = _dtEnd.DateTime.Date;
            if (end < start)
            {
                end = start;
                _dtEnd.DateTime = end;
            }

            int? accId = _lkpAccount.EditValue as int?;
            int? catId = _lkpCategory.EditValue as int?;
            bool needLookups = !_lookupsLoaded;

            var payload = await Task.Run(async () =>
            {
                List<LookupOpt>? accOpts = null;
                List<LookupOpt>? catOpts = null;
                if (needLookups)
                {
                    using var scope = FinanceServiceScope.Create();
                    var accs = await scope.Accounts.GetAccountsAsync(onlyActive: false).ConfigureAwait(false);
                    var cats = await scope.Categories.GetCategoriesAsync(onlyActive: false).ConfigureAwait(false);
                    accOpts = new List<LookupOpt> { new(null, "Tüm Hesaplar") };
                    accOpts.AddRange(accs.Select(a => new LookupOpt(a.Id, a.Name)));
                    catOpts = new List<LookupOpt> { new(null, "Tüm Kategoriler") };
                    catOpts.AddRange(cats.Select(c => new LookupOpt(c.Id, c.Name)));
                }

                var report = await UiDataBridge.GetAnalyticsReportAsync(start, end, accId, catId).ConfigureAwait(false);
                return (accOpts, catOpts, report);
            });

            if (payload.accOpts is not null && payload.catOpts is not null)
            {
                BindOptLookup(_lkpAccount, payload.accOpts, accId);
                BindOptLookup(_lkpCategory, payload.catOpts, catId);
                _lookupsLoaded = true;
            }

            RenderKpiCards(payload.report);
            BindTrendChart(payload.report);
            RenderBudgetComparison(payload.report.BudgetComparisons);

            _gridView.BeginDataUpdate();
            try
            {
                _gridBreakdown.DataSource = payload.report.CategoryRows;
            }
            finally
            {
                _gridView.EndDataUpdate();
            }
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Analiz ve rapor verileri yüklenemedi:\n{ex.Message}");
        }
    }

    private static void BindOptLookup(LookUpEdit lkp, List<LookupOpt> opts, int? selected)
    {
        lkp.Properties.DataSource = opts;
        lkp.Properties.DisplayMember = nameof(LookupOpt.Name);
        lkp.Properties.ValueMember = nameof(LookupOpt.Id);
        lkp.Properties.Columns.Clear();
        lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(LookupOpt.Name), "Filtre"));
        lkp.EditValue = selected;
    }

    private void RenderKpiCards(AnalyticsReportDataDto r)
    {
        int savBar = (int)Math.Clamp(Math.Round(Math.Max(0m, r.SavingsRatePercent)), 0, 100);
        string savColor = r.SavingsRatePercent >= 0 ? "#16A34A" : "#DC2626";

        _kpiRowHtml.HtmlTemplate.Template =
            $"""
            <div class="kpi-row">
                <div class="kpi-col">
                    <div class="kpi-card">
                        <div class="k-top">
                            <span class="k-lbl">TASARRUF ORANI</span>
                            <span class="k-badge b-indigo">Net: {(r.NetFlow >= 0 ? "+" : "")}₺{r.NetFlow:N0}</span>
                        </div>
                        <div class="k-val" style="color:{savColor};">%{r.SavingsRatePercent:N1}</div>
                        <div class="k-track">
                            <div class="k-fill" style="width:{savBar}%; background-color:{savColor};"></div>
                        </div>
                    </div>
                </div>
                <div class="kpi-col">
                    <div class="kpi-card">
                        <div class="k-top">
                            <span class="k-lbl">GÜNLÜK ORTALAMA HARCAMA</span>
                            <span class="k-badge b-slate">{r.DaySpan} Gün</span>
                        </div>
                        <div class="k-val">₺{r.DailyAverageExpense:N2}<span class="per"> / gün</span></div>
                        <div class="k-sub">Toplam Dönem Gideri: <b>₺{r.TotalExpense:N2}</b></div>
                    </div>
                </div>
                <div class="kpi-col">
                    <div class="kpi-card">
                        <div class="k-top">
                            <span class="k-lbl">EN YÜKSEK HARCAMA</span>
                            <span class="k-badge b-red">₺{r.TopExpenseAmount:N2}</span>
                        </div>
                        <div class="k-title">{UiTheme.HtmlEncode(r.TopExpenseTitle)}</div>
                        <div class="k-sub">{UiTheme.HtmlEncode(r.TopExpenseSub)}</div>
                    </div>
                </div>
            </div>
            """;
    }

    private void BindTrendChart(AnalyticsReportDataDto r)
    {
        // Üst özet etiketlerini grafikte çizilen aynı TrendSeries verisinden hesapla (birebir senkron)
        decimal trendIncome = r.TrendSeries.Sum(pt => pt.TotalIncome);
        decimal trendExpense = r.TrendSeries.Sum(pt => pt.TotalExpense);
        decimal trendNet = trendIncome - trendExpense;

        bool isCategoryFiltered = _lkpCategory.EditValue is int;
        string selectedCatName = _lkpCategory.Text?.Trim() ?? string.Empty;
        bool isExpenseOnlyCategory = isCategoryFiltered && trendIncome == 0m;
        bool isIncomeOnlyCategory = isCategoryFiltered && trendExpense == 0m && trendIncome > 0m;

        if (isExpenseOnlyCategory)
        {
            _lblChartTitle.Text = $"{selectedCatName} — Aylık Harcama Trendi";
            _lblChartTotals.Text = $"<color=#DC2626><b>6 Aylık Toplam Gider: ₺{trendExpense:N0}</b></color>";
        }
        else if (isIncomeOnlyCategory)
        {
            _lblChartTitle.Text = $"{selectedCatName} — Aylık Gelir Trendi";
            _lblChartTotals.Text = $"<color=#16A34A><b>6 Aylık Toplam Gelir: +₺{trendIncome:N0}</b></color>";
        }
        else
        {
            _lblChartTitle.Text = "Aylık Gelir - Gider & Net Akış Trendi";
            _lblChartTotals.Text =
                $"<color=#16A34A><b>Gelir: +₺{trendIncome:N0}</b></color>   " +
                $"<color=#DC2626><b>Gider: -₺{trendExpense:N0}</b></color>   " +
                $"<color=#4F46E5><b>Net: {(trendNet >= 0 ? "+" : "")}₺{trendNet:N0}</b></color>";
        }

        _trendChart.BeginInit();
        try
        {
            _seriesIncomeBar.Visible = !isExpenseOnlyCategory;
            _seriesExpenseBar.Visible = !isIncomeOnlyCategory;
            _seriesNetSpline.Visible = !isExpenseOnlyCategory && !isIncomeOnlyCategory;

            _seriesExpenseBar.LabelsVisibility = isExpenseOnlyCategory ? DefaultBoolean.True : DefaultBoolean.False;
            _seriesIncomeBar.LabelsVisibility = isIncomeOnlyCategory ? DefaultBoolean.True : DefaultBoolean.False;

            _seriesIncomeBar.Points.BeginUpdate();
            _seriesExpenseBar.Points.BeginUpdate();
            _seriesNetSpline.Points.BeginUpdate();

            _seriesIncomeBar.Points.Clear();
            _seriesExpenseBar.Points.Clear();
            _seriesNetSpline.Points.Clear();

            foreach (var pt in r.TrendSeries)
            {
                _seriesIncomeBar.Points.Add(new SeriesPoint(pt.PeriodLabel, pt.TotalIncome));
                _seriesExpenseBar.Points.Add(new SeriesPoint(pt.PeriodLabel, pt.TotalExpense));
                _seriesNetSpline.Points.Add(new SeriesPoint(pt.PeriodLabel, pt.NetFlow));
            }

            _seriesNetSpline.Points.EndUpdate();
            _seriesExpenseBar.Points.EndUpdate();
            _seriesIncomeBar.Points.EndUpdate();
        }
        finally
        {
            _trendChart.EndInit();
        }
    }

    private void RenderBudgetComparison(List<BudgetStatusSummary> budgets)
    {
        var sb = new StringBuilder();
        sb.Append(
            """
            <div class="bc-head">
                <div class="bc-title">Limit vs. Gerçekleşen Bütçe Kıyası</div>
                <div class="bc-sub">Bitiş ayındaki kategori bütçe dolulukları</div>
            </div>
            <div class="bc-list">
            """);

        if (budgets.Count == 0)
        {
            sb.Append("""<div class="empty">Seçili dönem için bütçe limiti bulunmuyor.</div>""");
        }
        else
        {
            foreach (var b in budgets.Take(6))
            {
                int w = b.SpentAmount <= 0 || b.UsagePercentage <= 0
                    ? 0
                    : (int)Math.Clamp(Math.Round(b.UsagePercentage), 3, 100);
                string color = b.UsagePercentage > 100m
                    ? "#DC2626"
                    : b.UsagePercentage >= 80m
                        ? "#F59E0B"
                        : "#4F46E5";
                string fillHtml = w > 0
                    ? $"""<div class="bc-fill" style="width:{w}%; background-color:{color};"></div>"""
                    : string.Empty;

                sb.Append(
                    $"""
                    <div class="bc-item">
                        <div class="bc-row">
                            <span class="bc-name">{UiTheme.HtmlEncode(b.CategoryName)}</span>
                            <span class="bc-nums">₺{b.SpentAmount:N0} / ₺{b.LimitAmount:N0} (<b>%{b.UsagePercentage:N0}</b>)</span>
                        </div>
                        <div class="bc-track">
                            {fillHtml}
                        </div>
                    </div>
                    """);
            }
        }

        sb.Append("</div>");
        _budgetCompareHtml.HtmlTemplate.Template = sb.ToString();
    }

    private async void OnRangePillClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        var today = DateTime.Today;
        switch (id)
        {
            case "r_1m":
                _selectedRangeKey = "1m";
                _dtStart.DateTime = new DateTime(today.Year, today.Month, 1);
                _dtEnd.DateTime = today;
                break;
            case "r_3m":
                _selectedRangeKey = "3m";
                _dtStart.DateTime = new DateTime(today.Year, today.Month, 1).AddMonths(-2);
                _dtEnd.DateTime = today;
                break;
            case "r_6m":
                _selectedRangeKey = "6m";
                _dtStart.DateTime = new DateTime(today.Year, today.Month, 1).AddMonths(-5);
                _dtEnd.DateTime = today;
                break;
            case "r_1y":
                _selectedRangeKey = "1y";
                _dtStart.DateTime = new DateTime(today.Year, 1, 1);
                _dtEnd.DateTime = today;
                break;
            case "r_custom":
                _selectedRangeKey = "custom";
                RenderPeriodPills();
                _dtStart.Focus();
                return;
            default:
                return;
        }

        RenderPeriodPills();
        await RefreshDataAsync();
    }

    private void RenderPeriodPills()
    {
        string Cls(string key) => _selectedRangeKey == key ? "rpill r-active" : "rpill";
        _periodPillsHtml.HtmlTemplate.Template =
            $"""
            <div class="r-wrap">
                <div id="r_1m" class="{Cls("1m")}">Bu Ay</div>
                <div id="r_3m" class="{Cls("3m")}">Son 3 Ay</div>
                <div id="r_6m" class="{Cls("6m")}">Son 6 Ay</div>
                <div id="r_1y" class="{Cls("1y")}">Bu Yıl</div>
                <div id="r_custom" class="{Cls("custom")}">Özel Tarih</div>
            </div>
            """;
    }

    private void ExportReport(bool asPdf)
    {
        using var sfd = new SaveFileDialog
        {
            Title = asPdf ? "PDF Finansal Analiz Raporu Üret" : "Excel Analiz Tablosu Dışa Aktar",
            Filter = asPdf ? "PDF Belgesi (*.pdf)|*.pdf" : "Excel Çalışma Kitabı (*.xlsx)|*.xlsx",
            FileName = $"Finans_Analiz_Raporu_{DateTime.Today:yyyyMMdd}"
        };

        if (sfd.ShowDialog(FindForm()) != DialogResult.OK)
            return;

        try
        {
            if (asPdf)
                _gridBreakdown.ExportToPdf(sfd.FileName);
            else
                _gridBreakdown.ExportToXlsx(sfd.FileName);

            UiTheme.ShowInfo(
                FindForm(),
                $"Kategori bazlı analiz raporu başarıyla oluşturuldu:\n{sfd.FileName}",
                "Rapor Hazır");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Rapor üretilirken hata oluştu:\n{ex.Message}");
        }
    }

    private const string RangePillsCss = """
        .r-wrap {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            align-items: center;
            gap: 5px;
            height: 100%;
        }
        .rpill {
            padding: 5px 10px;
            border-radius: 9px;
            background-color: #F8FAFC;
            border: 1px solid #E2E8F0;
            color: #475569;
            font-size: 8.3pt;
            font-weight: bold;
            cursor: pointer;
            white-space: nowrap;
        }
        .rpill:hover { background-color: #F1F5F9; }
        .r-active {
            background-color: #EEF2FF;
            border-color: #4F46E5;
            color: #4F46E5;
        }
        """;

    private const string KpiCardsCss = """
        .kpi-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            width: 100%;
            height: 100%;
        }
        .kpi-col {
            width: 32.3%;
            padding: 0;
            border: 0;
        }
        .kpi-card {
            height: 86px;
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 13px;
            padding: 12px 16px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
        }
        .k-top {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
        }
        .k-lbl { font-size: 8pt; font-weight: bold; color: #64748B; }
        .k-badge {
            font-size: 8pt;
            font-weight: bold;
            padding: 2px 8px;
            border-radius: 9px;
        }
        .b-indigo { background-color: #EEF2FF; color: #4F46E5; }
        .b-slate { background-color: #F1F5F9; color: #475569; }
        .b-red { background-color: #FEE2E2; color: #DC2626; }
        .k-val { font-size: 16pt; font-weight: bold; color: #0F172A; }
        .k-title { font-size: 10.5pt; font-weight: bold; color: #0F172A; }
        .per { font-size: 8.5pt; font-weight: normal; color: #64748B; }
        .k-sub { font-size: 8.1pt; color: #64748B; }
        .k-track {
            height: 7px;
            background-color: #EEF2F6;
            border-radius: 4px;
        }
        .k-fill { height: 7px; border-radius: 4px; }
        """;

    private const string BudgetCompareCss = """
        .bc-head { margin-bottom: 10px; }
        .bc-title { font-size: 10.5pt; font-weight: bold; color: #0F172A; }
        .bc-sub { font-size: 8pt; color: #64748B; margin-top: 1px; }
        .bc-list {
            display: flex;
            flex-direction: column;
            gap: 9px;
            overflow: auto;
        }
        .bc-item {
            display: flex;
            flex-direction: column;
            gap: 4px;
        }
        .bc-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            font-size: 8.5pt;
        }
        .bc-name { font-weight: bold; color: #0F172A; }
        .bc-nums { color: #64748B; }
        .bc-track {
            height: 8px;
            background-color: #EEF2F6;
            border-radius: 4px;
        }
        .bc-fill { height: 8px; border-radius: 4px; }
        .empty { color: #94A3B8; font-size: 8.8pt; padding-top: 10px; }
        """;
}
