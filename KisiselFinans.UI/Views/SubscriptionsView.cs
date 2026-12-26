using System.Globalization;
using System.Text;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Core.Models;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Services;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 4. Abonelikler ve Düzenli Ödemeler Ekranı (abonelik ödemeler.jpeg birebir eşleşmesi):
/// - Düz tablo yerine 2 sütunlu modern kart/Tile görünümü (aylık tutar, yenileme tarihi, ödeme hesabı,
///   etkileşimli aktif/pasif Toggle anahtarı ve silme aksiyonu).
/// - Sol üstte 3 metrikli özet şeridi (Toplam Aylık Yük, Aktif Sayısı, Sıradaki Ödeme Tarihi).
/// - Sağda sabit "Yeni Abonelik Ekle" form kartı.
/// </summary>
public sealed class SubscriptionsView : XtraUserControl, IModuleView
{
    private readonly Action<BudgetStatusSummary> _showBudgetAlert;
    private readonly Action _notifyDataMutated;

    private HtmlContentControl _summaryHtml = null!;
    private HtmlContentControl _cardsHtml = null!;

    private TextEdit _txtServiceName = null!;
    private LookUpEdit _lkpCategory = null!;
    private LookUpEdit _lkpAccount = null!;
    private SpinEdit _spnAmount = null!;
    private HtmlContentControl _cyclePillsHtml = null!;
    private DateEdit _dtNextDate = null!;
    private ToggleSwitch _tglAutoPay = null!;
    private SimpleButton _btnSave = null!;

    private string _selectedCycle = "Aylık";
    private List<SubscriptionCardDto> _subscriptions = new();

    public string ModuleTitle => "Abonelikler ve Düzenli Ödemeler";
    public string ModuleSubtitle => "Dijital aboneliklerinizi, faturalarınızı ve sabit aylık ödemelerinizi kart görünümünde yönetin";

    public SubscriptionsView(Action<BudgetStatusSummary> showBudgetAlert, Action notifyDataMutated)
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
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 62F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var header = BuildHeaderBar();

        var split = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 64F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 16F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 36F));
        split.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var leftPane = BuildLeftSubscriptionsPane();
        var rightPane = BuildRightAddFormCard();

        split.Controls.Add(leftPane);
        split.SetCell(leftPane, 0, 0);
        split.Controls.Add(rightPane);
        split.SetCell(rightPane, 0, 2);

        root.Controls.Add(header);
        root.SetCell(header, 0, 0);
        root.Controls.Add(split);
        root.SetCell(split, 2, 0);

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

        var btnAddModal = UiTheme.CreateActionButton("+ Yeni Abonelik Ekle", UiTheme.PrimaryIndigo, 174, 36);
        btnAddModal.Margin = new Padding(0, 10, 0, 0);
        btnAddModal.Click += (_, _) => _txtServiceName.Focus();

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(btnAddModal);
        bar.SetCell(btnAddModal, 0, 1);
        bar.SetRowSpan(btnAddModal, 2);

        return bar;
    }

    private TablePanel BuildLeftSubscriptionsPane()
    {
        var left = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        left.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        left.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 104F));
        left.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 14F));
        left.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var summaryCard = UiTheme.CreateCard(new Padding(16, 12, 16, 12));
        summaryCard.Dock = DockStyle.Fill;
        _summaryHtml = UiTheme.CreateHtmlPanel(SummaryCss);
        _summaryHtml.BackColor = UiTheme.CardBackground;
        _summaryHtml.Appearance.BackColor = UiTheme.CardBackground;
        summaryCard.Controls.Add(_summaryHtml);

        var listCard = UiTheme.CreateCard(new Padding(16, 14, 16, 14));
        listCard.Dock = DockStyle.Fill;
        _cardsHtml = UiTheme.CreateHtmlPanel(SubscriptionCardsCss, OnSubscriptionCardAction);
        _cardsHtml.BackColor = UiTheme.CardBackground;
        _cardsHtml.Appearance.BackColor = UiTheme.CardBackground;
        listCard.Controls.Add(_cardsHtml);

        left.Controls.Add(summaryCard);
        left.SetCell(summaryCard, 0, 0);
        left.Controls.Add(listCard);
        left.SetCell(listCard, 2, 0);

        return left;
    }

    private PanelControl BuildRightAddFormCard()
    {
        var card = UiTheme.CreateCard(new Padding(18, 16, 18, 16));
        card.Dock = DockStyle.Fill;

        var tbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int r = 0;
        void AddRow(Control ctrl, float height)
        {
            tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, height));
            ctrl.Dock = DockStyle.Fill;
            tbl.Controls.Add(ctrl);
            tbl.SetCell(ctrl, r++, 0);
        }

        var lblHeader = new LabelControl
        {
            Text = "Yeni Abonelik Ekle",
            Font = UiTheme.FontSectionTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        var lblSub = new LabelControl
        {
            Text = "Düzenli ödemenizi kaydedin ve aylık bütçeye bağlayın",
            Font = UiTheme.FontSubtitle,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        AddRow(lblHeader, 24F);
        AddRow(lblSub, 22F);

        AddRow(MakeLabel("Hizmet / Abonelik Adı *"), 22F);
        _txtServiceName = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtServiceName.Properties.NullValuePrompt = "Örn: Netflix, Spotify, Türk Telekom Fiber...";
        _txtServiceName.Properties.MaxLength = 140;
        AddRow(_txtServiceName, 36F);

        AddRow(MakeLabel("Gider Kategorisi *"), 22F);
        _lkpCategory = new LookUpEdit { Margin = new Padding(0, 2, 0, 4) };
        _lkpCategory.Properties.NullText = "Kategori seçiniz...";
        _lkpCategory.Properties.ShowHeader = false;
        AddRow(_lkpCategory, 36F);

        AddRow(MakeLabel("Ödeme Hesabı / Kart *"), 22F);
        _lkpAccount = new LookUpEdit { Margin = new Padding(0, 2, 0, 4) };
        _lkpAccount.Properties.NullText = "Hesap seçiniz...";
        _lkpAccount.Properties.ShowHeader = false;
        AddRow(_lkpAccount, 36F);

        AddRow(MakeLabel("Abonelik Tutarı (₺) *"), 22F);
        _spnAmount = new SpinEdit { Value = 0m, Margin = new Padding(0, 2, 0, 4) };
        _spnAmount.Properties.MinValue = 0m;
        _spnAmount.Properties.MaxValue = 10_000_000m;
        _spnAmount.Properties.Increment = 50m;
        _spnAmount.Properties.DisplayFormat.FormatString = "₺ #,##0.00";
        _spnAmount.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.EditFormat.FormatString = "N2";
        _spnAmount.Properties.EditFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.Appearance.Font = UiTheme.FontBold;
        _spnAmount.Properties.Appearance.Options.UseFont = true;
        AddRow(_spnAmount, 36F);

        AddRow(MakeLabel("Yinelenme Sıklığı"), 22F);
        _cyclePillsHtml = UiTheme.CreateHtmlPanel(CyclePillsCss, OnCycleClicked);
        _cyclePillsHtml.BackColor = UiTheme.CardBackground;
        _cyclePillsHtml.Appearance.BackColor = UiTheme.CardBackground;
        AddRow(_cyclePillsHtml, 40F);

        AddRow(MakeLabel("Sıradaki / İlk Ödeme Tarihi"), 22F);
        _dtNextDate = new DateEdit { DateTime = DateTime.Today, Margin = new Padding(0, 2, 0, 4) };
        _dtNextDate.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtNextDate.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtNextDate.Properties.EditFormat.FormatString = "dd.MM.yyyy";
        _dtNextDate.Properties.EditFormat.FormatType = FormatType.DateTime;
        _dtNextDate.Properties.MaskSettings.Set("mask", "dd.MM.yyyy");
        AddRow(_dtNextDate, 36F);

        var autoPayRow = new TablePanel { BackColor = UiTheme.CardBackground };
        autoPayRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        autoPayRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 96F));
        autoPayRow.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var lblAuto = new LabelControl
        {
            Text = "Otomatik Ödeme Talimatı Var",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        lblAuto.Appearance.TextOptions.VAlignment = VertAlignment.Center;

        _tglAutoPay = new ToggleSwitch { IsOn = true, Dock = DockStyle.Fill };
        _tglAutoPay.Properties.OnText = "Var";
        _tglAutoPay.Properties.OffText = "Yok";
        _tglAutoPay.Properties.ShowText = false;
        _tglAutoPay.Properties.GlyphAlignment = HorzAlignment.Far;

        autoPayRow.Controls.Add(lblAuto);
        autoPayRow.SetCell(lblAuto, 0, 0);
        autoPayRow.Controls.Add(_tglAutoPay);
        autoPayRow.SetCell(_tglAutoPay, 0, 1);
        AddRow(autoPayRow, 38F);

        _btnSave = UiTheme.CreateActionButton("Aboneliği Kaydet", UiTheme.PrimaryIndigo, 200, 42);
        _btnSave.Margin = new Padding(0, 8, 0, 4);
        _btnSave.Click += async (_, _) => await SaveSubscriptionAsync();
        AddRow(_btnSave, 52F);

        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        card.Controls.Add(tbl);
        RenderCyclePills();
        return card;
    }

    private static LabelControl MakeLabel(string text)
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

    public async Task RefreshDataAsync()
    {
        try
        {
            var data = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                var accounts = await scope.Accounts.GetAccountsAsync(onlyActive: true).ConfigureAwait(false);
                var categories = await scope.Categories.GetCategoriesAsync(CategoryType.Expense, onlyActive: true).ConfigureAwait(false);
                var subs = await UiDataBridge.GetSubscriptionCardsAsync().ConfigureAwait(false);
                return (accounts, categories, subs);
            });

            _subscriptions = data.subs;

            BindLookups(data.accounts, data.categories);
            RenderSummaryAndCards();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Abonelikler yüklenirken hata oluştu:\n{ex.Message}");
        }
    }

    private void BindLookups(List<Account> accounts, List<Category> categories)
    {
        var prevAcc = _lkpAccount.EditValue as int?;
        var accItems = accounts.Select(a => new
        {
            a.Id,
            Display = $"{a.Name} ({a.Balance:N0} {a.Currency.GetSymbol()})"
        }).ToList();

        _lkpAccount.Properties.DataSource = accItems;
        _lkpAccount.Properties.DisplayMember = "Display";
        _lkpAccount.Properties.ValueMember = "Id";
        _lkpAccount.Properties.Columns.Clear();
        _lkpAccount.Properties.Columns.Add(new LookUpColumnInfo("Display", "Hesap"));
        _lkpAccount.EditValue = (prevAcc.HasValue && accItems.Any(a => a.Id == prevAcc.Value))
            ? prevAcc.Value
            : accItems.FirstOrDefault()?.Id;

        var prevCat = _lkpCategory.EditValue as int?;
        _lkpCategory.Properties.DataSource = categories;
        _lkpCategory.Properties.DisplayMember = nameof(Category.Name);
        _lkpCategory.Properties.ValueMember = nameof(Category.Id);
        _lkpCategory.Properties.Columns.Clear();
        _lkpCategory.Properties.Columns.Add(new LookUpColumnInfo(nameof(Category.Name), "Kategori"));

        if (prevCat.HasValue && categories.Any(c => c.Id == prevCat.Value))
        {
            _lkpCategory.EditValue = prevCat.Value;
        }
        else
        {
            var subCat = categories.FirstOrDefault(c =>
                c.Name.Contains("Abonelik", StringComparison.OrdinalIgnoreCase) ||
                c.Name.Contains("Fatura", StringComparison.OrdinalIgnoreCase));
            _lkpCategory.EditValue = subCat?.Id ?? categories.FirstOrDefault()?.Id;
        }
    }

    private void RenderSummaryAndCards()
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var activeList = _subscriptions.Where(s => s.IsActive).ToList();
        var monthlyTotal = activeList.Sum(s => s.MonthlyEquivalent);
        var nextDate = activeList.OrderBy(s => s.NextRenewalDate).Select(s => (DateTime?)s.NextRenewalDate.Date).FirstOrDefault();
        var sameDayPayments = nextDate.HasValue
            ? activeList.Where(s => s.NextRenewalDate.Date == nextDate.Value).ToList()
            : new List<SubscriptionCardDto>();

        string nextTitle = nextDate.HasValue
            ? nextDate.Value.ToString("dd MMMM", tr)
            : "Yok";
        string nextSub;
        if (sameDayPayments.Count == 0)
        {
            nextSub = "Yaklaşan ödeme bulunmuyor";
        }
        else if (sameDayPayments.Count == 1)
        {
            var p = sameDayPayments[0];
            nextSub = $"{p.Title} (₺{p.RawAmount:N2})";
        }
        else
        {
            var names = string.Join(", ", sameDayPayments.Take(2).Select(p => p.Title));
            if (sameDayPayments.Count > 2)
                names += $" +{sameDayPayments.Count - 2}";
            var dayTotal = sameDayPayments.Sum(p => p.RawAmount);
            nextSub = $"{sameDayPayments.Count} ödeme ({names}) • ₺{dayTotal:N2}";
        }

        _summaryHtml.HtmlTemplate.Template =
            $"""
            <div class="sum-row">
                <div class="sum-item">
                    <div class="sum-lbl">TOPLAM AYLIK ABONELİK</div>
                    <div class="sum-val indigo">₺{monthlyTotal:N2}<span class="per">/Ay</span></div>
                </div>
                <div class="v-sep"></div>
                <div class="sum-item">
                    <div class="sum-lbl">AKTİF HİZMET SAYISI</div>
                    <div class="sum-val green">{activeList.Count} Aktif <span class="per">/ {_subscriptions.Count} Kayıt</span></div>
                </div>
                <div class="v-sep"></div>
                <div class="sum-item">
                    <div class="sum-lbl">SIRADAKİ ÖDEME TARİHİ</div>
                    <div class="sum-val">{UiTheme.HtmlEncode(nextTitle)}</div>
                    <div class="sum-sub">{UiTheme.HtmlEncode(nextSub)}</div>
                </div>
            </div>
            """;

        var sb = new StringBuilder();
        sb.Append(
            """
            <div class="list-head">
                <div class="lh-title">Kayıtlı Abonelik & Düzenli Ödeme Kartları</div>
                <div class="lh-sub">Anahtara tıklayarak aboneliği aktif/pasif yapabilirsiniz</div>
            </div>
            <div class="grid-scroll">
            """);

        if (_subscriptions.Count == 0)
        {
            sb.Append("""<div class="empty">Henüz abonelik veya düzenli ödeme eklenmedi. Sağ panelden yeni abonelik ekleyebilirsiniz.</div>""");
        }
        else
        {
            for (int i = 0; i < _subscriptions.Count; i += 2)
            {
                sb.Append("""<div class="pair">""");
                sb.Append("""<div class="col-2">""");
                AppendSubscriptionCard(sb, _subscriptions[i], tr);
                sb.Append("</div>");
                sb.Append("""<div class="col-2">""");
                if (i + 1 < _subscriptions.Count)
                    AppendSubscriptionCard(sb, _subscriptions[i + 1], tr);
                sb.Append("</div>");
                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
        _cardsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private static void AppendSubscriptionCard(StringBuilder sb, SubscriptionCardDto s, CultureInfo tr)
    {
        string initial = string.IsNullOrWhiteSpace(s.Title) ? "A" : s.Title.Trim()[..1].ToUpper(tr);
        string brandHex = UiDataBridge.GetBrandColor(s.Title);
        string cardCls = s.IsActive ? "sub-card" : "sub-card sub-muted";
        string swCls = s.IsActive ? "sw sw-on" : "sw sw-off";
        string swDotCls = s.IsActive ? "sw-dot dot-right" : "sw-dot dot-left";
        string statusCls = s.IsActive ? "st-pill st-on" : "st-pill st-off";
        string statusTxt = s.IsActive ? "● Aktif" : "○ Pasif";
        string autoTxt = s.HasAutoPay ? "Otomatik Ödeme" : "Manuel";

        sb.Append(
            $"""
            <div class="{cardCls}">
                <div class="sc-top">
                    <div class="sc-badge" style="background-color:{brandHex};">{UiTheme.HtmlEncode(initial)}</div>
                    <div class="sc-meta">
                        <div class="sc-title">{UiTheme.HtmlEncode(s.Title)}</div>
                        <div class="sc-cat">{UiTheme.HtmlEncode(s.CategoryName)} • {UiTheme.HtmlEncode(s.BillingCycle)}</div>
                    </div>
                    <div id="toggle_{s.TransactionId}" class="{swCls}">
                        <div id="toggle_{s.TransactionId}" class="{swDotCls}"></div>
                    </div>
                </div>
                <div class="sc-mid">
                    <div>
                        <div class="sc-price">₺{s.MonthlyEquivalent:N2}<span class="per">/Ay</span></div>
                        <div class="sc-acc">{UiTheme.HtmlEncode(s.AccountName)} • {autoTxt}</div>
                    </div>
                    <div id="toggle_{s.TransactionId}" class="{statusCls}">{statusTxt}</div>
                </div>
                <div class="sc-foot">
                    <div class="sc-date">Yenileme: <b>{s.NextRenewalDate.ToString("dd MMM yyyy", tr)}</b></div>
                    <div id="del_{s.TransactionId}" class="del-btn">Kaldır</div>
                </div>
            </div>
            """);
    }

    private void OnCycleClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        _selectedCycle = id switch
        {
            "cyc_yearly" => "Yıllık",
            "cyc_weekly" => "Haftalık",
            _ => "Aylık"
        };
        RenderCyclePills();
    }

    private void RenderCyclePills()
    {
        string Cls(string c) => _selectedCycle == c ? "cpill c-active" : "cpill";
        _cyclePillsHtml.HtmlTemplate.Template =
            $"""
            <div class="c-row">
                <div class="c-col"><div id="cyc_monthly" class="{Cls("Aylık")}">Aylık</div></div>
                <div class="c-col"><div id="cyc_yearly" class="{Cls("Yıllık")}">Yıllık</div></div>
                <div class="c-col"><div id="cyc_weekly" class="{Cls("Haftalık")}">Haftalık</div></div>
            </div>
            """;
    }

    private async void OnSubscriptionCardAction(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        if (id.StartsWith("toggle_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(7), out int toggleTxId))
        {
            var idx = _subscriptions.FindIndex(s => s.TransactionId == toggleTxId);
            if (idx >= 0)
            {
                var card = _subscriptions[idx];
                bool nextActive = UiDataBridge.ToggleSubscriptionActive(card.Title);
                _subscriptions[idx] = new SubscriptionCardDto
                {
                    TransactionId = card.TransactionId,
                    Key = card.Key,
                    Title = card.Title,
                    CategoryName = card.CategoryName,
                    AccountName = card.AccountName,
                    ColorHex = card.ColorHex,
                    RawAmount = card.RawAmount,
                    MonthlyEquivalent = card.MonthlyEquivalent,
                    BillingCycle = card.BillingCycle,
                    IsActive = nextActive,
                    HasAutoPay = card.HasAutoPay,
                    LastPaymentDate = card.LastPaymentDate,
                    NextRenewalDate = card.NextRenewalDate
                };

                _subscriptions = _subscriptions
                    .OrderByDescending(s => s.IsActive)
                    .ThenBy(s => s.NextRenewalDate)
                    .ToList();

                RenderSummaryAndCards();
                _notifyDataMutated();
            }
            return;
        }

        if (id.StartsWith("del_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(4), out int delTxId))
        {
            var card = _subscriptions.FirstOrDefault(s => s.TransactionId == delTxId);
            if (card is null)
                return;

            if (!UiTheme.Confirm(FindForm(),
                    $"'{card.Title}' (₺{card.RawAmount:N2}) abonelik kaydını silmek istediğinize emin misiniz?\n" +
                    "İlgili hesap bakiyesi geri alınacaktır."))
            {
                return;
            }

            try
            {
                await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    await scope.Transactions.DeleteTransactionAsync(card.TransactionId).ConfigureAwait(false);
                });

                _notifyDataMutated();
                await RefreshDataAsync();
            }
            catch (Exception ex)
            {
                UiTheme.ShowError(FindForm(), $"Abonelik silinirken hata oluştu:\n{ex.Message}");
            }
        }
    }

    private async Task SaveSubscriptionAsync()
    {
        var title = _txtServiceName.Text?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            UiTheme.ShowError(FindForm(), "Lütfen hizmet veya abonelik adını giriniz (Örn: Netflix, Spotify).");
            return;
        }

        if (_lkpCategory.EditValue is not int categoryId)
        {
            UiTheme.ShowError(FindForm(), "Lütfen bir gider kategorisi seçiniz.");
            return;
        }

        if (_lkpAccount.EditValue is not int accountId)
        {
            UiTheme.ShowError(FindForm(), "Lütfen ödeme hesabını seçiniz.");
            return;
        }

        if (_spnAmount.Value <= 0)
        {
            UiTheme.ShowError(FindForm(), "Abonelik tutarı sıfırdan büyük olmalıdır.");
            return;
        }

        var selectedDate = _dtNextDate.DateTime.Date;
        var txDate = selectedDate > DateTime.Today ? DateTime.Now : selectedDate.AddHours(12);

        var expense = new ExpenseTransaction
        {
            AccountId = accountId,
            CategoryId = categoryId,
            Amount = Math.Round(_spnAmount.Value, 2),
            TransactionDate = txDate,
            Description = title,
            PayeeOrMerchant = title,
            InstallmentCount = 1,
            ExtraFee = 0m,
            IsEssential = false,
            IsRecurringExpense = true
        };

        try
        {
            _btnSave.Enabled = false;
            var opResult = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Transactions.AddExpenseAsync(expense).ConfigureAwait(false);
            });

            DateTime? customNext = selectedDate >= DateTime.Today
                ? selectedDate
                : null;
            UiDataBridge.SaveSubscriptionMeta(title, isActive: true, _selectedCycle, _tglAutoPay.IsOn, customNext);

            _txtServiceName.Text = string.Empty;
            _spnAmount.Value = 0m;

            _notifyDataMutated();
            await RefreshDataAsync();

            if (opResult.BudgetStatus is { HasWarning: true } warning)
            {
                _showBudgetAlert(warning);
            }
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(FindForm(), dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Abonelik kaydedilirken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            _btnSave.Enabled = true;
        }
    }

    private const string SummaryCss = """
        .sum-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            height: 100%;
        }
        .sum-item { flex: 1 1 0; padding: 2px 10px; }
        .v-sep { width: 1px; height: 42px; background-color: #E6ECF5; }
        .sum-lbl { font-size: 8pt; font-weight: bold; color: #64748B; margin-bottom: 3px; }
        .sum-val { font-size: 14pt; font-weight: bold; color: #0F172A; }
        .sum-sub { font-size: 7.9pt; color: #64748B; margin-top: 1px; }
        .indigo { color: #4F46E5; }
        .green { color: #16A34A; }
        .per { font-size: 8.5pt; font-weight: normal; color: #64748B; }
        """;

    private const string CyclePillsCss = """
        .c-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            width: 100%;
            padding-top: 3px;
        }
        .c-col {
            width: 31.5%;
            padding: 0;
            border: 0;
        }
        .cpill {
            text-align: center;
            padding: 6px 4px;
            border-radius: 8px;
            background-color: #F8FAFC;
            border: 1px solid #E2E8F0;
            color: #475569;
            font-size: 8.8pt;
            font-weight: bold;
            cursor: pointer;
        }
        .cpill:hover { background-color: #F1F5F9; }
        .c-active {
            background-color: #EEF2FF;
            border-color: #4F46E5;
            color: #4F46E5;
        }
        """;

    private const string SubscriptionCardsCss = """
        .list-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            padding-top: 4px;
            margin-bottom: 12px;
        }
        .lh-title { font-size: 10.8pt; font-weight: bold; color: #0F172A; }
        .lh-sub { font-size: 8.2pt; color: #64748B; }
        .grid-scroll {
            display: flex;
            flex-direction: column;
            gap: 12px;
            overflow: auto;
        }
        .pair {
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
        .sub-card {
            height: 146px;
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 13px;
            padding: 13px 14px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
        }
        .sub-card:hover { border-color: #CBD5E1; background-color: #FAFBFD; }
        .sub-muted {
            background-color: #F8FAFC;
            border-color: #E2E8F0;
        }
        .sc-top {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
            margin-bottom: 10px;
        }
        .sc-badge {
            width: 36px;
            min-width: 36px;
            height: 36px;
            flex-shrink: 0;
            border-radius: 10px;
            color: #FFFFFF;
            font-size: 11.5pt;
            font-weight: bold;
            text-align: center;
            padding-top: 6px;
        }
        .sc-meta {
            flex: 1 1 0;
            min-width: 0;
            overflow: hidden;
            padding-right: 4px;
        }
        .sc-title {
            font-size: 10pt;
            font-weight: bold;
            color: #0F172A;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .sc-cat {
            font-size: 8pt;
            color: #64748B;
            margin-top: 1px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .sw {
            width: 42px;
            min-width: 42px;
            height: 22px;
            flex-shrink: 0;
            border-radius: 11px;
            padding: 2px;
            display: flex;
            flex-direction: row;
            align-items: center;
            cursor: pointer;
            box-sizing: border-box;
        }
        .sw-on { background-color: #16A34A; justify-content: flex-end; }
        .sw-off { background-color: #CBD5E1; justify-content: flex-start; }
        .sw-dot {
            width: 18px;
            height: 18px;
            border-radius: 9px;
            background-color: #FFFFFF;
        }
        .sc-mid {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 9px;
        }
        .sc-price { font-size: 13pt; font-weight: bold; color: #0F172A; }
        .per { font-size: 8pt; font-weight: normal; color: #64748B; }
        .sc-acc { font-size: 7.9pt; color: #64748B; margin-top: 1px; }
        .st-pill {
            font-size: 8pt;
            font-weight: bold;
            padding: 3px 9px;
            border-radius: 10px;
            cursor: pointer;
        }
        .st-on { background-color: #DCFCE7; color: #16A34A; }
        .st-off { background-color: #F1F5F9; color: #64748B; }
        .sc-foot {
            border-top: 1px solid #EEF2F6;
            padding-top: 7px;
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
        }
        .sc-date { font-size: 8pt; color: #475569; }
        .del-btn {
            font-size: 8pt;
            font-weight: bold;
            color: #DC2626;
            padding: 2px 7px;
            border-radius: 6px;
            cursor: pointer;
        }
        .del-btn:hover { background-color: #FEE2E2; }
        .empty { color: #94A3B8; font-size: 9.2pt; padding: 14px; }
        """;
}
