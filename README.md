# Kişisel Finans ve Bütçe Takip Sistemi

Fırat Üniversitesi Teknoloji Fakültesi Yazılım Mühendisliği Bölümü **YMH219 – Nesne Tabanlı Programlama** dersi kapsamında geliştirilmiş, **C# (.NET 8)**, **DevExpress WinForms (WXI)**, **PostgreSQL (EF Core 8)** ve **Google Gemini AI** destekli masaüstü kişisel finans yönetimi uygulamasıdır.

## Özellikler

- **Çok Kullanıcılı Giriş & Kayıt (`Users`):** PBKDF2-SHA256 tuzlu şifre hash'leme ve EF Core Global Query Filters ile her kullanıcının kendi hesap, işlem, bütçe ve kumbara verilerinin tam izolasyonu.
- **Genel Durum (Dashboard) & Hızlı İşlem Paneli:** Net varlık özeti, varlık kırılımı, 6 aylık `SplineArea` grafiği, aktif abonelikler, birikim kumbaraları ve tek tıkla gider/gelir/transfer ekleme.
- **İşlemler (Gelir / Gider / Virman):** TPH (Table-Per-Hierarchy) kalıtım modeli, gelişmiş filtreleme, gruplama, alt toplamlı `GridControl` ve Excel/PDF dışa aktarım.
- **Hesaplar ve Virman:** Nakit, banka, kredi kartı ve birikim hesapları ekleme/güncelleme, aynı para birimindeki hesaplar arasında anlık virman.
- **Abonelikler ve Düzenli Ödemeler:** Kart görünümü, anlık aktif/pasif geçişi, aynı tarihteki sıradaki ödemelerin toplu gösterimi.
- **Bütçe Limitleri ve Birikim Kumbaraları:** Kategori bazlı aylık limitler, `%80` sınır ve aşım uyarıları, ilerleme çubuklu birikim hedefleri.
- **Analizler ve Raporlar:** Tasarruf oranı, günlük ortalama harcama, sütun + spline trend grafiği, bütçe kıyası ve tek tıkla **PDF / Excel** rapor çıktısı.
- **Finans Asistanı (Gemini AI):** Kullanıcının kendi finansal özetine duyarlı Türkçe sohbet asistanı.

## Katmanlı Mimari

- `KisiselFinans.Core` — Varlıklar (`BaseEntity`, `AppUser`, `Account`, `Category`, `FinancialTransaction` → `IncomeTransaction` / `ExpenseTransaction` / `TransferTransaction`, `BudgetLimit`, `SavingsGoal`), enum'lar ve domain kuralları.
- `KisiselFinans.Data` — `AppDbContext`, Fluent API konfigürasyonları, EF Core migration'ları ve başlangıç (seed) verileri.
- `KisiselFinans.Business` — İş servisleri (`AccountService`, `TransactionService`, `BudgetService`, `SavingsGoalService`, `DashboardService`, `AuthService`, `FinanceServiceScope`).
- `KisiselFinans.UI` — DevExpress WinForms WXI arayüzü, önbellekli `NavigationFrame` modülleri ve `GeminiChatService`.

## Kurulum ve Çalıştırma

1. **Gereksinimler:** `.NET 8 SDK` (Windows), `PostgreSQL 14+` ve `DevExpress WinForms 25.2.12`.
2. **Veritabanı:** `KisiselFinans.UI/appsettings.json` içindeki `ConnectionStrings:DefaultConnection` bağlantısını kendi PostgreSQL sunucunuza göre düzenleyin (varsayılan veritabanı adı: `NtpProje`). Uygulama ilk açılışta migration'ları otomatik uygular.
3. **Gemini API Anahtarı (İsteğe Bağlı):** `KisiselFinans.UI/appsettings.Local.json` dosyası oluşturup kendi Google AI Studio anahtarınızı ekleyin (`.gitignore` tarafından korunur):
   ```json
   {
     "Gemini": {
       "ApiKey": "BURAYA_GEMINI_API_ANAHTARINIZ",
       "Model": "gemini-flash-latest"
     }
   }
   ```
4. **Çalıştırma:**
   ```powershell
   dotnet run --project KisiselFinans.UI
   ```
5. **Demo Giriş Bilgileri:** Kullanıcı Adı `demo` — Şifre `123456` (veya *Kayıt Ol* sekmesinden sıfır yeni hesap oluşturabilirsiniz).

## Geliştiren

- **Nuh ÇAYIR** — 220541008 (Fırat Üniversitesi, Yazılım Mühendisliği)
