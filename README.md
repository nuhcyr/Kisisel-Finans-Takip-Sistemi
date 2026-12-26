<div align="center">

# Kişisel Finans ve Bütçe Takip Sistemi

**Çok kullanıcılı, yapay zeka destekli, modern masaüstü kişisel finans ve bütçe yönetimi uygulaması**

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-12-239120?style=for-the-badge&logo=csharp&logoColor=white)
![DevExpress WinForms](https://img.shields.io/badge/DevExpress-WinForms_WXI-FF7200?style=for-the-badge)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-14+-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)
![EF Core](https://img.shields.io/badge/EF_Core-8.0-512BD4?style=for-the-badge)
![Gemini AI](https://img.shields.io/badge/Google-Gemini_AI-4285F4?style=for-the-badge&logo=google&logoColor=white)

<br/>

![Genel Durum Önizleme](docs/screenshots/dashboard.png)

</div>

---

## Proje Hakkında

**Kişisel Finans ve Bütçe Takip Sistemi**, nakit, banka hesabı, kredi kartı ve birikim hesaplarınızı tek bir masaüstü uygulamasında toplamanızı sağlayan katmanlı bir finans yönetim platformudur. DirectX donanım hızlandırmalı modern **DevExpress WXI** arayüzü, **PostgreSQL** veritabanı altyapısı, **EF Core Global Query Filters** ile tam kullanıcı izolasyonu ve **Google Gemini AI** destekli kişisel finans asistanını bir araya getirir.

---

## Ekran Görüntüleri

| Giriş Yap & Kayıt Ol | Genel Durum (Dashboard) |
| :---: | :---: |
| ![Giriş Ekranı](docs/screenshots/login.png) | ![Genel Durum](docs/screenshots/dashboard.png) |

| İşlemler (Gelir / Gider / Virman) | Hesaplar ve Virman |
| :---: | :---: |
| ![İşlemler](docs/screenshots/transactions.png) | ![Hesaplar ve Virman](docs/screenshots/accounts.png) |

| Abonelikler ve Düzenli Ödemeler | Bütçe ve Birikim Hedefleri |
| :---: | :---: |
| ![Abonelikler](docs/screenshots/subscriptions.png) | ![Bütçe ve Birikim](docs/screenshots/budgets.png) |

| Analizler ve Raporlar (PDF / Excel) | Finans Asistanı (Gemini AI) |
| :---: | :---: |
| ![Analizler ve Raporlar](docs/screenshots/analytics.png) | ![Finans Asistanı](docs/screenshots/ai-assistant.png) |

---

## Temel Özellikler

- **Çok Kullanıcılı Oturum & Veri İzolasyonu:** PBKDF2-SHA256 ile güvenli şifre saklama; EF Core Global Query Filters sayesinde her kullanıcı yalnızca kendi hesaplarını, işlemlerini, bütçe limitlerini ve birikim hedeflerini görür.
- **Genel Durum & Hızlı İşlem Paneli:** Net varlık özeti, varlık kırılımı, 6 aylık `SplineArea` trend grafiği, kaydırılabilir abonelik/kumbara kartları ve sağ sabit panelden tek tıkla Gider, Gelir veya Transfer kaydı.
- **Gelişmiş İşlem Yönetimi:** TPH (Table-Per-Hierarchy) kalıtım modeliyle gelir, gider ve virman takibi; tarih/kategori/hesap/tür filtreleme, canlı arama, gruplama, alt toplamlar ve tek tıkla silme (otomatik bakiye iadesi).
- **Hesaplar ve Virman:** Nakit, vadesiz banka, kredi kartı ve döviz/birikim hesapları oluşturma, güncel bakiye/limit düzenleme ve aynı para birimindeki hesaplar arasında anlık para aktarımı.
- **Abonelikler ve Düzenli Ödemeler:** Modern kart görünümü, anlık aktif/pasif yönetimi (pasifler otomatik sona sıralanır) ve aynı güne denk gelen yaklaşan ödemelerin toplu özeti.
- **Bütçe Limitleri & Birikim Kumbaraları:** Kategori bazlı aylık harcama limitleri, sınır/aşım bildirim penceresi ve ilerleme çubuklu birikim hedefleri.
- **Analizler ve Raporlama:** Tasarruf oranı, günlük ortalama harcama, en yüksek harcama KPI kartları, sütun + spline trend grafiği, bütçe kıyası ve tek tıkla **PDF / Excel (`.xlsx`)** dışa aktarım.
- **Gemini AI Finans Asistanı:** İsteğe bağlı olarak kullanıcının kendi finansal özetini bağlam olarak paylaşabilen, harcamaları yorumlayan ve kişisel tasarruf önerileri üreten Türkçe yapay zeka sohbet ekranı.

---

## Katmanlı Mimari

```text
KisiselFinansTakip.sln
├── KisiselFinans.Core       # Varlıklar (BaseEntity, AppUser, Account, Category, FinancialTransaction TPH, BudgetLimit, SavingsGoal)
├── KisiselFinans.Data       # AppDbContext (Global Query Filters), Fluent API konfigürasyonları, EF Core Migration'lar
├── KisiselFinans.Business   # Account, Transaction, Budget, SavingsGoal, Dashboard ve Auth iş servisleri
└── KisiselFinans.UI         # DevExpress WinForms (WXI + DirectX) ekranları, diyaloglar ve Gemini AI istemcisi
```

---

## Kurulum ve Çalıştırma

### Gereksinimler
- **.NET 8 SDK** (Windows)
- **PostgreSQL 14+**
- **DevExpress WinForms:** Ticari bir kütüphane olduğu için projeyi derlemek adına geçerli bir DevExpress lisansı (veya deneme sürümü) ile yerel NuGet kaynağının yapılandırılmış olması gerekir.

### Adımlar

1. **Veritabanı Ayarı:**  
   `KisiselFinans.UI/appsettings.json` dosyasındaki `ConnectionStrings:DefaultConnection` satırını kendi PostgreSQL sunucu, veritabanı, kullanıcı adı ve şifre bilgilerinize göre güncelleyin. Uygulama ilk açılışta EF Core migration'larını otomatik olarak uygular.

2. **Gemini API Anahtarı (İsteğe Bağlı):**  
   Yapay zeka sohbet ekranını etkinleştirmek için `KisiselFinans.UI/appsettings.Local.json` dosyası oluşturup kendi Google AI Studio anahtarınızı ekleyin (`.gitignore` tarafından korunur):
   ```json
   {
     "Gemini": {
       "ApiKey": "BURAYA_GEMINI_API_ANAHTARINIZ",
       "Model": "gemini-2.5-flash-lite"
     }
   }
   ```

3. **Projeyi Başlatma:**
   ```powershell
   dotnet run --project KisiselFinans.UI
   ```

4. **İlk Kullanım:**  
   Açılış ekranındaki **Kayıt Ol** sekmesinden yeni bir hesap oluşturarak tamamen size özel, temiz bir finans paneliyle hemen başlayabilirsiniz.

---

## Geliştiren

**Nuh ÇAYIR**
