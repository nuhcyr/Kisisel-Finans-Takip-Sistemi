using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KisiselFinans.Data.Configuration;

/// <summary>
/// PostgreSQL bağlantı dizesini tek bir merkezi noktadan (appsettings.json) okur.
/// Hem çalışma zamanında (WinForms) hem de tasarım zamanında (dotnet ef migration) çalışır.
/// </summary>
public static class DatabaseConfig
{
    public const string DefaultFallbackConnectionString =
        "Host=localhost;Port=5432;Database=NtpProje;Username=postgres;Password=1";

    public static string GetConnectionString()
    {
        var envOverride = Environment.GetEnvironmentVariable("KISISEL_FINANS_CONNECTION");
        if (!string.IsNullOrWhiteSpace(envOverride))
            return envOverride;

        var appSettingsPath = ResolveAppSettingsPath();
        if (appSettingsPath is not null)
        {
            var configuration = new ConfigurationBuilder()
                .AddJsonFile(appSettingsPath, optional: true, reloadOnChange: false)
                .Build();

            var configured = configuration.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrWhiteSpace(configured))
                return configured;
        }

        return DefaultFallbackConnectionString;
    }

    public static DbContextOptions<AppDbContext> CreateDbContextOptions(string? connectionString = null)
    {
        var resolvedConnection = string.IsNullOrWhiteSpace(connectionString)
            ? GetConnectionString()
            : connectionString;

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(resolvedConnection);
        return optionsBuilder.Options;
    }

    private static string? ResolveAppSettingsPath()
    {
        var searchRoots = new[]
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        foreach (var root in searchRoots)
        {
            var current = new DirectoryInfo(root);
            while (current is not null)
            {
                var directCandidate = Path.Combine(current.FullName, "appsettings.json");
                if (File.Exists(directCandidate))
                    return directCandidate;

                var uiProjectCandidate = Path.Combine(current.FullName, "KisiselFinans.UI", "appsettings.json");
                if (File.Exists(uiProjectCandidate))
                    return uiProjectCandidate;

                current = current.Parent;
            }
        }

        return null;
    }
}
