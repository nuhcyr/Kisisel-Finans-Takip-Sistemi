# Kişisel Finans ve Bütçe Takip Sistemi

**C# (.NET 8)**, **DevExpress WinForms**, **PostgreSQL** ve **Google Gemini AI** kullanılarak geliştirilmiş, çok kullanıcılı masaüstü kişisel finans ve bütçe yönetimi uygulaması.

## Ekran Görüntüleri

| Genel Durum | İşlemler |
| :---: | :---: |
| ![Genel Durum](docs/screenshots/dashboard.png) | ![İşlemler](docs/screenshots/transactions.png) |

| Hesaplar ve Virman | Analizler ve Raporlar |
| :---: | :---: |
| ![Hesaplar ve Virman](docs/screenshots/accounts.png) | ![Analizler ve Raporlar](docs/screenshots/analytics.png) |

## Özellikler

- **Çok Kullanıcılı Oturum ve Veri İzolasyonu:** Güvenli şifre saklama ve kullanıcı bazlı sorgu filtreleri sayesinde her kullanıcı yalnızca kendi finans verilerini görür ve yönetir.
- **Genel Durum ve Hızlı İşlem Paneli:** Toplam net varlık, varlık kırılımı, 6 aylık varlık trend grafiği, aktif abonelikler, birikim kumbaraları ve tek tıkla gelir/gider/transfer kaydı.
- **İşlem Yönetimi:** Gelir, gider ve virman kayıtları için filtreleme, gruplama, alt toplamlı tablo görünümü ve Excel/PDF dışa aktarım.
- **Hesaplar ve Virman:** Nakit, banka, kredi kartı ve birikim hesaplarını ekleme/düzenleme ve hesaplar arası anlık para aktarımı.
- **Abonelik ve Düzenli Ödemeler:** Kart görünümü, anlık aktif/pasif yönetimi ve yaklaşan ödemelerin toplu özeti.
- **Bütçe Limitleri ve Birikim Kumbaraları:** Kategori bazlı aylık harcama limitleri, sınır/aşım uyarıları ve ilerleme çubuklu birikim hedefleri.
- **Analizler ve Raporlama:** Tasarruf oranı, günlük ortalama harcama, aylık gelir-gider trend grafiği, bütçe kıyası ve tek tıkla **PDF / Excel (`.xlsx`)** rapor çıktısı.
- **Finans Asistanı (Gemini AI):** İsteğe bağlı finansal özet paylaşımıyla harcama yorumlama ve tasarruf önerileri sunan sohbet ekranı.

## Mimari

Uygulama 4 katmanlı olarak yapılandırılmıştır:

- **`KisiselFinans.Core`** — Temel varlıklar, enum'lar ve iş kuralları.
- **`KisiselFinans.Data`** — Entity Framework Core (`Npgsql`) veritabanı bağlamı, konfigürasyonlar ve migration'lar.
- **`KisiselFinans.Business`** — Hesap, işlem, bütçe, hedef, özet ve kimlik doğrulama servisleri.
- **`KisiselFinans.UI`** — DevExpress WinForms (WXI) masaüstü arayüzü ve Gemini AI sohbet istemcisi.

## Kurulum

### Gereksinimler
- **.NET 8 SDK** (Windows)
- **PostgreSQL 14+**
- **DevExpress WinForms:** Ticari bir kütüphane olduğu için projeyi derlemek adına geçerli bir DevExpress lisansı (veya deneme sürümü) ile yerel NuGet kaynağı gereklidir.

### Adımlar

1. **Veritabanı Bağlantısı:**  
   `KisiselFinans.UI/appsettings.json` içindeki `ConnectionStrings:DefaultConnection` alanını kendi PostgreSQL sunucu, veritabanı, kullanıcı adı ve şifre bilgilerinize göre güncelleyin. Uygulama ilk açılışta veritabanı tablolarını otomatik oluşturur.

2. **Gemini API Anahtarı (İsteğe Bağlı):**  
   Yapay zeka sohbet ekranını kullanmak için `KisiselFinans.UI/appsettings.Local.json` dosyası oluşturup kendi Google AI Studio anahtarınızı ekleyin (`.gitignore` tarafından korunur):
   ```json
   {
     "Gemini": {
       "ApiKey": "BURAYA_GEMINI_API_ANAHTARINIZ",
       "Model": "gemini-flash-latest"
     }
   }
   ```

3. **Çalıştırma:**
   ```powershell
   dotnet run --project KisiselFinans.UI
   ```

4. **Başlangıç:**  
   Açılış ekranındaki **Kayıt Ol** sekmesinden yeni bir hesap oluşturarak temiz bir finans paneliyle hemen başlayabilirsiniz.

## Geliştiren

- **Nuh ÇAYIR**
