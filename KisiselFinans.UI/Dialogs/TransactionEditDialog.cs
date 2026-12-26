using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Models;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Dialogs;

/// <summary>
/// WXI uyumlu TablePanel yerleşimine sahip Gelir / Gider / Abonelik ekleme penceresi.
/// </summary>
public class TransactionEditDialog : XtraForm
{
    private readonly TransactionType _mode;
    private readonly bool _defaultAsSubscription;

    private LookUpEdit _lkpAccount = null!;
    private LookUpEdit _lkpCategory = null!;
    private SpinEdit _spnAmount = null!;
    private DateEdit _dtDate = null!;
    private TextEdit _txtDescription = null!;

    private TextEdit _txtPayerSource = null!;
    private SpinEdit _spnTaxRate = null!;
    private CheckEdit _chkRecurringIncome = null!;

    private TextEdit _txtMerchant = null!;
    private SpinEdit _spnInstallments = null!;
    private SpinEdit _spnExtraFee = null!;
    private CheckEdit _chkEssential = null!;
    private CheckEdit _chkRecurringExpense = null!;

    private LabelControl _lblEffectivePreview = null!;

    public TransactionOperationResult? OperationResult { get; private set; }

    public TransactionEditDialog(TransactionType mode, bool defaultAsSubscription = false)
    {
        if (mode != TransactionType.Income && mode != TransactionType.Expense)
            throw new ArgumentOutOfRangeException(nameof(mode), "Bu pencere yalnızca Gelir veya Gider işlemi içindir.");

        _mode = mode;
        _defaultAsSubscription = defaultAsSubscription;
        BuildUi();
        Shown += async (_, _) => await LoadLookupsAsync();
    }

    private void BuildUi()
    {
        SuspendLayout();

        var isIncome = _mode == TransactionType.Income;
        Text = isIncome
            ? "Yeni Gelir İşlemi Kaydet"
            : _defaultAsSubscription
                ? "Yeni Abonelik / Düzenli Ödeme Kaydet"
                : "Yeni Gider / Harcama Kaydet";

        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(530, isIncome ? 530 : 615);
        Appearance.BackColor = UiTheme.CardBackground;
        Appearance.Options.UseBackColor = true;

        var headerStripe = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 5,
            BorderStyle = BorderStyles.NoBorder
        };
        headerStripe.LookAndFeel.UseDefaultLookAndFeel = false;
        headerStripe.LookAndFeel.Style = LookAndFeelStyle.Flat;
        headerStripe.Appearance.BackColor = isIncome ? UiTheme.IncomeGreen : UiTheme.ExpenseRed;
        headerStripe.Appearance.Options.UseBackColor = true;

        var mainTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 18, 24, 14),
            BackColor = UiTheme.CardBackground
        };
        mainTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 170F));
        mainTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int row = 0;
        void AddRow(string labelText, Control editor, float height = 42F)
        {
            mainTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, height));

            var lbl = new LabelControl
            {
                Text = labelText,
                Font = UiTheme.FontBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSizeMode = LabelAutoSizeMode.None,
                Dock = DockStyle.Fill
            };
            lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;

            editor.Dock = DockStyle.Fill;
            editor.Margin = new Padding(0, 5, 0, 5);

            mainTable.Controls.Add(lbl);
            mainTable.SetCell(lbl, row, 0);
            mainTable.Controls.Add(editor);
            mainTable.SetCell(editor, row, 1);
            row++;
        }

        _lkpAccount = new LookUpEdit();
        _lkpAccount.Properties.NullText = "Hesap seçiniz...";
        _lkpAccount.Properties.ShowHeader = true;

        _lkpCategory = new LookUpEdit();
        _lkpCategory.Properties.NullText = isIncome ? "Gelir kategorisi seçiniz..." : "Gider kategorisi seçiniz...";
        _lkpCategory.Properties.ShowHeader = false;

        _spnAmount = CreateMoneySpin(0m, 100_000_000m);
        _spnAmount.EditValueChanged += (_, _) => UpdateEffectivePreview();

        _dtDate = new DateEdit { DateTime = DateTime.Now };
        _dtDate.Properties.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";
        _dtDate.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.EditFormat.FormatString = "dd.MM.yyyy HH:mm";
        _dtDate.Properties.EditFormat.FormatType = FormatType.DateTime;
        _dtDate.Properties.MaskSettings.Set("mask", "dd.MM.yyyy HH:mm");

        _txtDescription = new TextEdit();
        _txtDescription.Properties.NullValuePrompt = isIncome
            ? "Örn: Aralık maaş ödemesi, proje teslimatı..."
            : _defaultAsSubscription
                ? "Örn: Netflix, Spotify, Ev Kirası, Türk Telekom İnternet..."
                : "Örn: Haftalık market alışverişi, elektrik faturası...";
        _txtDescription.Properties.MaxLength = 300;

        AddRow("Hesap *", _lkpAccount);
        AddRow("Kategori *", _lkpCategory);
        AddRow("İşlem Tutarı *", _spnAmount);
        AddRow("İşlem Tarihi *", _dtDate);
        AddRow("Açıklama *", _txtDescription);

        if (isIncome)
        {
            _txtPayerSource = new TextEdit();
            _txtPayerSource.Properties.NullValuePrompt = "Örn: Şirket adı, müşteri veya kurum";
            _txtPayerSource.Properties.MaxLength = 120;

            _spnTaxRate = new SpinEdit { Value = 0m };
            _spnTaxRate.Properties.MinValue = 0m;
            _spnTaxRate.Properties.MaxValue = 99m;
            _spnTaxRate.Properties.IsFloatValue = true;
            _spnTaxRate.Properties.DisplayFormat.FormatString = "N1";
            _spnTaxRate.Properties.DisplayFormat.FormatType = FormatType.Numeric;
            _spnTaxRate.EditValueChanged += (_, _) => UpdateEffectivePreview();

            _chkRecurringIncome = new CheckEdit
            {
                Text = "Aylık düzenli tekrarlanan gelir (Maaş / Kira vb.)",
                Checked = false
            };

            AddRow("Gelir Kaynağı", _txtPayerSource);
            AddRow("Kesinti / Stopaj (%)", _spnTaxRate);
            AddRow("Gelir Tipi", _chkRecurringIncome, 38F);
        }
        else
        {
            _txtMerchant = new TextEdit();
            _txtMerchant.Properties.NullValuePrompt = "Örn: Netflix, Migros, Shell, BEDAŞ...";
            _txtMerchant.Properties.MaxLength = 120;

            _spnInstallments = new SpinEdit { Value = 1 };
            _spnInstallments.Properties.MinValue = 1;
            _spnInstallments.Properties.MaxValue = 36;
            _spnInstallments.Properties.IsFloatValue = false;
            _spnInstallments.EditValueChanged += (_, _) => UpdateEffectivePreview();

            _spnExtraFee = CreateMoneySpin(0m, 1_000_000m);
            _spnExtraFee.EditValueChanged += (_, _) => UpdateEffectivePreview();

            _chkRecurringExpense = new CheckEdit
            {
                Text = "Aylık düzenli ödeme / abonelik (Netflix, Fatura, Kira vb.)",
                Checked = _defaultAsSubscription
            };

            _chkEssential = new CheckEdit
            {
                Text = "Zorunlu ihtiyaç harcaması (Kira, gıda, fatura vb.)",
                Checked = !_defaultAsSubscription
            };

            AddRow("Mağaza / Kurum", _txtMerchant);
            AddRow("Taksit Sayısı", _spnInstallments);
            AddRow("Ek Ücret / Komisyon", _spnExtraFee);
            AddRow("Abonelik / Düzenli", _chkRecurringExpense, 38F);
            AddRow("Harcama Önceliği", _chkEssential, 38F);
        }

        _lblEffectivePreview = new LabelControl
        {
            Font = UiTheme.FontBold,
            ForeColor = isIncome ? UiTheme.IncomeDarkText : UiTheme.ExpenseDarkText,
            Text = "Hesaba yansıyacak net tutar: 0,00 ₺"
        };
        AddRow("Net Etki", _lblEffectivePreview, 38F);

        var footerPanel = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 12, 24, 12)
        };
        footerPanel.LookAndFeel.UseDefaultLookAndFeel = false;
        footerPanel.LookAndFeel.Style = LookAndFeelStyle.Flat;
        footerPanel.Appearance.BackColor = UiTheme.CanvasBackground;
        footerPanel.Appearance.Options.UseBackColor = true;

        var footerStack = new StackPanel
        {
            Dock = DockStyle.Right,
            LayoutDirection = StackPanelLayoutDirection.LeftToRight,
            AutoSize = true,
            BackColor = UiTheme.CanvasBackground
        };

        var btnCancel = UiTheme.CreateOutlineButton("Vazgeç", 108, 36);
        btnCancel.Margin = new Padding(0, 0, 12, 0);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnSave = UiTheme.CreateActionButton(
            isIncome ? "Geliri Kaydet" : (_defaultAsSubscription ? "Aboneliği Kaydet" : "Gideri Kaydet"),
            isIncome ? UiTheme.IncomeGreen : UiTheme.ExpenseRed,
            156,
            36);
        btnSave.Click += async (_, _) => await SaveAsync();

        footerStack.Controls.AddRange(new Control[] { btnCancel, btnSave });
        footerPanel.Controls.Add(footerStack);

        Controls.Add(mainTable);
        Controls.Add(footerPanel);
        Controls.Add(headerStripe);

        ResumeLayout(false);
    }

    private static SpinEdit CreateMoneySpin(decimal defaultValue, decimal maxValue)
    {
        var spn = new SpinEdit { Value = defaultValue };
        spn.Properties.MinValue = 0m;
        spn.Properties.MaxValue = maxValue;
        spn.Properties.IsFloatValue = true;
        spn.Properties.Increment = 100m;
        spn.Properties.DisplayFormat.FormatString = "N2";
        spn.Properties.DisplayFormat.FormatType = FormatType.Numeric;
        spn.Properties.EditFormat.FormatString = "N2";
        spn.Properties.EditFormat.FormatType = FormatType.Numeric;
        return spn;
    }

    private async Task LoadLookupsAsync()
    {
        try
        {
            var categoryType = _mode == TransactionType.Income ? CategoryType.Income : CategoryType.Expense;
            var data = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                var accounts = await scope.Accounts.GetAccountsAsync(onlyActive: true).ConfigureAwait(false);
                var categories = await scope.Categories.GetCategoriesAsync(categoryType, onlyActive: true).ConfigureAwait(false);
                return (accounts, categories);
            });

            var accountItems = data.accounts.Select(a => new
            {
                a.Id,
                a.Name,
                Available = $"{a.AvailableBalance:N2} {a.Currency.GetSymbol()}"
            }).ToList();

            _lkpAccount.Properties.DataSource = accountItems;
            _lkpAccount.Properties.DisplayMember = "Name";
            _lkpAccount.Properties.ValueMember = "Id";
            _lkpAccount.Properties.Columns.Clear();
            _lkpAccount.Properties.Columns.Add(new LookUpColumnInfo("Name", "Hesap Adı"));
            _lkpAccount.Properties.Columns.Add(new LookUpColumnInfo("Available", "Kullanılabilir"));
            if (accountItems.Count > 0)
                _lkpAccount.EditValue = accountItems[0].Id;

            _lkpCategory.Properties.DataSource = data.categories;
            _lkpCategory.Properties.DisplayMember = nameof(Category.Name);
            _lkpCategory.Properties.ValueMember = nameof(Category.Id);
            _lkpCategory.Properties.Columns.Clear();
            _lkpCategory.Properties.Columns.Add(new LookUpColumnInfo(nameof(Category.Name), "Kategori"));

            if (_defaultAsSubscription)
            {
                var subCat = data.categories.FirstOrDefault(c =>
                    c.Name.Contains("Abonelik", StringComparison.OrdinalIgnoreCase) ||
                    c.Name.Contains("Fatura", StringComparison.OrdinalIgnoreCase));
                _lkpCategory.EditValue = subCat?.Id ?? data.categories.FirstOrDefault()?.Id;
            }
            else if (data.categories.Count > 0)
            {
                _lkpCategory.EditValue = data.categories[0].Id;
            }

            UpdateEffectivePreview();
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Hesap ve kategori listeleri yüklenemedi:\n{ex.Message}");
        }
    }

    private void UpdateEffectivePreview()
    {
        var amount = Math.Max(0m, _spnAmount.Value);
        if (_mode == TransactionType.Income)
        {
            var tax = Math.Clamp(_spnTaxRate.Value, 0m, 99m);
            var net = Math.Round(amount * (1m - (tax / 100m)), 2);
            _lblEffectivePreview.Text = $"+{net:N2} (Hesaba eklenecek net tutar)";
        }
        else
        {
            var fee = Math.Max(0m, _spnExtraFee.Value);
            var total = Math.Round(amount + fee, 2);
            var installments = (int)Math.Max(1, _spnInstallments.Value);
            _lblEffectivePreview.Text = installments > 1
                ? $"-{total:N2} ({installments} x {Math.Round(total / installments, 2):N2} / ay)"
                : $"-{total:N2} (Hesaptan düşülecek toplam)";
        }
    }

    private async Task SaveAsync()
    {
        if (_lkpAccount.EditValue is not int accountId)
        {
            UiTheme.ShowError(this, "Lütfen bir hesap seçiniz.");
            return;
        }

        if (_lkpCategory.EditValue is not int categoryId)
        {
            UiTheme.ShowError(this, "Lütfen bir kategori seçiniz.");
            return;
        }

        if (_spnAmount.Value <= 0)
        {
            UiTheme.ShowError(this, "Lütfen sıfırdan büyük bir işlem tutarı giriniz.");
            return;
        }

        var description = _txtDescription.Text?.Trim();
        if (string.IsNullOrWhiteSpace(description))
        {
            UiTheme.ShowError(this, "Lütfen işlem için kısa bir açıklama giriniz.");
            return;
        }

        try
        {
            if (_mode == TransactionType.Income)
            {
                var income = new IncomeTransaction
                {
                    AccountId = accountId,
                    CategoryId = categoryId,
                    Amount = Math.Round(_spnAmount.Value, 2),
                    TransactionDate = _dtDate.DateTime,
                    Description = description,
                    PayerOrSource = string.IsNullOrWhiteSpace(_txtPayerSource.Text) ? null : _txtPayerSource.Text.Trim(),
                    TaxOrDeductionRate = Math.Round(_spnTaxRate.Value, 2),
                    IsRecurring = _chkRecurringIncome.Checked
                };

                OperationResult = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Transactions.AddIncomeAsync(income).ConfigureAwait(false);
                });
            }
            else
            {
                var expense = new ExpenseTransaction
                {
                    AccountId = accountId,
                    CategoryId = categoryId,
                    Amount = Math.Round(_spnAmount.Value, 2),
                    TransactionDate = _dtDate.DateTime,
                    Description = description,
                    PayeeOrMerchant = string.IsNullOrWhiteSpace(_txtMerchant.Text) ? null : _txtMerchant.Text.Trim(),
                    InstallmentCount = (int)_spnInstallments.Value,
                    ExtraFee = Math.Round(_spnExtraFee.Value, 2),
                    IsEssential = _chkEssential.Checked,
                    IsRecurringExpense = _chkRecurringExpense.Checked
                };

                OperationResult = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Transactions.AddExpenseAsync(expense).ConfigureAwait(false);
                });
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(this, dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"İşlem kaydedilirken beklenmeyen bir hata oluştu:\n{ex.Message}", "Sistem Hatası");
        }
    }
}
