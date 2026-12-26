using System.Globalization;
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
/// Kategori bazlı aylık bütçe limiti tanımlama / güncelleme penceresi.
/// Varsayılan dönem her zaman güncel ay ve yıldır.
/// </summary>
public sealed class BudgetLimitEditDialog : XtraForm
{
    private readonly int? _preselectedCategoryId;
    private readonly int _initialYear;
    private readonly int _initialMonth;
    private readonly decimal _initialLimit;
    private readonly decimal _initialWarningPct;

    private LookUpEdit _lkpCategory = null!;
    private ComboBoxEdit _cmbMonth = null!;
    private SpinEdit _spnYear = null!;
    private SpinEdit _spnLimit = null!;
    private SpinEdit _spnWarningPct = null!;
    private TextEdit _txtNotes = null!;

    public BudgetLimit? SavedBudgetLimit { get; private set; }

    public BudgetLimitEditDialog(
        int? year = null,
        int? month = null,
        int? categoryId = null,
        decimal initialLimit = 5000m,
        decimal initialWarningPct = 80m)
    {
        _initialYear = year ?? DateTime.Today.Year;
        _initialMonth = month ?? DateTime.Today.Month;
        _preselectedCategoryId = categoryId;
        _initialLimit = initialLimit > 0 ? initialLimit : 5000m;
        _initialWarningPct = initialWarningPct is >= 10m and <= 100m ? initialWarningPct : 80m;

        BuildUi();
        Shown += async (_, _) => await LoadCategoriesAsync();
    }

    private void BuildUi()
    {
        SuspendLayout();

        Text = _preselectedCategoryId.HasValue
            ? "Kategori Bütçe Limitini Düzenle"
            : "Yeni Aylık Bütçe Limiti Tanımla";

        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(490, 390);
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
        headerStripe.Appearance.BackColor = UiTheme.PrimaryIndigo;
        headerStripe.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24, 18, 24, 12),
            BackColor = UiTheme.CardBackground
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 165F));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int row = 0;
        void AddRow(string labelText, Control editor)
        {
            table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 42F));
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
            table.Controls.Add(lbl);
            table.SetCell(lbl, row, 0);
            table.Controls.Add(editor);
            table.SetCell(editor, row, 1);
            row++;
        }

        _lkpCategory = new LookUpEdit();
        _lkpCategory.Properties.NullText = "Gider kategorisi seçiniz...";
        _lkpCategory.Properties.ShowHeader = false;

        _cmbMonth = new ComboBoxEdit();
        _cmbMonth.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        for (int m = 1; m <= 12; m++)
        {
            _cmbMonth.Properties.Items.Add(tr.DateTimeFormat.GetMonthName(m));
        }
        _cmbMonth.SelectedIndex = Math.Clamp(_initialMonth - 1, 0, 11);

        _spnYear = new SpinEdit { Value = _initialYear };
        _spnYear.Properties.MinValue = 2020;
        _spnYear.Properties.MaxValue = 2100;
        _spnYear.Properties.IsFloatValue = false;

        _spnLimit = new SpinEdit { Value = _initialLimit };
        _spnLimit.Properties.MinValue = 50m;
        _spnLimit.Properties.MaxValue = 100_000_000m;
        _spnLimit.Properties.Increment = 500m;
        _spnLimit.Properties.DisplayFormat.FormatString = "N2";
        _spnLimit.Properties.DisplayFormat.FormatType = FormatType.Numeric;

        _spnWarningPct = new SpinEdit { Value = _initialWarningPct };
        _spnWarningPct.Properties.MinValue = 50m;
        _spnWarningPct.Properties.MaxValue = 100m;
        _spnWarningPct.Properties.Increment = 5m;
        _spnWarningPct.Properties.DisplayFormat.FormatString = "N0";
        _spnWarningPct.Properties.DisplayFormat.FormatType = FormatType.Numeric;

        _txtNotes = new TextEdit();
        _txtNotes.Properties.NullValuePrompt = "İsteğe bağlı bütçe notu...";
        _txtNotes.Properties.MaxLength = 200;

        AddRow("Gider Kategorisi *", _lkpCategory);
        AddRow("Bütçe Ayı *", _cmbMonth);
        AddRow("Bütçe Yılı *", _spnYear);
        AddRow("Aylık Limit (₺) *", _spnLimit);
        AddRow("Uyarı Eşiği (%) *", _spnWarningPct);
        AddRow("Not", _txtNotes);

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

        var btnCancel = UiTheme.CreateOutlineButton("Vazgeç", 104, 36);
        btnCancel.Margin = new Padding(0, 0, 12, 0);
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        var btnSave = UiTheme.CreateActionButton("Limiti Kaydet", UiTheme.PrimaryIndigo, 148, 36);
        btnSave.Click += async (_, _) => await SaveBudgetAsync();

        footerStack.Controls.AddRange(new Control[] { btnCancel, btnSave });
        footer.Controls.Add(footerStack);

        Controls.Add(table);
        Controls.Add(footer);
        Controls.Add(headerStripe);

        ResumeLayout(false);
    }

    private async Task LoadCategoriesAsync()
    {
        try
        {
            var categories = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Categories.GetCategoriesAsync(CategoryType.Expense, onlyActive: true).ConfigureAwait(false);
            });

            _lkpCategory.Properties.DataSource = categories;
            _lkpCategory.Properties.DisplayMember = nameof(Category.Name);
            _lkpCategory.Properties.ValueMember = nameof(Category.Id);
            _lkpCategory.Properties.Columns.Clear();
            _lkpCategory.Properties.Columns.Add(new LookUpColumnInfo(nameof(Category.Name), "Kategori"));

            if (_preselectedCategoryId.HasValue && categories.Any(c => c.Id == _preselectedCategoryId.Value))
            {
                _lkpCategory.EditValue = _preselectedCategoryId.Value;
            }
            else if (categories.Count > 0)
            {
                _lkpCategory.EditValue = categories[0].Id;
            }
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Kategoriler yüklenemedi:\n{ex.Message}");
        }
    }

    private async Task SaveBudgetAsync()
    {
        if (_lkpCategory.EditValue is not int categoryId)
        {
            UiTheme.ShowError(this, "Lütfen bir gider kategorisi seçiniz.");
            return;
        }

        if (_spnLimit.Value <= 0)
        {
            UiTheme.ShowError(this, "Aylık bütçe limiti sıfırdan büyük olmalıdır.");
            return;
        }

        int year = (int)_spnYear.Value;
        int month = Math.Clamp(_cmbMonth.SelectedIndex + 1, 1, 12);
        decimal limit = Math.Round(_spnLimit.Value, 2);
        decimal warningPct = Math.Clamp(_spnWarningPct.Value, 10m, 100m);
        string? notes = string.IsNullOrWhiteSpace(_txtNotes.Text) ? null : _txtNotes.Text.Trim();

        try
        {
            SavedBudgetLimit = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Budgets.SetMonthlyBudgetAsync(categoryId, year, month, limit, warningPct, notes)
                    .ConfigureAwait(false);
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
            UiTheme.ShowError(this, $"Bütçe limiti kaydedilirken hata oluştu:\n{ex.Message}");
        }
    }
}
