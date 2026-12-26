using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Dialogs;

/// <summary>
/// WXI uyumlu TablePanel yerleşimine sahip yeni hesap (Nakit, Banka, Kredi Kartı, Birikim) tanımlama penceresi.
/// </summary>
public class AccountEditDialog : XtraForm
{
    private readonly Account? _editingAccount;

    private TextEdit _txtName = null!;
    private ComboBoxEdit _cmbAccountType = null!;
    private ComboBoxEdit _cmbCurrency = null!;
    private SpinEdit _spnInitialBalance = null!;
    private SpinEdit _spnCreditLimit = null!;
    private TextEdit _txtInstitution = null!;
    private TextEdit _txtLastFour = null!;
    private TextEdit _txtDescription = null!;

    public Account? CreatedAccount { get; private set; }

    public AccountEditDialog(Account? existingAccount = null)
    {
        _editingAccount = existingAccount;
        BuildUi();
        if (_editingAccount is not null)
        {
            PopulateExistingAccount(_editingAccount);
        }
    }

    private void BuildUi()
    {
        SuspendLayout();

        bool isEdit = _editingAccount is not null;
        Text = isEdit ? $"Hesabı Güncelle — {_editingAccount!.Name}" : "Yeni Finansal Hesap Ekle";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(500, 490);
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
        headerStripe.Appearance.BackColor = UiTheme.PrimaryBlue;
        headerStripe.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 18, 24, 14),
            BackColor = UiTheme.CardBackground
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 170F));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int row = 0;
        void AddRow(string label, Control editor)
        {
            table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 42F));

            var lbl = new LabelControl
            {
                Text = label,
                Font = UiTheme.FontBold,
                ForeColor = UiTheme.TextPrimary,
                AutoSizeMode = LabelAutoSizeMode.None,
                Dock = DockStyle.Fill
            };
            lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;

            editor.Dock = DockStyle.Fill;
            editor.Margin = new Padding(0, 5, 0, 5);

            table.Controls.Add(lbl);
            table.SetCell(lbl, row, 0);
            table.Controls.Add(editor);
            table.SetCell(editor, row, 1);
            row++;
        }

        _txtName = new TextEdit();
        _txtName.Properties.NullValuePrompt = "Örn: Halkbank Maaş, Maximum Kart, Ev Kasası...";
        _txtName.Properties.MaxLength = 100;

        _cmbAccountType = new ComboBoxEdit();
        _cmbAccountType.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbAccountType.Properties.Items.AddRange(new object[]
        {
            "Nakit Cüzdan",
            "Vadesiz Banka Hesabı",
            "Kredi Kartı",
            "Birikim / Yatırım"
        });
        _cmbAccountType.SelectedIndex = 1;

        _cmbCurrency = new ComboBoxEdit();
        _cmbCurrency.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbCurrency.Properties.Items.AddRange(Enum.GetNames<CurrencyCode>());
        _cmbCurrency.SelectedIndex = 0;

        _spnInitialBalance = new SpinEdit { Value = 0m };
        _spnInitialBalance.Properties.MinValue = -10_000_000m;
        _spnInitialBalance.Properties.MaxValue = 100_000_000m;
        _spnInitialBalance.Properties.Increment = 500m;
        _spnInitialBalance.Properties.DisplayFormat.FormatString = "N2";
        _spnInitialBalance.Properties.DisplayFormat.FormatType = FormatType.Numeric;

        _spnCreditLimit = new SpinEdit { Value = 0m };
        _spnCreditLimit.Properties.MinValue = 0m;
        _spnCreditLimit.Properties.MaxValue = 100_000_000m;
        _spnCreditLimit.Properties.Increment = 1000m;
        _spnCreditLimit.Properties.DisplayFormat.FormatString = "N2";
        _spnCreditLimit.Properties.DisplayFormat.FormatType = FormatType.Numeric;

        _txtInstitution = new TextEdit();
        _txtInstitution.Properties.NullValuePrompt = "Örn: İş Bankası, Akbank (Nakit ise boş)";
        _txtInstitution.Properties.MaxLength = 100;

        _txtLastFour = new TextEdit();
        _txtLastFour.Properties.NullValuePrompt = "Örn: IBAN veya kart son 4 hane (4821)";
        _txtLastFour.Properties.MaxLength = 40;

        _txtDescription = new TextEdit();
        _txtDescription.Properties.NullValuePrompt = "İsteğe bağlı kısa hesap notu";
        _txtDescription.Properties.MaxLength = 300;

        AddRow("Hesap Adı *", _txtName);
        AddRow("Hesap Türü *", _cmbAccountType);
        AddRow("Para Birimi *", _cmbCurrency);
        AddRow(_editingAccount is not null ? "Güncel Bakiye" : "Açılış Bakiyesi", _spnInitialBalance);
        AddRow("Kredi / KMH Limiti", _spnCreditLimit);
        AddRow("Banka / Kurum Adı", _txtInstitution);
        AddRow("Hesap / Kart Son 4", _txtLastFour);
        AddRow("Açıklama", _txtDescription);

        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 62,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 12, 24, 12)
        };
        footer.LookAndFeel.UseDefaultLookAndFeel = false;
        footer.LookAndFeel.Style = LookAndFeelStyle.Flat;
        footer.Appearance.BackColor = UiTheme.CanvasBackground;
        footer.Appearance.Options.UseBackColor = true;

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
            _editingAccount is not null ? "Değişiklikleri Kaydet" : "Hesabı Oluştur",
            UiTheme.PrimaryBlue,
            168,
            36);
        btnSave.Click += async (_, _) => await SaveAccountAsync();

        footerStack.Controls.AddRange(new Control[] { btnCancel, btnSave });
        footer.Controls.Add(footerStack);

        Controls.Add(table);
        Controls.Add(footer);
        Controls.Add(headerStripe);

        ResumeLayout(false);
    }

    private void PopulateExistingAccount(Account acc)
    {
        _txtName.Text = acc.Name;
        _cmbAccountType.SelectedIndex = acc.AccountType switch
        {
            AccountType.Cash => 0,
            AccountType.BankAccount => 1,
            AccountType.CreditCard => 2,
            AccountType.Savings => 3,
            _ => 1
        };
        _cmbCurrency.Text = acc.Currency.ToString();
        _spnInitialBalance.Value = acc.Balance;
        _spnCreditLimit.Value = acc.CreditLimit;
        _txtInstitution.Text = acc.InstitutionName ?? string.Empty;
        _txtLastFour.Text = acc.AccountNumberOrLastFour ?? string.Empty;
        _txtDescription.Text = acc.Description ?? string.Empty;
    }

    private async Task SaveAccountAsync()
    {
        var accountType = _cmbAccountType.SelectedIndex switch
        {
            0 => AccountType.Cash,
            1 => AccountType.BankAccount,
            2 => AccountType.CreditCard,
            3 => AccountType.Savings,
            _ => AccountType.BankAccount
        };

        if (!Enum.TryParse<CurrencyCode>(_cmbCurrency.Text, out var currency))
            currency = CurrencyCode.TRY;

        var account = new Account
        {
            Id = _editingAccount?.Id ?? 0,
            Name = _txtName.Text ?? string.Empty,
            AccountType = accountType,
            Currency = currency,
            InitialBalance = Math.Round(_spnInitialBalance.Value, 2),
            Balance = Math.Round(_spnInitialBalance.Value, 2),
            CreditLimit = Math.Round(_spnCreditLimit.Value, 2),
            InstitutionName = string.IsNullOrWhiteSpace(_txtInstitution.Text) ? null : _txtInstitution.Text.Trim(),
            AccountNumberOrLastFour = string.IsNullOrWhiteSpace(_txtLastFour.Text) ? null : _txtLastFour.Text.Trim(),
            Description = string.IsNullOrWhiteSpace(_txtDescription.Text) ? null : _txtDescription.Text.Trim(),
            IsActive = true
        };

        try
        {
            bool isEdit = _editingAccount is not null;
            CreatedAccount = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return isEdit
                    ? await scope.Accounts.UpdateAccountAsync(account).ConfigureAwait(false)
                    : await scope.Accounts.CreateAccountAsync(account).ConfigureAwait(false);
            });

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(this, dex.Message);
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Hesap kaydedilirken bir hata meydana geldi:\n{ex.Message}", "Sistem Hatası");
        }
    }
}
