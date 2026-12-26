namespace KisiselFinans.Core.Common;

/// <summary>
/// Uygulamada o an oturum açmış kullanıcının kimliğini taşır.
/// AppDbContext global sorgu filtreleri ve kayıt damgalama bu değer üzerinden çalışır.
/// </summary>
public static class UserSession
{
    public static int? CurrentUserId { get; set; }
}
