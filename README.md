# Kişisel Finans ve Bütçe Takip Sistemi

**C# (.NET 8)**, **DevExpress WinForms (WXI)**, **PostgreSQL (EF Core 8)** ve **Google Gemini AI** teknolojileriyle geliştirilmiş, çok kullanıcılı ve katmanlı mimariye sahip masaüstü kişisel finans yönetimi uygulamasıdır.

## Ekran Görüntüleri

> Uygulama ekran görüntülerini `docs/screenshots/` klasörüne ekleyerek aşağıdaki alanlarda görüntüleyebilirsiniz.

| Genel Durum (Dashboard) | İşlemler & Filtreleme |
| :---: | :---: |
| ![Genel Durum](docs/screenshots/dashboard.png) | ![İşlemler](docs/screenshots/transactions.png) |

| Hesaplar & Virman | Analizler, Raporlar & Gemini AI |
| :---: | :---: |
| ![Hesaplar ve Virman](docs/screenshots/accounts.png) | ![Analizler ve AI Asistan](docs/screenshots/analytics.png) |

## Öne Çıkan Özellikler

- **Çok Kullanıcılı Oturum & Veri İzolasyonu:** PBKDF2-SHA256 tuzlu şifre hash'leme ve EF Core Global Query Filters ile her kullanıcının hesap, işlem, bütçe ve kumbara verileri birbirinden tamamen izole edilir.
- **Genel Durum (Dashboard) & Hızlı İşlem Paneli:** Net varlık özeti, varlık kırılımı, 6 aylık `SplineArea` varlık eğrisi, aktif abonelikler, birikim kumbaraları ve tek tıkla gider/gelir/transfer ekleme.
- **İşlemler (Gelir / Gider / Virman):** TPH (Table-Per-Hierarchy) kalıtım modeli, gelişmiş filtreleme, gruplama, alt toplamlı `GridControl` ve Excel/PDF dışa aktarım.
- **Hesaplar ve Virman:** Nakit, banka, kredi kartı ve birikim hesapları ekleme/düzenleme ve aynı para birimindeki hesaplar arasında anlık virman.
- **Abonelikler ve Düzenli Ödemeler:** Kart görünümü, anlık aktif/pasif yönetimi ve aynı güne denk gelen sıradaki ödemelerin toplu özeti.
- **Bütçe Limitleri ve Birikim Kumbaraları:** Kategori bazlı aylık limitler, `%80` sınır/aşım uyarıları ve ilerleme çubuklu birikim hedefleri.
- **Analizler ve Raporlar:** Tasarruf oranı, günlük ortalama harcama, sütun + spline trend grafiği, bütçe kıyası ve tek tıkla **PDF / Excel (`.xlsx`)** rapor çıktısı.
- **Finans Asistanı (Gemini AI):** Kullanıcının kendi finansal özetine duyarlı, isteğe bağlı bağlam paylaşımı destekli Türkçe sohbet asistanı.

## Katmanlı Mimari

- **`KisiselFinans.Core`** — Temel varlıklar (`BaseEntity`, `AppUser`, `Account`, `Category`, `FinancialTransaction` → `IncomeTransaction` / `ExpenseTransaction` / `TransferTransaction`, `BudgetLimit`, `SavingsGoal`), enum'lar ve domain kuralları.
- **`KisiselFinans.Data`** — `AppDbContext`, Fluent API konfigürasyonları, EF Core Code-First migration'ları ve başlangıç verileri.
- **`KisiselFinans.Business`** — İş mantığı servisleri (`AccountService`, `TransactionService`, `BudgetService`, `SavingsGoalService`, `DashboardService`, `AuthService`).
- **`KisiselFinans.UI`** — DirectX hızlandırmalı DevExpress WinForms (WXI) arayüzü, önbellekli modül geçişleri ve Gemini AI istemcisi.

## Kurulum ve Çalıştırma

### Gereksinimler
- **.NET 8 SDK** (Windows)
- **PostgreSQL 14+**
- **DevExpress WinForms (25.2.x):** Ticari bir kütüphane olduğu için projeyi derlemek üzere geçerli bir DevExpress lisansı (veya deneme sürümü) ile yerel/özel NuGet kaynağının yapılandırılmış olması gerekir.

### Adımlar

1. **Veritabanı Yapılandırması:**  
   `KisiselFinans.UI/appsettings.json` dosyasındaki `ConnectionStrings:DefaultConnection` satırını kendi PostgreSQL sunucu, veritabanı, kullanıcı adı ve şifre bilgilerinize göre güncelleyin. Uygulama ilk açılışta EF Core migration'larını otomatik olarak uygular.

2. **Gemini API Anahtarı (İsteğe Bağlı):**  
   Yapay zeka sohbet özelliğini kullanmak için `KisiselFinans.UI/appsettings.Local.json` dosyasını oluşturup kendi Google AI Studio anahtarınızı ekleyin (bu dosya `.gitignore` ile korunur ve repoya gönderilmez):
   ```json
   {
     "Gemini": {
       "ApiKey": "BURAYA_GEMINI_API_ANAHTARINIZ",
       "Model": "gemini-flash-latest"
     }
   }
   ```

3. **Uygulamayı Başlatma:**
   ```powershell
   dotnet run --project KisiselFinans.UI
   ```

4. **İlk Giriş:**  
   Açılış ekranındaki **Kayıt Ol** sekmesinden kendi kullanıcı hesabınızı oluşturarak sıfır ve temiz bir finans paneliyle hemen başlayabilirsiniz. *(Yerel geliştirme/test amaçlı örnek veriler ilk kurulumda otomatik olarak seed edilir.)*

## Geliştiren

- **Nuh ÇAYIR** — Fırat Üniversitesi, Teknoloji Fakültesi, Yazılım Mühendisliği
