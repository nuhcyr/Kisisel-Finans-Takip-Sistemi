using KisiselFinans.Data.Configuration;
using Microsoft.EntityFrameworkCore.Design;

namespace KisiselFinans.Data.Context;

/// <summary>
/// 'dotnet ef migrations' ve Package Manager Console komutlarının tasarım zamanında
/// AppDbContext örneği oluşturabilmesini sağlar.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = DatabaseConfig.CreateDbContextOptions();
        return new AppDbContext(options);
    }
}
