using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using KisiselFinans.Business.Services;
using KisiselFinans.Data.Configuration;
using KisiselFinans.Data.Context;
using KisiselFinans.Data.Seed;
using KisiselFinans.UI.Dialogs;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
        {
            Task.Run(async () =>
            {
                var seedOptions = DatabaseConfig.CreateDbContextOptions();
                await using var seedContext = new AppDbContext(seedOptions);
                await DatabaseInitializer.InitializeAndSeedAsync(seedContext).ConfigureAwait(false);
            }).GetAwaiter().GetResult();
            return;
        }

        // DirectX donanım hızlandırması ve modern WXI vektör teması (Form oluşturulmadan önce aktif edilir)
        WindowsFormsSettings.ForceDirectXPaint();
        ApplicationConfiguration.Initialize();

        WindowsFormsSettings.DefaultFont = UiTheme.FontRegular;
        WindowsFormsSettings.DefaultMenuFont = UiTheme.FontRegular;
        WindowsFormsSettings.ScrollUIMode = ScrollUIMode.Fluent;
        WindowsFormsSettings.AllowHoverAnimation = DefaultBoolean.True;
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, SkinSvgPalette.WXI.Default);

        try
        {
            Task.Run(async () =>
            {
                var options = DatabaseConfig.CreateDbContextOptions();
                await using var dbContext = new AppDbContext(options);
                await DatabaseInitializer.InitializeAndSeedAsync(dbContext).ConfigureAwait(false);
                var authService = new AuthService(dbContext);
                await authService.EnsureDefaultUserAsync().ConfigureAwait(false);
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"PostgreSQL (NtpProje) veritabanı başlatılırken bir hata oluştu:\n\n{ex.Message}\n\n" +
                "Lütfen PostgreSQL servisinin çalıştığından ve appsettings.json bağlantı bilgilerinin doğru olduğundan emin olun.",
                "Veritabanı Bağlantı Uyarısı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        while (true)
        {
            KisiselFinans.Core.Common.UserSession.CurrentUserId = null;

            using var loginForm = new LoginForm();
            if (loginForm.ShowDialog() != DialogResult.OK || loginForm.AuthenticatedUser is null)
                break;

            KisiselFinans.Core.Common.UserSession.CurrentUserId = loginForm.AuthenticatedUser.Id;

            using var mainForm = new MainForm(loginForm.AuthenticatedUser);
            Application.Run(mainForm);

            KisiselFinans.Core.Common.UserSession.CurrentUserId = null;

            if (!mainForm.LogoutRequested)
                break;
        }
    }
}
