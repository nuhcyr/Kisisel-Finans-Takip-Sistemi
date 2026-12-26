using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Dialogs;

/// <summary>
/// Saf DevExpress WXI kontrolleriyle Birikim Kumbarası oluşturma veya mevcut kumbaraya birikim ekleme penceresi.
/// </summary>
public class GoalEditDialog : XtraForm
{
    private readonly int? _existingGoalId;
    private readonly string? _existingGoalTitle;

    private TextEdit _txtTitle = null!;
    private SpinEdit _spnTarget = null!;
    private SpinEdit _spnAmount = null!;
    private ComboBoxEdit _cmbColor = null!;

    public SavingsGoal? SavedGoal { get; private set; }

    public GoalEditDialog(int? existingGoalId = null, string? existingGoalTitle = null)
    {
        _existingGoalId = existingGoalId;
        _existingGoalTitle = existingGoalTitle;
        BuildUi();
    }

    private void BuildUi()
    {
        SuspendLayout();

        bool isContributionOnly = _existingGoalId.HasValue;
        Text = isContributionOnly
            ? $"Kumbaraya Birikim Ekle — {_existingGoalTitle}"
            : "Yeni Birikim Kumbarası / Hedef Oluştur";

        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, isContributionOnly ? 210 : 340);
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
            Padding = new Padding(24, 18, 24, 12),
            BackColor = UiTheme.CardBackground
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 165F));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int row = 0;
        void AddRow(string caption, Control editor)
        {
            table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 42F));
            var lbl = new LabelControl
            {
                Text = caption,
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

        _spnAmount = new SpinEdit { Value = isContributionOnly ? 1000m : 0m };
        _spnAmount.Properties.MinValue = 0m;
        _spnAmount.Properties.MaxValue = 100_000_000m;
        _spnAmount.Properties.Increment = 500m;
        _spnAmount.Properties.DisplayFormat.FormatString = "N2";
        _spnAmount.Properties.DisplayFormat.FormatType = FormatType.Numeric;

        if (isContributionOnly)
        {
            AddRow("Eklenecek Birikim (₺) *", _spnAmount);
        }
        else
        {
            _txtTitle = new TextEdit();
            _txtTitle.Properties.NullValuePrompt = "Örn: Ev Peşinatı, Yaz Tatili, Acil Fon...";
            _txtTitle.Properties.MaxLength = 120;

            _spnTarget = new SpinEdit { Value = 25000m };
            _spnTarget.Properties.MinValue = 100m;
            _spnTarget.Properties.MaxValue = 100_000_000m;
            _spnTarget.Properties.Increment = 1000m;
            _spnTarget.Properties.DisplayFormat.FormatString = "N2";
            _spnTarget.Properties.DisplayFormat.FormatType = FormatType.Numeric;

            _cmbColor = new ComboBoxEdit();
            _cmbColor.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            _cmbColor.Properties.Items.AddRange(new object[]
            {
                "Mavi (#2563EB)",
                "İndigo (#4F46E5)",
                "Yeşil (#059669)",
                "Kehribar (#D97706)"
            });
            _cmbColor.SelectedIndex = 0;

            AddRow("Kumbara / Hedef Adı *", _txtTitle);
            AddRow("Hedef Tutar (₺) *", _spnTarget);
            AddRow("Başlangıç Birikimi (₺)", _spnAmount);
            AddRow("Kumbara Rengi", _cmbColor);
        }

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

        var btnSave = UiTheme.CreateActionButton(
            isContributionOnly ? "Birikimi Ekle" : "Kumbarayı Oluştur",
            UiTheme.PrimaryBlue,
            155,
            36);
        btnSave.Click += async (_, _) => await SaveAsync();

        footerStack.Controls.AddRange(new Control[] { btnCancel, btnSave });
        footer.Controls.Add(footerStack);

        Controls.Add(table);
        Controls.Add(footer);
        Controls.Add(headerStripe);

        ResumeLayout(false);
    }

    private async Task SaveAsync()
    {
        try
        {
            if (_existingGoalId.HasValue)
            {
                var addVal = _spnAmount.Value;
                SavedGoal = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Goals.AddContributionAsync(_existingGoalId.Value, addVal).ConfigureAwait(false);
                });
            }
            else
            {
                var colorHex = _cmbColor.SelectedIndex switch
                {
                    1 => "#4F46E5",
                    2 => "#059669",
                    3 => "#D97706",
                    _ => "#2563EB"
                };

                var title = _txtTitle.Text ?? string.Empty;
                var target = _spnTarget.Value;
                var init = _spnAmount.Value;

                SavedGoal = await Task.Run(async () =>
                {
                    using var scope = FinanceServiceScope.Create();
                    return await scope.Goals.CreateGoalAsync(title, target, init, colorHex).ConfigureAwait(false);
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
            UiTheme.ShowError(this, $"Kumbara kaydedilirken hata oluştu:\n{ex.Message}");
        }
    }
}
