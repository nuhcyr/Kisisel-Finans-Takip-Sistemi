using System.Security.Cryptography;
using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class AuthService
{
    private readonly AppDbContext _context;

    public AuthService(AppDbContext context)
    {
        _context = context;
    }

    public async Task EnsureDefaultUserAsync()
    {
        var demoUser = await _context.Users
            .FirstOrDefaultAsync(u => u.Username == "demo")
            .ConfigureAwait(false);

        if (demoUser is null)
        {
            demoUser = new AppUser
            {
                FullName = "Demo Kullanıcı",
                Username = "demo",
                Email = "demo@kisisfinans.local",
                PasswordHash = HashPassword("123456"),
                IsActive = true
            };

            _context.Users.Add(demoUser);
            await _context.SaveChangesAsync().ConfigureAwait(false);
        }

        // Eski/örnek verileri (UserId = NULL) demo kullanıcısına bağla ki yeni kayıt olan kullanıcılar temiz başlasın
        int demoId = demoUser.Id;
        await _context.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Accounts" SET "UserId" = {demoId} WHERE "UserId" IS NULL""").ConfigureAwait(false);
        await _context.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Transactions" SET "UserId" = {demoId} WHERE "UserId" IS NULL""").ConfigureAwait(false);
        await _context.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "BudgetLimits" SET "UserId" = {demoId} WHERE "UserId" IS NULL""").ConfigureAwait(false);
        await _context.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "SavingsGoals" SET "UserId" = {demoId} WHERE "UserId" IS NULL""").ConfigureAwait(false);
    }

    public async Task<AppUser> RegisterAsync(string fullName, string username, string email, string password)
    {
        fullName = (fullName ?? string.Empty).Trim();
        username = (username ?? string.Empty).Trim().ToLowerInvariant();
        email = (email ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2)
            throw new DomainException("Lütfen geçerli bir Ad Soyad giriniz.");

        if (string.IsNullOrWhiteSpace(username) || username.Length < 3)
            throw new DomainException("Kullanıcı adı en az 3 karakter olmalıdır.");

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainException("Lütfen geçerli bir e-posta adresi giriniz.");

        if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
            throw new DomainException("Şifre en az 4 karakter olmalıdır.");

        bool usernameExists = await _context.Users
            .AnyAsync(u => u.Username.ToLower() == username)
            .ConfigureAwait(false);
        if (usernameExists)
            throw new DomainException($"'{username}' kullanıcı adı zaten kayıtlı.");

        bool emailExists = await _context.Users
            .AnyAsync(u => u.Email.ToLower() == email)
            .ConfigureAwait(false);
        if (emailExists)
            throw new DomainException($"'{email}' e-posta adresi zaten kayıtlı.");

        var user = new AppUser
        {
            FullName = fullName,
            Username = username,
            Email = email,
            PasswordHash = HashPassword(password),
            IsActive = true,
            LastLoginAt = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return user;
    }

    public async Task<AppUser> LoginAsync(string usernameOrEmail, string password)
    {
        var key = (usernameOrEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(password))
            throw new DomainException("Kullanıcı adı/e-posta ve şifre boş bırakılamaz.");

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Username.ToLower() == key || u.Email.ToLower() == key)
            .ConfigureAwait(false);

        if (user is null || !user.IsActive || !VerifyPassword(password, user.PasswordHash))
            throw new DomainException("Kullanıcı adı veya şifre hatalı.");

        user.LastLoginAt = DateTime.UtcNow;
        user.MarkAsUpdated();
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return user;
    }

    public static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split('.');
        if (parts.Length != 2)
            return false;

        try
        {
            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expectedHash = Convert.FromBase64String(parts[1]);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}
