using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using KisiselFinans.Business.Services;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Dialogs;

/// <summary>
/// WXI Açık Tema Giriş Yap / Kayıt Ol ekranı.
/// PostgreSQL (NtpProje) Users tablosuna PBKDF2 şifre doğrulaması ile bağlanır.
/// </summary>
public sealed class LoginForm : XtraForm
{
    private bool _isRegisterMode;

    private HtmlContentControl _tabsHtml = null!;
    private PanelControl _formHost = null!;
    private TablePanel _loginTable = null!;
    private TablePanel _registerTable = null!;

    // Giriş alanları
    private TextEdit _txtLoginUser = null!;
    private TextEdit _txtLoginPass = null!;
    private SimpleButton _btnLogin = null!;

    // Kayıt alanları
    private TextEdit _txtRegFullName = null!;
    private TextEdit _txtRegUsername = null!;
    private TextEdit _txtRegEmail = null!;
    private TextEdit _txtRegPass = null!;
    private TextEdit _txtRegPassConfirm = null!;
    private SimpleButton _btnRegister = null!;

    public AppUser? AuthenticatedUser { get; private set; }

    public LoginForm()
    {
        BuildUi();
        Shown += async (_, _) => await EnsureDemoUserReadyAsync();
    }

    private void BuildUi()
    {
        SuspendLayout();

        Text = "Kişisel Finans — Giriş Yap / Kayıt Ol";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(820, 520);
        Appearance.BackColor = UiTheme.CanvasBackground;
        Appearance.Options.UseBackColor = true;

        var rootSplit = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        rootSplit.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 330F));
        rootSplit.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        rootSplit.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        // Sol Marka & Bilgilendirme Paneli
        var leftBanner = UiTheme.CreateHtmlPanel(LeftBannerCss);
        leftBanner.Dock = DockStyle.Fill;
        leftBanner.BackColor = UiTheme.PrimaryIndigo;
        leftBanner.Appearance.BackColor = UiTheme.PrimaryIndigo;
        leftBanner.HtmlTemplate.Template =
            """
            <div class="banner">
                <div>
                    <div class="logo-row">
                        <div class="logo-box">₺</div>
                        <div>
                            <div class="b-name">Kişisel Finans</div>
                            <div class="b-sub">Bütçe & Varlık Yönetimi</div>
                        </div>
                    </div>
                    <div class="b-hero">Gelir, gider, abonelik ve birikimlerinizi tek yerden yönetin.</div>
                    <div class="b-list">
                        <div class="b-item">✓ Hesaplar ve anlık virman takibi</div>
                        <div class="b-item">✓ Kategori bütçe limitleri ve uyarılar</div>
                        <div class="b-item">✓ PDF / Excel analiz ve rapor çıktıları</div>
                    </div>
                </div>
                <div class="demo-box">
                    <div class="d-title">Hızlı Demo Girişi</div>
                    <div class="d-line">Kullanıcı: <b>demo</b>  •  Şifre: <b>123456</b></div>
                </div>
            </div>
            """;

        // Sağ Form Kartı
        var rightCard = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(34, 28, 34, 24)
        };
        rightCard.LookAndFeel.UseDefaultLookAndFeel = false;
        rightCard.LookAndFeel.Style = LookAndFeelStyle.Flat;
        rightCard.Appearance.BackColor = UiTheme.CardBackground;
        rightCard.Appearance.Options.UseBackColor = true;

        var rightLayout = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        rightLayout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        rightLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 44F));
        rightLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 16F));
        rightLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _tabsHtml = UiTheme.CreateHtmlPanel(TabsCss, OnTabClicked);
        _tabsHtml.BackColor = UiTheme.CardBackground;
        _tabsHtml.Appearance.BackColor = UiTheme.CardBackground;

        _formHost = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(0)
        };
        _formHost.LookAndFeel.UseDefaultLookAndFeel = false;
        _formHost.LookAndFeel.Style = LookAndFeelStyle.Flat;
        _formHost.Appearance.BackColor = UiTheme.CardBackground;
        _formHost.Appearance.Options.UseBackColor = true;

        _loginTable = BuildLoginTable();
        _registerTable = BuildRegisterTable();
        _registerTable.Visible = false;

        _formHost.Controls.Add(_loginTable);
        _formHost.Controls.Add(_registerTable);

        rightLayout.Controls.Add(_tabsHtml);
        rightLayout.SetCell(_tabsHtml, 0, 0);
        rightLayout.Controls.Add(_formHost);
        rightLayout.SetCell(_formHost, 2, 0);
        rightCard.Controls.Add(rightLayout);

        rootSplit.Controls.Add(leftBanner);
        rootSplit.SetCell(leftBanner, 0, 0);
        rootSplit.Controls.Add(rightCard);
        rootSplit.SetCell(rightCard, 0, 1);

        Controls.Add(rootSplit);
        RenderTabs();
        AcceptButton = _btnLogin;
        ResumeLayout(false);
    }

    private TablePanel BuildLoginTable()
    {
        var tbl = new TablePanel { Dock = DockStyle.Fill, BackColor = UiTheme.CardBackground };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int r = 0;
        void Add(Control c, float h)
        {
            tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, h));
            c.Dock = DockStyle.Fill;
            tbl.Controls.Add(c);
            tbl.SetCell(c, r++, 0);
        }

        Add(MakeTitle("Tekrar Hoş Geldiniz"), 30F);
        Add(MakeSubtitle("Hesabınıza giriş yaparak finansal özetinize ulaşın"), 26F);
        Add(MakeLabel("Kullanıcı Adı veya E-posta"), 26F);

        _txtLoginUser = new TextEdit { Margin = new Padding(0, 2, 0, 6) };
        _txtLoginUser.Properties.NullValuePrompt = "Örn: demo veya ornek@mail.com";
        _txtLoginUser.Text = "demo";
        Add(_txtLoginUser, 38F);

        Add(MakeLabel("Şifre"), 24F);

        _txtLoginPass = new TextEdit { Margin = new Padding(0, 2, 0, 10) };
        _txtLoginPass.Properties.NullValuePrompt = "Şifrenizi giriniz";
        _txtLoginPass.Properties.UseSystemPasswordChar = true;
        Add(_txtLoginPass, 40F);

        _btnLogin = UiTheme.CreateActionButton("Giriş Yap", UiTheme.PrimaryIndigo, 200, 42);
        _btnLogin.Margin = new Padding(0, 8, 0, 6);
        _btnLogin.Click += async (_, _) => await PerformLoginAsync();
        Add(_btnLogin, 56F);

        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));
        return tbl;
    }

    private TablePanel BuildRegisterTable()
    {
        var tbl = new TablePanel { Dock = DockStyle.Fill, BackColor = UiTheme.CardBackground };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));

        int r = 0;
        void Add(Control c, float h)
        {
            tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, h));
            c.Dock = DockStyle.Fill;
            tbl.Controls.Add(c);
            tbl.SetCell(c, r++, 0);
        }

        Add(MakeTitle("Yeni Hesap Oluştur"), 28F);
        Add(MakeLabel("Ad Soyad *"), 20F);
        _txtRegFullName = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtRegFullName.Properties.NullValuePrompt = "Örn: Ahmet Yılmaz";
        Add(_txtRegFullName, 34F);

        Add(MakeLabel("Kullanıcı Adı *"), 20F);
        _txtRegUsername = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtRegUsername.Properties.NullValuePrompt = "Örn: ahmetyilmaz";
        Add(_txtRegUsername, 34F);

        Add(MakeLabel("E-posta *"), 20F);
        _txtRegEmail = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtRegEmail.Properties.NullValuePrompt = "Örn: ahmet@mail.com";
        Add(_txtRegEmail, 34F);

        Add(MakeLabel("Şifre *"), 20F);
        _txtRegPass = new TextEdit { Margin = new Padding(0, 2, 0, 4) };
        _txtRegPass.Properties.NullValuePrompt = "En az 4 karakter";
        _txtRegPass.Properties.UseSystemPasswordChar = true;
        Add(_txtRegPass, 34F);

        Add(MakeLabel("Şifre Tekrar *"), 20F);
        _txtRegPassConfirm = new TextEdit { Margin = new Padding(0, 2, 0, 6) };
        _txtRegPassConfirm.Properties.NullValuePrompt = "Şifrenizi tekrar giriniz";
        _txtRegPassConfirm.Properties.UseSystemPasswordChar = true;
        Add(_txtRegPassConfirm, 36F);

        _btnRegister = UiTheme.CreateActionButton("Kayıt Ol ve Giriş Yap", UiTheme.PrimaryIndigo, 200, 40);
        _btnRegister.Margin = new Padding(0, 4, 0, 4);
        _btnRegister.Click += async (_, _) => await PerformRegisterAsync();
        Add(_btnRegister, 48F);

        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));
        return tbl;
    }

    private static LabelControl MakeTitle(string text) => new()
    {
        Text = text,
        Font = new Font(UiTheme.PrimaryFontFamily, 14F, FontStyle.Bold),
        ForeColor = UiTheme.TextPrimary,
        AutoSizeMode = LabelAutoSizeMode.None
    };

    private static LabelControl MakeSubtitle(string text) => new()
    {
        Text = text,
        Font = UiTheme.FontSubtitle,
        ForeColor = UiTheme.TextSecondary,
        AutoSizeMode = LabelAutoSizeMode.None
    };

    private static LabelControl MakeLabel(string text)
    {
        var lbl = new LabelControl
        {
            Text = text,
            Font = UiTheme.FontCardLabel,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Bottom;
        return lbl;
    }

    private void OnTabClicked(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        if (id == "tab_login" && _isRegisterMode)
        {
            _isRegisterMode = false;
            SwitchMode();
        }
        else if (id == "tab_register" && !_isRegisterMode)
        {
            _isRegisterMode = true;
            SwitchMode();
        }
    }

    private void SwitchMode()
    {
        _formHost.SuspendLayout();
        _loginTable.Visible = !_isRegisterMode;
        _registerTable.Visible = _isRegisterMode;
        AcceptButton = _isRegisterMode ? _btnRegister : _btnLogin;
        _formHost.ResumeLayout(true);
        RenderTabs();
    }

    private void RenderTabs()
    {
        string logCls = !_isRegisterMode ? "t-btn t-active" : "t-btn";
        string regCls = _isRegisterMode ? "t-btn t-active" : "t-btn";
        _tabsHtml.HtmlTemplate.Template =
            $"""
            <div class="t-wrap">
                <div class="t-col"><div id="tab_login" class="{logCls}">Giriş Yap</div></div>
                <div class="t-col"><div id="tab_register" class="{regCls}">Kayıt Ol</div></div>
            </div>
            """;
    }

    private async Task EnsureDemoUserReadyAsync()
    {
        try
        {
            await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                await scope.Auth.EnsureDefaultUserAsync().ConfigureAwait(false);
            });
            _txtLoginPass.Focus();
        }
        catch
        {
        }
    }

    private async Task PerformLoginAsync()
    {
        try
        {
            _btnLogin.Enabled = false;
            var userKey = _txtLoginUser.Text ?? string.Empty;
            var pass = _txtLoginPass.Text ?? string.Empty;

            AuthenticatedUser = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Auth.LoginAsync(userKey, pass).ConfigureAwait(false);
            });

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(this, dex.Message, "Giriş Başarısız");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Giriş yapılırken hata oluştu:\n{ex.InnerException?.Message ?? ex.Message}");
        }
        finally
        {
            _btnLogin.Enabled = true;
        }
    }

    private async Task PerformRegisterAsync()
    {
        var pass = _txtRegPass.Text ?? string.Empty;
        var passConfirm = _txtRegPassConfirm.Text ?? string.Empty;
        if (!string.Equals(pass, passConfirm, StringComparison.Ordinal))
        {
            UiTheme.ShowError(this, "Girilen şifreler birbiriyle eşleşmiyor.", "Kayıt Uyarısı");
            return;
        }

        try
        {
            _btnRegister.Enabled = false;
            var fullName = _txtRegFullName.Text ?? string.Empty;
            var username = _txtRegUsername.Text ?? string.Empty;
            var email = _txtRegEmail.Text ?? string.Empty;

            AuthenticatedUser = await Task.Run(async () =>
            {
                using var scope = FinanceServiceScope.Create();
                return await scope.Auth.RegisterAsync(fullName, username, email, pass).ConfigureAwait(false);
            });

            UiTheme.ShowInfo(this, $"Hoş geldiniz {AuthenticatedUser.FullName}! Hesabınız başarıyla oluşturuldu.", "Kayıt Başarılı");
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DomainException dex)
        {
            UiTheme.ShowError(this, dex.Message, "Kayıt Uyarısı");
        }
        catch (Exception ex)
        {
            UiTheme.ShowError(this, $"Kayıt olunurken hata oluştu:\n{ex.InnerException?.Message ?? ex.Message}");
        }
        finally
        {
            _btnRegister.Enabled = true;
        }
    }

    private const string LeftBannerCss = """
        .banner {
            background-color: #4F46E5;
            color: #FFFFFF;
            padding: 28px 24px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            overflow: hidden;
        }
        .logo-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 12px;
            margin-bottom: 24px;
        }
        .logo-box {
            width: 42px;
            height: 42px;
            border-radius: 12px;
            background-color: #FFFFFF;
            color: #4F46E5;
            font-size: 16pt;
            font-weight: bold;
            text-align: center;
            padding-top: 6px;
        }
        .b-name { font-size: 13pt; font-weight: bold; color: #FFFFFF; }
        .b-sub { font-size: 8.5pt; color: #C7D2FE; }
        .b-hero {
            font-size: 13.5pt;
            font-weight: bold;
            color: #FFFFFF;
            margin-bottom: 18px;
        }
        .b-list {
            display: flex;
            flex-direction: column;
            gap: 9px;
        }
        .b-item { font-size: 9pt; color: #E0E7FF; }
        .demo-box {
            background-color: #4338CA;
            border: 1px solid #6366F1;
            border-radius: 11px;
            padding: 11px 13px;
        }
        .d-title { font-size: 8.2pt; font-weight: bold; color: #C7D2FE; margin-bottom: 3px; }
        .d-line { font-size: 8.8pt; color: #FFFFFF; }
        """;

    private const string TabsCss = """
        .t-wrap {
            display: flex;
            flex-direction: row;
            justify-content: space-between;
            background-color: #F1F5F9;
            border-radius: 10px;
            padding: 4px;
            overflow: hidden;
        }
        .t-col { width: 49%; padding: 0; border: 0; }
        .t-btn {
            text-align: center;
            padding: 7px 6px;
            border-radius: 8px;
            font-size: 9.5pt;
            font-weight: bold;
            color: #64748B;
            cursor: pointer;
        }
        .t-btn:hover { color: #0F172A; }
        .t-active { background-color: #FFFFFF; color: #4F46E5; }
        """;
}
