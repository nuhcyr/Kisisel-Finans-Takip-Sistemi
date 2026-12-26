using System.Text;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Controls;

/// <summary>
/// Genel Durum ekranının sağ tarafında sabit duran "Hızlı İşlem Ekle" kartı.
/// Gider / Gelir / Transfer sekmeleri, tutar, açıklama, kategori chip'leri, hesap/tarih,
/// kaydet aksiyonu ve "Son Hızlı Eklenenler" akışını içerir.
/// </summary>
public sealed class QuickTransactionPanel : XtraUserControl
{
    private readonly Func<BudgetStatusSummary?, Task> _onSavedAsync;

    private TransactionType _activeMode = TransactionType.Expense;
    private List<Account> _accounts = new();
    private List<Category> _expenseCategories = new();
    private List<Category> _incomeCategories = new();
    private int? _selectedCategoryId;

    private HtmlContentControl _tabsHtml = null!;
    private SpinEdit _spnAmount = null!;
    private TextEdit _txtDescription = null!;
    private LabelControl _lblDynamicSlot = null!;
    private PanelControl _dynamicSlotHost = null!;
    private HtmlContentControl _chipsHtml = null!;
    private LookUpEdit _lkpTargetAccount = null!;
    private LookUpEdit _lkpSourceAccount = null!;
    private DateEdit _dtDate = null!;
    private CheckEdit _chkRecurring = null!;
    private SimpleButton _btnSave = null!;
    private HtmlContentControl _recentHtml = null!;

    public QuickTransactionPanel(Func<BudgetStatusSummary?, Task> onSavedAsync)
    {
        _onSavedAsync = onSavedAsync;
        BuildUi();
    }

    private void BuildUi()
    {
        SuspendLayout();

        BackColor = UiTheme.CanvasBackground;
        var card = UiTheme.CreateCard(new Padding(16, 14, 16, 14));
        card.Dock = DockStyle.Fill;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 52F));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 48F));

        // Row 0: Başlık
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 30F));
        // Row 1: Gider | Gelir | Transfer sekmeleri
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 42F));
        // Row 2: Tutar etiketi
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 20F));
        // Row 3: Tutar SpinEdit
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 44F));
        // Row 4: Açıklama etiketi
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 20F));
        // Row 5: Açıklama TextEdit
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 36F));
        // Row 6: Kategori / Hedef Hesap etiketi
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 20F));
        // Row 7: Kategori Chip HTML / Hedef Hesap LookUp
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 78F));
        // Row 8: Hesap & Tarih etiketleri
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 20F));
        // Row 9: Hesap & Tarih editörleri
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 36F));
        // Row 10: Düzenli / Abonelik seçeneği
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 28F));
        // Row 11: İşlemi Kaydet butonu
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 44F));
        // Row 12: Son Hızlı Eklenenler başlığı
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 26F));
        // Row 13: Son Hızlı Eklenenler listesi
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var lblHeader = new LabelControl
        {
            Text = "Hızlı İşlem Ekle",
            Font = UiTheme.FontSectionTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        lblHeader.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        AddSpan(table, lblHeader, 0);

        _tabsHtml = UiTheme.CreateHtmlPanel(TabsCss, OnTabClicked);
        _tabsHtml.BackColor = UiTheme.CardBackground;
        _tabsHtml.Appearance.BackColor = UiTheme.CardBackground;
        AddSpan(table, _tabsHtml, 1);

        AddSpan(table, MakeFieldLabel("Tutar (₺)"), 2);

        _spnAmount = new SpinEdit { Value = 0m, Dock = DockStyle.Fill };
        _spnAmount.Properties.MinValue = 0m;
        _spnAmount.Properties.MaxValue = 100_000_000m;
        _spnAmount.Properties.Increment = 50m;
        _spnAmount.Properties.IsFloatValue = true;
        _spnAmount.Properties.DisplayFormat.FormatString = "₺ #,##0.00";
        _spnAmount.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.EditFormat.FormatString = "N2";
        _spnAmount.Properties.EditFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.Appearance.Font = new Font(UiTheme.PrimaryFontFamily, 14F, FontStyle.Bold);
        _spnAmount.Properties.Appearance.ForeColor = UiTheme.TextPrimary;
        _spnAmount.Properties.Appearance.Options.UseFont = true;
        _spnAmount.Properties.Appearance.Options.UseForeColor = true;
        _spnAmount.Margin = new Padding(0, 2, 0, 4);
        AddSpan(table, _spnAmount, 3);

        AddSpan(table, MakeFieldLabel("Açıklama / Mekan"), 4);

        _txtDescription = new TextEdit { Dock = DockStyle.Fill };
        _txtDescription.Properties.NullValuePrompt = "Örn: Starbucks, Migros, Kira...";
        _txtDescription.Properties.MaxLength = 240;
        _txtDescription.Margin = new Padding(0, 2, 0, 4);
        AddSpan(table, _txtDescription, 5);

        _lblDynamicSlot = MakeFieldLabel("Kategori Seçimi");
        AddSpan(table, _lblDynamicSlot, 6);

        _dynamicSlotHost = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Dock = DockStyle.Fill,
            Padding = new Padding(0)
        };
        _dynamicSlotHost.LookAndFeel.UseDefaultLookAndFeel = false;
        _dynamicSlotHost.LookAndFeel.Style = LookAndFeelStyle.Flat;
        _dynamicSlotHost.Appearance.BackColor = UiTheme.CardBackground;
        _dynamicSlotHost.Appearance.Options.UseBackColor = true;

        _chipsHtml = UiTheme.CreateHtmlPanel(ChipsCss, OnChipClicked);
        _chipsHtml.BackColor = UiTheme.CardBackground;
        _chipsHtml.Appearance.BackColor = UiTheme.CardBackground;

        _lkpTargetAccount = new LookUpEdit { Dock = DockStyle.Top, Visible = false };
        _lkpTargetAccount.Properties.NullText = "Hedef hesap seçiniz...";
        _lkpTargetAccount.Properties.ShowHeader = false;

        _dynamicSlotHost.Controls.Add(_chipsHtml);
        _dynamicSlotHost.Controls.Add(_lkpTargetAccount);
        AddSpan(table, _dynamicSlotHost, 7);

        var lblSource = MakeFieldLabel("Hesap");
        var lblDate = MakeFieldLabel("Tarih");
        lblDate.Margin = new Padding(6, 0, 0, 0);
        table.Controls.Add(lblSource);
        table.SetCell(lblSource, 8, 0);
        table.Controls.Add(lblDate);
        table.SetCell(lblDate, 8, 1);

        _lkpSourceAccount = new LookUpEdit { Dock = DockStyle.Fill };
        _lkpSourceAccount.Properties.NullText = "Hesap seç...";
        _lkpSourceAccount.Properties.ShowHeader = false;
        _lkpSourceAccount.Margin = new Padding(0, 2, 5, 4);

        _dtDate = new DateEdit { DateTime = DateTime.Now, Dock = DockStyle.Fill };
        _dtDate.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtDate.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.EditFormat.FormatString = "dd.MM.yyyy";
        _dtDate.Properties.EditFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.MaskSettings.Set("mask", "dd.MM.yyyy");
        _dtDate.Margin = new Padding(5, 2, 0, 4);

        table.Controls.Add(_lkpSourceAccount);
        table.SetCell(_lkpSourceAccount, 9, 0);
        table.Controls.Add(_dtDate);
        table.SetCell(_dtDate, 9, 1);

        _chkRecurring = new CheckEdit
        {
            Text = "Düzenli / Yinelenen İşlem",
            Dock = DockStyle.Fill,
            Font = UiTheme.FontSubtitle
        };
        _chkRecurring.Properties.Appearance.ForeColor = UiTheme.TextSecondary;
        _chkRecurring.Properties.Appearance.Options.UseForeColor = true;
        AddSpan(table, _chkRecurring, 10);

        _btnSave = UiTheme.CreateActionButton("İşlemi Kaydet", UiTheme.PrimaryIndigo, 200, 38);
        _btnSave.Dock = DockStyle.Fill;
        _btnSave.Margin = new Padding(0, 3, 0, 3);
        _btnSave.Click += async (_, _) => await SaveQuickTransactionAsync();
        AddSpan(table, _btnSave, 11);

        var lblRecent = new LabelControl
        {
            Text = "SON HIZLI EKLENENLER",
            Font = UiTheme.FontCardLabel,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        lblRecent.Appearance.TextOptions.VAlignment = VertAlignment.Bottom;
        AddSpan(table, lblRecent, 12);

        _recentHtml = UiTheme.CreateHtmlPanel(RecentCss);
        _recentHtml.BackColor = UiTheme.CardBackground;
        _recentHtml.Appearance.BackColor = UiTheme.CardBackground;
        _recentHtml.Margin = new Padding(0, 4, 0, 0);
        AddSpan(table, _recentHtml, 13);

        card.Controls.Add(table);
        Controls.Add(card);

        RenderTabs();
        ResumeLayout(false);
    }

    private static void AddSpan(TablePanel table, Control ctrl, int row)
    {
        table.Controls.Add(ctrl);
        table.SetCell(ctrl, row, 0);
        table.SetColumnSpan(ctrl, 2);
    }

    private static LabelControl MakeFieldLabel(string text)
    {
        var lbl = new LabelControl
        {
            Text = text,
            Font = UiTheme.FontCardLabel,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Bottom;
        return lbl;
    }

    public void BindLookupsAndRecent(
        List<Account> accounts,
        List<Category> expenseCategories,
        List<Category> incomeCategories,
        List<TransactionListItemDto> recentTransactions)
    {
        _accounts = accounts;
        _expenseCategories = expenseCategories;
        _incomeCategories = incomeCategories;

        var accItems = _accounts.Select(a => new
        {
            a.Id,
            Display = $"{a.Name} ({a.Balance:N0} {a.Currency.GetSymbol()})"
        }).ToList();

        BindLookup(_lkpSourceAccount, accItems, preserveSelection: true);
        BindLookup(_lkpTargetAccount, accItems, preserveSelection: true, preferSecond: true);

        EnsureValidSelectedCategory();
        RenderTabs();
        RenderChips();
        RenderRecentList(recentTransactions);
    }

    private static void BindLookup(LookUpEdit lkp, object dataSource, bool preserveSelection, bool preferSecond = false)
    {
        var prev = preserveSelection ? lkp.EditValue : null;
        lkp.Properties.DataSource = dataSource;
        lkp.Properties.DisplayMember = "Display";
        lkp.Properties.ValueMember = "Id";
        lkp.Properties.Columns.Clear();
        lkp.Properties.Columns.Add(new LookUpColumnInfo("Display", "Hesap"));

        if (dataSource is System.Collections.IList list && list.Count > 0)
        {
            if (prev is not null)
            {
                lkp.EditValue = prev;
                if (lkp.GetSelectedDataRow() is not null)
                    return;
            }

            var targetObj = (preferSecond && list.Count > 1) ? list[1] : list[0];
            var idProp = targetObj?.GetType().GetProperty("Id");
            lkp.EditValue = idProp?.GetValue(targetObj);
        }
    }

    private void OnTabClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        var nextMode = id switch
        {
            "tab_expense" => TransactionType.Expense,
            "tab_income" => TransactionType.Income,
            "tab_transfer" => TransactionType.Transfer,
            _ => _activeMode
        };

        if (nextMode == _activeMode)
            return;

        _activeMode = nextMode;
        _dynamicSlotHost.SuspendLayout();
        if (_activeMode == TransactionType.Transfer)
        {
            _lblDynamicSlot.Text = "Hedef Hesap";
            _chipsHtml.Visible = false;
            _lkpTargetAccount.Visible = true;
            _chkRecurring.Visible = false;
        }
        else
        {
            _lblDynamicSlot.Text = "Kategori Seçimi";
            _lkpTargetAccount.Visible = false;
            _chipsHtml.Visible = true;
            _chkRecurring.Visible = true;
            EnsureValidSelectedCategory();
            RenderChips();
        }
        _dynamicSlotHost.ResumeLayout(true);
        RenderTabs();
    }

    private void OnChipClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (id is not null && id.StartsWith("cat_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(4), out int catId))
        {
            _selectedCategoryId = catId;
            RenderChips();
        }
    }

    private void EnsureValidSelectedCategory()
    {
        var list = _activeMode == TransactionType.Income ? _incomeCategories : _expenseCategories;
        if (list.Count == 0)
        {
            _selectedCategoryId = null;
            return;
        }

        if (!_selectedCategoryId.HasValue || list.All(c => c.Id != _selectedCategoryId.Value))
        {
            _selectedCategoryId = list[0].Id;
        }
    }

    private void RenderTabs()
    {
        string expCls = _activeMode == TransactionType.Expense ? "tab active-exp" : "tab";
        string incCls = _activeMode == TransactionType.Income ? "tab active-inc" : "tab";
        string trfCls = _activeMode == TransactionType.Transfer ? "tab active-trf" : "tab";

        _tabsHtml.HtmlTemplate.Template =
            $"""
            <div class="tab-wrap">
                <div id="tab_expense" class="{expCls}">Gider</div>
                <div id="tab_income" class="{incCls}">Gelir</div>
                <div id="tab_transfer" class="{trfCls}">Transfer</div>
            </div>
            """;
    }

    private void RenderChips()
    {
        var list = _activeMode == TransactionType.Income ? _incomeCategories : _expenseCategories;
        if (list.Count == 0)
        {
            _chipsHtml.HtmlTemplate.Template = """<div class="empty">Kategori bulunamadı</div>""";
            return;
        }

        var sb = new StringBuilder();
        sb.Append("""<div class="chips">""");
        foreach (var cat in list.Take(8))
        {
            bool selected = _selectedCategoryId == cat.Id;
            string cls = selected
                ? (_activeMode == TransactionType.Income ? "chip sel-inc" : "chip sel-exp")
                : "chip";
            sb.Append($"""<div id="cat_{cat.Id}" class="{cls}">{UiTheme.HtmlEncode(cat.Name)}</div>""");
        }
        sb.Append("</div>");
        _chipsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private void RenderRecentList(List<TransactionListItemDto> recent)
    {
        if (recent.Count == 0)
        {
            _recentHtml.HtmlTemplate.Template = """<div class="empty">Henüz kayıt bulunmuyor.</div>""";
            return;
        }

        var sb = new StringBuilder();
        sb.Append("""<div class="feed">""");
        foreach (var item in recent.Take(5))
        {
            string badgeCls = item.TransactionType switch
            {
                TransactionType.Income => "dot inc-bg",
                TransactionType.Expense => "dot exp-bg",
                _ => "dot trf-bg"
            };
            string sign = item.TransactionType switch
            {
                TransactionType.Income => "+",
                TransactionType.Expense => "-",
                _ => "⇄ "
            };
            string amtCls = item.TransactionType switch
            {
                TransactionType.Income => "amt inc-txt",
                TransactionType.Expense => "amt exp-txt",
                _ => "amt trf-txt"
            };
            string glyph = item.TransactionType switch
            {
                TransactionType.Income => "↗",
                TransactionType.Expense => "↙",
                _ => "⇄"
            };

            sb.Append(
                $"""
                <div class="row">
                    <div class="{badgeCls}">{glyph}</div>
                    <div class="info">
                        <div class="title">{UiTheme.HtmlEncode(item.Description)}</div>
                        <div class="sub">{UiTheme.HtmlEncode(item.AccountName)} • {item.TransactionDate:dd MMM}</div>
                    </div>
                    <div class="{amtCls}">{sign}{item.CurrencySymbol}{item.EffectiveAmount:N2}</div>
                </div>
                """);
        }
        sb.Append("</div>");
        _recentHtml.HtmlTemplate.Template = sb.ToString();
    }

    private async Task SaveQuickTransactionAsync()
    {
        if (_spnAmount.Value <= 0)
        {
            UiTheme.ShowError(FindForm(), "Lütfen sıfırdan büyük bir tutar giriniz.");
            return;
        }

        if (_lkpSourceAccount.EditValue is not int sourceAccountId)
        {
            UiTheme.ShowError(FindForm(), "Lütfen işlem yapılacak hesabı seçiniz.");
            return;
        }

        var desc = _txtDescription.Text?.Trim();
        if (string.IsNullOrWhiteSpace(desc))
        {
            desc = _activeMode switch
            {
                TransactionType.Income => "Hızlı Gelir Kaydı",
                TransactionType.Transfer => "Hesaplar Arası Hızlı Transfer",
                _ => "Hızlı Harcama Kaydı"
            };
        }

        var txDate = _dtDate.DateTime.Date == DateTime.Today
            ? DateTime.Now
            : _dtDate.DateTime.Date.AddHours(12);
        var amount = Math.Round(_spnAmount.Value, 2);

        try
        {
            _btnSave.Enabled = false;
            TransactionOperationResult result;

            if (_activeMode == TransactionType.Transfer)
            {
                if (_lkpTargetAccount.EditValue is not int targetAccountId)
                {
                    UiTheme.ShowError(FindForm(), "Lütfen hedef hesabı seçiniz.");
                    return;
                }

                if (sourceAccountId == targetAccountId)
                {
                    UiTheme.ShowError(FindForm(), "Kaynak ve hedef hesap aynı olamaz.");
                    return;
                }

                var transfer = new TransferTransaction
                {
                    AccountId = sourceAccountId,
                    TargetAccountId = targetAccountId,
                    Amount = amount,
                    TransferFee = 0m,
                    TransactionDate = txDate,
                    Description = desc
                };

                result = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Transactions.AddTransferAsync(transfer).ConfigureAwait(false);
                });
            }
            else if (_activeMode == TransactionType.Income)
            {
                if (!_selectedCategoryId.HasValue)
                {
                    UiTheme.ShowError(FindForm(), "Lütfen bir gelir kategorisi seçiniz.");
                    return;
                }

                int catId = _selectedCategoryId.Value;
                bool isRec = _chkRecurring.Checked;
                var income = new IncomeTransaction
                {
                    AccountId = sourceAccountId,
                    CategoryId = catId,
                    Amount = amount,
                    TransactionDate = txDate,
                    Description = desc,
                    IsRecurring = isRec
                };

                result = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Transactions.AddIncomeAsync(income).ConfigureAwait(false);
                });
            }
            else
            {
                if (!_selectedCategoryId.HasValue)
                {
                    UiTheme.ShowError(FindForm(), "Lütfen bir gider kategorisi seçiniz.");
                    return;
                }

                int catId = _selectedCategoryId.Value;
                bool isRec = _chkRecurring.Checked;
                var expense = new ExpenseTransaction
                {
                    AccountId = sourceAccountId,
                    CategoryId = catId,
                    Amount = amount,
                    TransactionDate = txDate,
                    Description = desc,
                    InstallmentCount = 1,
                    ExtraFee = 0m,
                    IsEssential = true,
                    IsRecurringExpense = isRec
                };

                result = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Transactions.AddExpenseAsync(expense).ConfigureAwait(false);
                });
            }

            _spnAmount.Value = 0m;
            _txtDescription.Text = string.Empty;
            _chkRecurring.Checked = false;

            await _onSavedAsync(result.BudgetStatus);
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(FindForm(), dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Hızlı işlem kaydedilemedi:\n{ex.Message}");
        }
        finally
        {
            _btnSave.Enabled = true;
        }
    }

    private const string TabsCss = """
        .tab-wrap {
            display: flex;
            flex-direction: row;
            background-color: #F1F5F9;
            border-radius: 9px;
            padding: 3px;
            gap: 4px;
        }
        .tab {
            flex: 1 1 0;
            text-align: center;
            padding: 6px 4px;
            border-radius: 7px;
            font-size: 9.2pt;
            font-weight: bold;
            color: #64748B;
            cursor: pointer;
        }
        .tab:hover { color: #0F172A; }
        .active-exp { background-color: #DC2626; color: #FFFFFF; }
        .active-exp:hover { color: #FFFFFF; }
        .active-inc { background-color: #16A34A; color: #FFFFFF; }
        .active-inc:hover { color: #FFFFFF; }
        .active-trf { background-color: #4F46E5; color: #FFFFFF; }
        .active-trf:hover { color: #FFFFFF; }
        """;

    private const string ChipsCss = """
        .chips {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            gap: 6px;
            padding-top: 2px;
            overflow: auto;
        }
        .chip {
            padding: 5px 10px;
            border-radius: 14px;
            background-color: #F8FAFC;
            border: 1px solid #E2E8F0;
            color: #334155;
            font-size: 8.6pt;
            font-weight: bold;
            cursor: pointer;
        }
        .chip:hover { border-color: #94A3B8; background-color: #F1F5F9; }
        .sel-exp { background-color: #FEE2E2; border-color: #DC2626; color: #DC2626; }
        .sel-exp:hover { background-color: #FEE2E2; border-color: #DC2626; }
        .sel-inc { background-color: #DCFCE7; border-color: #16A34A; color: #16A34A; }
        .sel-inc:hover { background-color: #DCFCE7; border-color: #16A34A; }
        .empty { color: #94A3B8; font-size: 8.8pt; padding: 6px; }
        """;

    private const string RecentCss = """
        .feed {
            display: flex;
            flex-direction: column;
            gap: 6px;
            overflow: auto;
        }
        .row {
            display: flex;
            flex-direction: row;
            align-items: center;
            padding: 7px 8px;
            border-radius: 9px;
            background-color: #F8FAFC;
            border: 1px solid #EEF2F6;
            gap: 9px;
        }
        .dot {
            width: 28px;
            height: 28px;
            border-radius: 8px;
            text-align: center;
            padding-top: 4px;
            font-size: 9.5pt;
            font-weight: bold;
        }
        .inc-bg { background-color: #DCFCE7; color: #16A34A; }
        .exp-bg { background-color: #FEE2E2; color: #DC2626; }
        .trf-bg { background-color: #EEF2FF; color: #4F46E5; }
        .info {
            flex: 1 1 0;
            display: flex;
            flex-direction: column;
        }
        .title {
            font-size: 8.9pt;
            font-weight: bold;
            color: #0F172A;
        }
        .sub {
            font-size: 7.8pt;
            color: #64748B;
        }
        .amt {
            font-size: 8.9pt;
            font-weight: bold;
        }
        .inc-txt { color: #16A34A; }
        .exp-txt { color: #DC2626; }
        .trf-txt { color: #4F46E5; }
        .empty { color: #94A3B8; font-size: 8.8pt; padding: 8px 0; }
        """;
}
