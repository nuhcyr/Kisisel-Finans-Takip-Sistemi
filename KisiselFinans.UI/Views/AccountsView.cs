using System.Text;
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
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// 3. Hesaplar ve Virman Ekranı (hesaplar virman.jpeg birebir eşleşmesi):
/// - Üstte + Yeni Hesap Ekle aksiyonu.
/// - Sol tarafta (%63) Kayıtlı Hesaplarım 2 sütunlu kart/Tile görünümü (tıklandığında kaynak hesabı seçer).
/// - Sağ tarafta (%37) tek sütunlu TablePanel içinde taşmayan SpinEdit ve DateEdit ile Hesaplar Arası Virman kartı.
/// </summary>
public sealed class AccountsView : XtraUserControl, IModuleView
{
    private readonly Action _notifyDataMutated;

    private HtmlContentControl _accountsCardsHtml = null!;
    private LookUpEdit _lkpSource = null!;
    private LookUpEdit _lkpTarget = null!;
    private SpinEdit _spnAmount = null!;
    private SpinEdit _spnFee = null!;
    private DateEdit _dtDate = null!;
    private TextEdit _txtDescription = null!;
    private ToggleSwitch _tglRecurringTransfer = null!;
    private SimpleButton _btnTransfer = null!;
    private HtmlContentControl _recentTransfersHtml = null!;

    private List<Account> _accounts = new();
    private int? _selectedAccountId;

    public string ModuleTitle => "Hesaplar ve Virman";
    public string ModuleSubtitle => "Nakit, banka, kredi kartı ve birikim hesaplarınızı yönetin; anlık virman yapın";

    public AccountsView(Action notifyDataMutated)
    {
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
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 58F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var header = BuildHeaderBar();

        var split = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 63F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 16F));
        split.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 37F));
        split.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var leftCard = UiTheme.CreateCard(new Padding(18, 14, 18, 14));
        leftCard.Dock = DockStyle.Fill;
        _accountsCardsHtml = UiTheme.CreateHtmlPanel(AccountCardsCss, OnAccountCardClicked);
        _accountsCardsHtml.BackColor = UiTheme.CardBackground;
        _accountsCardsHtml.Appearance.BackColor = UiTheme.CardBackground;
        leftCard.Controls.Add(_accountsCardsHtml);

        var rightCard = BuildTransferPanelCard();

        split.Controls.Add(leftCard);
        split.SetCell(leftCard, 0, 0);
        split.Controls.Add(rightCard);
        split.SetCell(rightCard, 0, 2);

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

        var btnNewAccount = UiTheme.CreateActionButton("+ Yeni Hesap Ekle", UiTheme.PrimaryIndigo, 162, 36);
        btnNewAccount.Margin = new Padding(0, 10, 0, 0);
        btnNewAccount.Click += async (_, _) => await OpenNewAccountDialogAsync();

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(btnNewAccount);
        bar.SetCell(btnNewAccount, 0, 1);
        bar.SetRowSpan(btnNewAccount, 2);

        return bar;
    }

    private PanelControl BuildTransferPanelCard()
    {
        var card = UiTheme.CreateCard(new Padding(18, 14, 18, 14));
        card.Dock = DockStyle.Fill;

        // Tek sütunlu TablePanel: SpinEdit ve DateEdit Dock=Fill ile hiçbir zaman taşmaz
        var tbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int r = 0;
        void AddControlRow(Control ctrl, float height)
        {
            tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, height));
            ctrl.Dock = DockStyle.Fill;
            tbl.Controls.Add(ctrl);
            tbl.SetCell(ctrl, r++, 0);
        }

        var lblHeader = new LabelControl
        {
            Text = "Hesaplar Arası Virman",
            Font = UiTheme.FontSectionTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        var lblSub = new LabelControl
        {
            Text = "Aynı para birimindeki iki hesap arasında bakiye aktarın",
            Font = UiTheme.FontSubtitle,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        AddControlRow(lblHeader, 24F);
        AddControlRow(lblSub, 22F);

        AddControlRow(MakeLabel("Kaynak Hesap (Gönderen) *"), 22F);
        _lkpSource = new LookUpEdit { Margin = new Padding(0, 2, 0, 4) };
        _lkpSource.Properties.NullText = "Kaynak hesap seçiniz...";
        _lkpSource.Properties.ShowHeader = false;
        _lkpSource.EditValueChanged += (_, _) =>
        {
            if (_lkpSource.EditValue is int id && _selectedAccountId != id)
            {
                _selectedAccountId = id;
                RenderAccountCards();
            }
        };
        AddControlRow(_lkpSource, 36F);

        AddControlRow(MakeLabel("Hedef Hesap (Alan) *"), 22F);
        _lkpTarget = new LookUpEdit { Margin = new Padding(0, 2, 0, 4) };
        _lkpTarget.Properties.NullText = "Hedef hesap seçiniz...";
        _lkpTarget.Properties.ShowHeader = false;
        AddControlRow(_lkpTarget, 36F);

        // Tutar ve Masraf yan yana 2 eşit hücre ama tek konteyner TablePanel içinde taşmasız
        var amtDateGrid = new TablePanel { BackColor = UiTheme.CardBackground };
        amtDateGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 52F));
        amtDateGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 10F));
        amtDateGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 48F));
        amtDateGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 20F));
        amtDateGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 36F));

        var lblAmt = MakeLabel("Aktarılacak Tutar *");
        var lblDate = MakeLabel("İşlem Tarihi *");
        _spnAmount = new SpinEdit { Value = 0m, Dock = DockStyle.Fill };
        _spnAmount.Properties.MinValue = 0m;
        _spnAmount.Properties.MaxValue = 100_000_000m;
        _spnAmount.Properties.Increment = 250m;
        _spnAmount.Properties.DisplayFormat.FormatString = "₺ #,##0.00";
        _spnAmount.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.EditFormat.FormatString = "N2";
        _spnAmount.Properties.EditFormat.FormatType = FormatType.Numeric;
        _spnAmount.Properties.Appearance.Font = UiTheme.FontBold;
        _spnAmount.Properties.Appearance.Options.UseFont = true;

        _dtDate = new DateEdit { DateTime = DateTime.Now, Dock = DockStyle.Fill };
        _dtDate.Properties.DisplayFormat.FormatString = "dd.MM.yyyy";
        _dtDate.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.EditFormat.FormatString = "dd.MM.yyyy";
        _dtDate.Properties.EditFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.MaskSettings.Set("mask", "dd.MM.yyyy");

        amtDateGrid.Controls.Add(lblAmt);
        amtDateGrid.SetCell(lblAmt, 0, 0);
        amtDateGrid.Controls.Add(lblDate);
        amtDateGrid.SetCell(lblDate, 0, 2);
        amtDateGrid.Controls.Add(_spnAmount);
        amtDateGrid.SetCell(_spnAmount, 1, 0);
        amtDateGrid.Controls.Add(_dtDate);
        amtDateGrid.SetCell(_dtDate, 1, 2);
        AddControlRow(amtDateGrid, 60F);

        AddControlRow(MakeLabel("EFT / İşlem Masrafı (İsteğe Bağlı)"), 20F);
        _spnFee = new SpinEdit { Value = 0m, Margin = new Padding(0, 2, 0, 4) };
        _spnFee.Properties.MinValue = 0m;
        _spnFee.Properties.MaxValue = 100_000m;
        _spnFee.Properties.Increment = 5m;
        _spnFee.Properties.DisplayFormat.FormatString = "₺ #,##0.00";
        _spnFee.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        AddControlRow(_spnFee, 34F);

        AddControlRow(MakeLabel("Virman Açıklaması"), 20F);
        _txtDescription = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtDescription.Properties.NullValuePrompt = "Örn: Kredi kartı borç ödemesi, birikime aktarım...";
        _txtDescription.Properties.MaxLength = 240;
        AddControlRow(_txtDescription, 34F);

        var toggleRow = new TablePanel { BackColor = UiTheme.CardBackground };
        toggleRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        toggleRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 76F));
        toggleRow.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        var lblRecur = new LabelControl
        {
            Text = "Yinelenen Virman Tanımla",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        lblRecur.Appearance.TextOptions.VAlignment = VertAlignment.Center;

        _tglRecurringTransfer = new ToggleSwitch { IsOn = false, Dock = DockStyle.Fill };
        _tglRecurringTransfer.Properties.OnText = "Açık";
        _tglRecurringTransfer.Properties.OffText = "Kapalı";

        toggleRow.Controls.Add(lblRecur);
        toggleRow.SetCell(lblRecur, 0, 0);
        toggleRow.Controls.Add(_tglRecurringTransfer);
        toggleRow.SetCell(_tglRecurringTransfer, 0, 1);
        AddControlRow(toggleRow, 36F);

        _btnTransfer = UiTheme.CreateActionButton("Virmanı Gerçekleştir & Kaydet", UiTheme.PrimaryIndigo, 220, 40);
        _btnTransfer.Margin = new Padding(0, 6, 0, 6);
        _btnTransfer.Click += async (_, _) => await ExecuteTransferAsync();
        AddControlRow(_btnTransfer, 48F);

        AddControlRow(MakeLabel("SON VİRMAN HAREKETLERİ"), 22F);

        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));
        _recentTransfersHtml = UiTheme.CreateHtmlPanel(RecentTransfersCss);
        _recentTransfersHtml.BackColor = UiTheme.CardBackground;
        _recentTransfersHtml.Appearance.BackColor = UiTheme.CardBackground;
        _recentTransfersHtml.Dock = DockStyle.Fill;
        tbl.Controls.Add(_recentTransfersHtml);
        tbl.SetCell(_recentTransfersHtml, r, 0);

        card.Controls.Add(tbl);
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
                var transfers = await scope.Transactions.GetTransactionListItemsAsync(
                    transactionType: TransactionType.Transfer,
                    maxCount: 3).ConfigureAwait(false);
                return (accounts, transfers);
            });

            _accounts = data.accounts;
            if (!_selectedAccountId.HasValue || _accounts.All(a => a.Id != _selectedAccountId.Value))
            {
                _selectedAccountId = _accounts.FirstOrDefault()?.Id;
            }

            BindAccountLookups();
            RenderAccountCards();
            RenderRecentTransfers(data.transfers);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Hesaplar yüklenirken hata oluştu:\n{ex.Message}");
        }
    }

    private void BindAccountLookups()
    {
        var items = _accounts.Select(a => new
        {
            a.Id,
            Display = $"{a.Name} ({a.Balance:N2} {a.Currency.GetSymbol()})"
        }).ToList();

        var prevTarget = _lkpTarget.EditValue as int?;

        _lkpSource.Properties.DataSource = items;
        _lkpSource.Properties.DisplayMember = "Display";
        _lkpSource.Properties.ValueMember = "Id";
        _lkpSource.Properties.Columns.Clear();
        _lkpSource.Properties.Columns.Add(new LookUpColumnInfo("Display", "Hesap"));
        _lkpSource.EditValue = _selectedAccountId;

        _lkpTarget.Properties.DataSource = items;
        _lkpTarget.Properties.DisplayMember = "Display";
        _lkpTarget.Properties.ValueMember = "Id";
        _lkpTarget.Properties.Columns.Clear();
        _lkpTarget.Properties.Columns.Add(new LookUpColumnInfo("Display", "Hesap"));

        if (prevTarget.HasValue && items.Any(x => x.Id == prevTarget.Value))
        {
            _lkpTarget.EditValue = prevTarget.Value;
        }
        else if (items.Count > 1)
        {
            _lkpTarget.EditValue = items.FirstOrDefault(x => x.Id != _selectedAccountId)?.Id ?? items[1].Id;
        }
        else if (items.Count == 1)
        {
            _lkpTarget.EditValue = items[0].Id;
        }
    }

    private void RenderAccountCards()
    {
        var totalTry = _accounts.Where(a => a.Currency == CurrencyCode.TRY).Sum(a => a.Balance);
        var sb = new StringBuilder();
        sb.Append(
            $"""
            <div class="sec-head">
                <div>
                    <div class="s-title">Kayıtlı Hesaplarım</div>
                    <div class="s-sub">Kart üzerine tıklayarak virman için kaynak hesap seçebilirsiniz</div>
                </div>
                <div class="tot-pill">Toplam Net Varlık: ₺{totalTry:N2} • {_accounts.Count} Hesap</div>
            </div>
            <div class="cards-scroll">
            """);

        if (_accounts.Count == 0)
        {
            sb.Append("""<div class="empty">Henüz aktif hesap bulunmuyor.</div>""");
        }
        else
        {
            for (int i = 0; i < _accounts.Count; i += 2)
            {
                sb.Append("""<div class="card-row">""");
                sb.Append("""<div class="col-2">""");
                AppendAccountCard(sb, _accounts[i]);
                sb.Append("</div>");
                sb.Append("""<div class="col-2">""");
                if (i + 1 < _accounts.Count)
                    AppendAccountCard(sb, _accounts[i + 1]);
                sb.Append("</div>");
                sb.Append("</div>");
            }
        }

        sb.Append("</div>");
        _accountsCardsHtml.HtmlTemplate.Template = sb.ToString();
    }

    private void AppendAccountCard(StringBuilder sb, Account a)
    {
        bool selected = _selectedAccountId == a.Id;
        string cardCls = selected ? "acc-card acc-selected" : "acc-card";
        string symbol = a.Currency.GetSymbol();
        (string iconBg, string iconColor, string glyph, string tagBg, string tagColor) = a.AccountType switch
        {
            AccountType.Cash => ("#DCFCE7", "#16A34A", "₺", "#DCFCE7", "#16A34A"),
            AccountType.CreditCard => ("#FEE2E2", "#DC2626", "▣", "#FEE2E2", "#DC2626"),
            AccountType.Savings => ("#FEF3C7", "#D97706", "★", "#FEF3C7", "#B45309"),
            _ => ("#EEF2FF", "#4F46E5", "🏛", "#EEF2FF", "#4F46E5")
        };

        string inst = string.IsNullOrWhiteSpace(a.InstitutionName)
            ? UiTheme.GetAccountTypeDisplay(a.AccountType)
            : $"{a.InstitutionName} • {UiTheme.GetAccountTypeDisplay(a.AccountType)}";

        string last4 = string.IsNullOrWhiteSpace(a.AccountNumberOrLastFour)
            ? a.Currency.ToString()
            : $"•••• {a.AccountNumberOrLastFour}";

        string valCls = a.Balance < 0 ? "acc-bal neg" : "acc-bal";
        string limitInfo = a.CreditLimit > 0
            ? $"Kullanılabilir: {symbol}{a.AvailableBalance:N2} (Limit: {symbol}{a.CreditLimit:N0})"
            : $"Kullanılabilir Bakiye: {symbol}{a.AvailableBalance:N2}";

        sb.Append(
            $"""
            <div id="acc_{a.Id}" class="{cardCls}">
                <div class="acc-top">
                    <div class="acc-ico" style="background-color:{iconBg}; color:{iconColor};">{glyph}</div>
                    <div class="acc-meta">
                        <div class="acc-name">{UiTheme.HtmlEncode(a.Name)}</div>
                        <div class="acc-inst">{UiTheme.HtmlEncode(inst)}</div>
                    </div>
                    <div class="acc-code">{UiTheme.HtmlEncode(last4)}</div>
                </div>
                <div class="acc-mid">
                    <div class="{valCls}">{symbol}{a.Balance:N2}</div>
                    <div class="acc-tag" style="background-color:{tagBg}; color:{tagColor};">{UiTheme.GetAccountTypeDisplay(a.AccountType)}</div>
                </div>
                <div class="acc-foot">
                    <span class="foot-txt">{UiTheme.HtmlEncode(limitInfo)}</span>
                    <span id="edit_acc_{a.Id}" class="edit-btn">Düzenle</span>
                </div>
            </div>
            """);
    }

    private void RenderRecentTransfers(List<TransactionListItemDto> transfers)
    {
        if (transfers.Count == 0)
        {
            _recentTransfersHtml.HtmlTemplate.Template = """<div class="empty">Henüz virman kaydı bulunmuyor.</div>""";
            return;
        }

        var sb = new StringBuilder();
        sb.Append("""<div class="tr-list">""");
        foreach (var tr in transfers)
        {
            sb.Append(
                $"""
                <div class="tr-row">
                    <div class="tr-left">
                        <div class="tr-title">{UiTheme.HtmlEncode(tr.AccountName)} {UiTheme.HtmlEncode(tr.CategoryOrTargetDisplay)}</div>
                        <div class="tr-sub">{UiTheme.HtmlEncode(tr.Description)} • {tr.TransactionDate:dd MMM yyyy}</div>
                    </div>
                    <div class="tr-amt">{tr.CurrencySymbol}{tr.EffectiveAmount:N2}</div>
                </div>
                """);
        }
        sb.Append("</div>");
        _recentTransfersHtml.HtmlTemplate.Template = sb.ToString();
    }

    private async void OnAccountCardClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (string.IsNullOrEmpty(id))
            return;

        if (id.StartsWith("edit_acc_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(9), out int editAccId))
        {
            var acc = _accounts.FirstOrDefault(a => a.Id == editAccId);
            if (acc is not null)
            {
                using var dlg = new AccountEditDialog(acc);
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    _notifyDataMutated();
                    await RefreshDataAsync();
                }
            }
            return;
        }

        if (id.StartsWith("acc_", StringComparison.Ordinal) &&
            int.TryParse(id.AsSpan(4), out int accId))
        {
            _selectedAccountId = accId;
            _lkpSource.EditValue = accId;
            if (_lkpTarget.EditValue is int targetId && targetId == accId && _accounts.Count > 1)
            {
                _lkpTarget.EditValue = _accounts.First(a => a.Id != accId).Id;
            }
            RenderAccountCards();
        }
    }

    private async Task OpenNewAccountDialogAsync()
    {
        using var dlg = new AccountEditDialog();
        if (dlg.ShowDialog(FindForm()) == DialogResult.OK && dlg.CreatedAccount is not null)
        {
            _selectedAccountId = dlg.CreatedAccount.Id;
            _notifyDataMutated();
            await RefreshDataAsync();
        }
    }

    private async Task ExecuteTransferAsync()
    {
        if (_lkpSource.EditValue is not int sourceId || _lkpTarget.EditValue is not int targetId)
        {
            UiTheme.ShowError(FindForm(), "Lütfen kaynak ve hedef hesapları seçiniz.");
            return;
        }

        if (sourceId == targetId)
        {
            UiTheme.ShowError(FindForm(), "Kaynak hesap ile hedef hesap aynı olamaz.");
            return;
        }

        if (_spnAmount.Value <= 0)
        {
            UiTheme.ShowError(FindForm(), "Aktarılacak virman tutarı sıfırdan büyük olmalıdır.");
            return;
        }

        var rawDesc = string.IsNullOrWhiteSpace(_txtDescription.Text)
            ? "Hesaplar arası virman"
            : _txtDescription.Text.Trim();

        if (_tglRecurringTransfer.IsOn && !rawDesc.Contains("Düzenli", StringComparison.OrdinalIgnoreCase))
        {
            rawDesc = $"{rawDesc} (Düzenli Talimat)";
        }

        var transfer = new TransferTransaction
        {
            AccountId = sourceId,
            TargetAccountId = targetId,
            Amount = Math.Round(_spnAmount.Value, 2),
            TransferFee = Math.Round(_spnFee.Value, 2),
            TransactionDate = _dtDate.DateTime.Date == DateTime.Today ? DateTime.Now : _dtDate.DateTime,
            Description = rawDesc
        };

        try
        {
            _btnTransfer.Enabled = false;
            await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                await scope.Transactions.AddTransferAsync(transfer).ConfigureAwait(false);
            });

            _spnAmount.Value = 0m;
            _spnFee.Value = 0m;
            _txtDescription.Text = string.Empty;
            _tglRecurringTransfer.IsOn = false;

            _notifyDataMutated();
            await RefreshDataAsync();
            UiTheme.ShowInfo(FindForm(), "Hesaplar arası virman işlemi başarıyla kaydedildi.", "Virman Başarılı");
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(FindForm(), dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(FindForm(), $"Virman kaydedilirken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            _btnTransfer.Enabled = true;
        }
    }

    private const string AccountCardsCss = """
        .sec-head {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 14px;
        }
        .s-title { font-size: 11.5pt; font-weight: bold; color: #0F172A; }
        .s-sub { font-size: 8.5pt; color: #64748B; margin-top: 2px; }
        .tot-pill {
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 8.8pt;
            font-weight: bold;
            padding: 5px 12px;
            border-radius: 14px;
        }
        .cards-scroll {
            display: flex;
            flex-direction: column;
            gap: 12px;
            overflow: auto;
        }
        .card-row {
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
        .acc-card {
            height: 146px;
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 14px;
            padding: 14px 15px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            cursor: pointer;
        }
        .acc-card:hover { background-color: #F8FAFC; border-color: #CBD5E1; }
        .acc-selected {
            border: 2px solid #4F46E5;
            background-color: #FAFAFF;
        }
        .acc-top {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
            margin-bottom: 12px;
        }
        .acc-ico {
            width: 36px;
            height: 36px;
            border-radius: 10px;
            font-size: 12pt;
            font-weight: bold;
            text-align: center;
            padding-top: 6px;
        }
        .acc-meta { flex: 1 1 0; }
        .acc-name { font-size: 10.2pt; font-weight: bold; color: #0F172A; }
        .acc-inst { font-size: 8pt; color: #64748B; margin-top: 1px; }
        .acc-code {
            background-color: #F1F5F9;
            color: #475569;
            font-size: 7.9pt;
            font-weight: bold;
            padding: 3px 8px;
            border-radius: 8px;
        }
        .acc-mid {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 10px;
        }
        .acc-bal { font-size: 15.5pt; font-weight: bold; color: #0F172A; }
        .neg { color: #DC2626; }
        .acc-tag {
            font-size: 7.9pt;
            font-weight: bold;
            padding: 3px 9px;
            border-radius: 10px;
        }
        .acc-foot {
            border-top: 1px solid #EEF2F6;
            padding-top: 8px;
            font-size: 8.1pt;
            color: #64748B;
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
        }
        .foot-txt {
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }
        .edit-btn {
            background-color: #EEF2FF;
            color: #4F46E5;
            font-size: 7.9pt;
            font-weight: bold;
            padding: 2px 9px;
            border-radius: 7px;
            cursor: pointer;
            flex-shrink: 0;
        }
        .edit-btn:hover { background-color: #E0E7FF; }
        .empty { color: #94A3B8; font-size: 9.2pt; padding: 14px; }
        """;

    private const string RecentTransfersCss = """
        .tr-list {
            display: flex;
            flex-direction: column;
            gap: 6px;
            overflow: auto;
            padding-top: 4px;
        }
        .tr-row {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            align-items: center;
            background-color: #F8FAFC;
            border: 1px solid #EEF2F6;
            border-radius: 9px;
            padding: 7px 10px;
        }
        .tr-left { flex: 1 1 0; }
        .tr-title { font-size: 8.7pt; font-weight: bold; color: #0F172A; }
        .tr-sub { font-size: 7.7pt; color: #64748B; }
        .tr-amt { font-size: 9pt; font-weight: bold; color: #4F46E5; }
        .empty { color: #94A3B8; font-size: 8.5pt; padding-top: 6px; }
        """;
}
