using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Data.Seed;

/// <summary>
/// Bekleyen migration'ları uygular ve veritabanı boşsa gerçekçi hesap, kategori,
/// bütçe limiti ve geçmiş/güncel ay işlem kayıtlarıyla besler.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAndSeedAsync(AppDbContext context)
    {
        await context.Database.MigrateAsync();

        if (await context.Accounts.AnyAsync() || await context.Categories.AnyAsync())
        {
            await EnsureGoalsAndSubscriptionsSeededAsync(context);
            return;
        }

        // 1. Hesaplar
        var cashWallet = new Account
        {
            Name = "Cüzdan (Nakit)",
            AccountType = AccountType.Cash,
            Currency = CurrencyCode.TRY,
            InitialBalance = 2500m,
            Balance = 2500m,
            CreditLimit = 0m,
            Description = "Günlük eldeki nakit para"
        };

        var salaryBank = new Account
        {
            Name = "Ziraat Vadesiz Maaş",
            AccountType = AccountType.BankAccount,
            Currency = CurrencyCode.TRY,
            InitialBalance = 14000m,
            Balance = 14000m,
            CreditLimit = 5000m,
            InstitutionName = "Ziraat Bankası",
            AccountNumberOrLastFour = "1903",
            Description = "Ana maaş ve fatura ödeme hesabı (5.000 ₺ KMH tanımlı)"
        };

        var creditCard = new Account
        {
            Name = "Garanti Bonus Kredi Kartı",
            AccountType = AccountType.CreditCard,
            Currency = CurrencyCode.TRY,
            InitialBalance = -2200m,
            Balance = -2200m,
            CreditLimit = 60000m,
            InstitutionName = "Garanti BBVA",
            AccountNumberOrLastFour = "5406",
            Description = "Market, akaryakıt ve taksitli alışveriş kartı"
        };

        var usdSavings = new Account
        {
            Name = "Döviz Birikim Hesabı",
            AccountType = AccountType.Savings,
            Currency = CurrencyCode.USD,
            InitialBalance = 500m,
            Balance = 500m,
            CreditLimit = 0m,
            InstitutionName = "Türkiye İş Bankası",
            AccountNumberOrLastFour = "8821",
            Description = "Uzun vadeli USD birikim hesabı"
        };

        var accounts = new[] { cashWallet, salaryBank, creditCard, usdSavings };
        await context.Accounts.AddRangeAsync(accounts);

        // 2. Kategoriler (Gelir ve Gider)
        var catSalary = new Category
        {
            Name = "Maaş Geliri",
            CategoryType = CategoryType.Income,
            ColorHex = "#27AE60",
            IconName = "salary",
            Description = "Aylık düzenli maaş ödemeleri"
        };

        var catFreelance = new Category
        {
            Name = "Freelance & Ek Gelir",
            CategoryType = CategoryType.Income,
            ColorHex = "#16A085",
            IconName = "briefcase",
            Description = "Proje bazlı yazılım ve danışmanlık gelirleri"
        };

        var catGrocery = new Category
        {
            Name = "Market & Mutfak",
            CategoryType = CategoryType.Expense,
            ColorHex = "#E67E22",
            IconName = "cart",
            Description = "Süpermarket, pazar ve temel gıda harcamaları"
        };

        var catBillsRent = new Category
        {
            Name = "Kira & Faturalar",
            CategoryType = CategoryType.Expense,
            ColorHex = "#2980B9",
            IconName = "home",
            Description = "Kira, elektrik, su, doğalgaz ve internet ödemeleri"
        };

        var catTransport = new Category
        {
            Name = "Ulaşım & Akaryakıt",
            CategoryType = CategoryType.Expense,
            ColorHex = "#8E44AD",
            IconName = "car",
            Description = "Akaryakıt, toplu taşıma ve otopark giderleri"
        };

        var catDining = new Category
        {
            Name = "Yeme & İçme (Dışarıda)",
            CategoryType = CategoryType.Expense,
            ColorHex = "#E74C3C",
            IconName = "restaurant",
            Description = "Restoran, kafe ve yemek siparişi harcamaları"
        };

        var catHealth = new Category
        {
            Name = "Sağlık & Kişisel Bakım",
            CategoryType = CategoryType.Expense,
            ColorHex = "#1ABC9C",
            IconName = "health",
            Description = "Eczane, muayene ve kişisel bakım harcamaları"
        };

        var catEntertainment = new Category
        {
            Name = "Eğlence & Abonelikler",
            CategoryType = CategoryType.Expense,
            ColorHex = "#9B59B6",
            IconName = "film",
            Description = "Dijital platform abonelikleri, sinema, kitap ve hobi"
        };

        var categories = new[]
        {
            catSalary, catFreelance,
            catGrocery, catBillsRent, catTransport, catDining, catHealth, catEntertainment
        };
        await context.Categories.AddRangeAsync(categories);

        // Tarih referansları: Geçmiş ay ve İçinde bulunulan ay
        var today = DateTime.Today;
        var currentMonthStart = new DateTime(today.Year, today.Month, 1);
        var prevMonthStart = currentMonthStart.AddMonths(-1);

        int SafeCurrentDay(int preferredDay) => Math.Min(preferredDay, Math.Max(1, today.Day));

        // 3. Aylık Bütçe Limitleri (Geçmiş Ay + Bu Ay)
        var budgetLimits = new List<BudgetLimit>
        {
            // Geçmiş ay limitleri
            new() { Category = catGrocery, Year = prevMonthStart.Year, Month = prevMonthStart.Month, LimitAmount = 7500m, WarningThresholdPercentage = 80m, Notes = "Geçen ay mutfak bütçesi" },
            new() { Category = catBillsRent, Year = prevMonthStart.Year, Month = prevMonthStart.Month, LimitAmount = 19000m, WarningThresholdPercentage = 85m },
            new() { Category = catTransport, Year = prevMonthStart.Year, Month = prevMonthStart.Month, LimitAmount = 3500m, WarningThresholdPercentage = 80m },
            new() { Category = catDining, Year = prevMonthStart.Year, Month = prevMonthStart.Month, LimitAmount = 3000m, WarningThresholdPercentage = 80m },
            new() { Category = catEntertainment, Year = prevMonthStart.Year, Month = prevMonthStart.Month, LimitAmount = 1500m, WarningThresholdPercentage = 80m },

            // Bu ay limitleri (Sınıra yaklaşma ve bütçe aşımı senaryolarını hazır göstermek için)
            new() { Category = catGrocery, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 7500m, WarningThresholdPercentage = 80m, Notes = "Aylık market tavanı (%80'de uyarı verir)" },
            new() { Category = catBillsRent, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 19000m, WarningThresholdPercentage = 85m, Notes = "Sabit kira ve fatura bütçesi" },
            new() { Category = catTransport, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 3500m, WarningThresholdPercentage = 80m },
            new() { Category = catDining, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 3000m, WarningThresholdPercentage = 80m, Notes = "Dışarıda yemek sınırı" },
            new() { Category = catHealth, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 2500m, WarningThresholdPercentage = 80m },
            new() { Category = catEntertainment, Year = currentMonthStart.Year, Month = currentMonthStart.Month, LimitAmount = 1500m, WarningThresholdPercentage = 80m }
        };
        await context.BudgetLimits.AddRangeAsync(budgetLimits);

        // 4. Geçmiş Ay ve Bu Aya Ait Örnek İşlemler
        var transactions = new List<FinancialTransaction>
        {
            // --- GEÇMİŞ AY İŞLEMLERİ ---
            new IncomeTransaction
            {
                Account = salaryBank,
                Category = catSalary,
                Amount = 42500m,
                TransactionDate = prevMonthStart.AddDays(0).AddHours(9),
                Description = "Geçen ay maaş ödemesi",
                PayerOrSource = "Teknoloji Çözümleri A.Ş.",
                IsRecurring = true
            },
            new ExpenseTransaction
            {
                Account = salaryBank,
                Category = catBillsRent,
                Amount = 14500m,
                TransactionDate = prevMonthStart.AddDays(2).AddHours(11),
                Description = "Aylık ev kirası ödemesi",
                PayeeOrMerchant = "Ev Sahibi",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = salaryBank,
                Category = catBillsRent,
                Amount = 2180m,
                TransactionDate = prevMonthStart.AddDays(6).AddHours(14),
                Description = "Elektrik, su ve fiber internet faturaları",
                PayeeOrMerchant = "Otomatik Fatura Ödeme",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catGrocery,
                Amount = 3450m,
                TransactionDate = prevMonthStart.AddDays(8).AddHours(18),
                Description = "Haftalık mutfak ve temizlik alışverişi",
                PayeeOrMerchant = "Migros",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = cashWallet,
                Category = catGrocery,
                Amount = 1250m,
                TransactionDate = prevMonthStart.AddDays(14).AddHours(12),
                Description = "Semt pazarı sebze ve meyve alışverişi",
                PayeeOrMerchant = "Semt Pazarı",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catTransport,
                Amount = 2150m,
                TransactionDate = prevMonthStart.AddDays(16).AddHours(19),
                Description = "Akaryakıt alımı",
                PayeeOrMerchant = "Opet",
                IsEssential = true
            },
            new IncomeTransaction
            {
                Account = salaryBank,
                Category = catFreelance,
                Amount = 8000m,
                TaxOrDeductionRate = 10m, // %10 stopaj kesintisi sonrası net 7.200 ₺ hesaba geçer
                TransactionDate = prevMonthStart.AddDays(19).AddHours(16),
                Description = "E-ticaret modül geliştirme freelance ödemesi",
                PayerOrSource = "Anadolu Dijital Ltd.",
                IsRecurring = false
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catDining,
                Amount = 1850m,
                TransactionDate = prevMonthStart.AddDays(22).AddHours(20),
                Description = "Arkadaşlarla akşam yemeği",
                PayeeOrMerchant = "Kordon Restoran",
                IsEssential = false
            },
            new TransferTransaction
            {
                Account = salaryBank,
                TargetAccount = creditCard,
                Amount = 8500m,
                TransferFee = 0m,
                TransactionDate = prevMonthStart.AddDays(25).AddHours(10),
                Description = "Geçen ay kredi kartı ekstre borç ödemesi"
            },
            new TransferTransaction
            {
                Account = salaryBank,
                TargetAccount = cashWallet,
                Amount = 2000m,
                TransferFee = 0m,
                TransactionDate = prevMonthStart.AddDays(26).AddHours(15),
                Description = "ATM nakit para çekimi"
            },

            // --- BU AY İŞLEMLERİ ---
            new IncomeTransaction
            {
                Account = salaryBank,
                Category = catSalary,
                Amount = 42500m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(1) - 1).AddHours(9),
                Description = "Bu ay maaş ödemesi",
                PayerOrSource = "Teknoloji Çözümleri A.Ş.",
                IsRecurring = true
            },
            new ExpenseTransaction
            {
                Account = salaryBank,
                Category = catBillsRent,
                Amount = 14500m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(2) - 1).AddHours(10),
                Description = "Aylık ev kirası ödemesi",
                PayeeOrMerchant = "Ev Sahibi",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = salaryBank,
                Category = catBillsRent,
                Amount = 2490m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(5) - 1).AddHours(13),
                Description = "Doğalgaz, elektrik ve internet faturaları",
                PayeeOrMerchant = "Fatura Merkezi",
                IsEssential = true
            },
            // Market & Mutfak: 7.500 ₺ limitin 6.450 ₺'si (%86) -> Sınıra Yaklaşıldı durumunda!
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catGrocery,
                Amount = 4600m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(6) - 1).AddHours(18),
                Description = "Aylık toplu erzak ve mutfak alışverişi",
                PayeeOrMerchant = "CarrefourSA",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = cashWallet,
                Category = catGrocery,
                Amount = 1850m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(10) - 1).AddHours(11),
                Description = "Kasap, şarküteri ve pazar alışverişi",
                PayeeOrMerchant = "Mahalle Esnafı",
                IsEssential = true
            },
            // Yeme & İçme: 3.000 ₺ limitin 3.350 ₺'si (%111,7) -> Bütçe Aşıldı durumunda!
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catDining,
                Amount = 2100m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(8) - 1).AddHours(20),
                Description = "Hafta sonu aile yemeği",
                PayeeOrMerchant = "Boğaziçi Kebap",
                IsEssential = false
            },
            new ExpenseTransaction
            {
                Account = cashWallet,
                Category = catDining,
                Amount = 1250m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(12) - 1).AddHours(13),
                Description = "Öğle yemekleri ve kahve harcamaları",
                PayeeOrMerchant = "Çeşitli Kafe & Restoran",
                IsEssential = false
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catTransport,
                Amount = 1950m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(9) - 1).AddHours(17),
                Description = "Depo akaryakıt dolumu",
                PayeeOrMerchant = "Shell",
                IsEssential = true
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catEntertainment,
                Amount = 680m,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(11) - 1).AddHours(21),
                Description = "Aylık müzik, bulut depolama ve video abonelikleri",
                PayeeOrMerchant = "Dijital Platformlar",
                IsEssential = false
            },
            new ExpenseTransaction
            {
                Account = creditCard,
                Category = catHealth,
                Amount = 900m,
                InstallmentCount = 2,
                TransactionDate = currentMonthStart.AddDays(SafeCurrentDay(13) - 1).AddHours(16),
                Description = "Vitamin takviyesi ve eczane alışverişi",
                PayeeOrMerchant = "Merkez Eczanesi",
                IsEssential = true
            }
        };

        // İşlemleri hesapların bakiyelerine polimorfik olarak uygula (InitialBalance + İşlemler = Güncel Balance)
        foreach (var tx in transactions)
        {
            tx.ApplyToAccounts();
        }

        await context.Transactions.AddRangeAsync(transactions);
        await context.SaveChangesAsync();

        await EnsureGoalsAndSubscriptionsSeededAsync(context);
    }

    private static async Task EnsureGoalsAndSubscriptionsSeededAsync(AppDbContext context)
    {
        // Mevcut kayıtlarda yeni eklenen TPH sütunu NULL kalmışsa güvenli şekilde FALSE'a çek
        await context.Database.ExecuteSqlRawAsync(
            """UPDATE "Transactions" SET "IsRecurringExpense" = FALSE WHERE "TransactionType" = 'Expense' AND "IsRecurringExpense" IS NULL;""");

        bool changed = false;

        if (!await context.SavingsGoals.AnyAsync())
        {
            var goals = new List<SavingsGoal>
            {
                new()
                {
                    Title = "Acil Durum Güvence Fonu",
                    TargetAmount = 60000m,
                    CurrentAmount = 39000m,
                    ColorHex = "#059669",
                    TargetDate = DateTime.Today.AddMonths(4),
                    Notes = "3 aylık temel yaşam gideri karşılığı nakit güvence"
                },
                new()
                {
                    Title = "Yaz Tatili & Seyahat Kumbarası",
                    TargetAmount = 35000m,
                    CurrentAmount = 24500m,
                    ColorHex = "#2563EB",
                    TargetDate = DateTime.Today.AddMonths(6),
                    Notes = "Uçak bileti ve konaklama birikimi"
                },
                new()
                {
                    Title = "Yeni Dizüstü Bilgisayar & Ekipman",
                    TargetAmount = 50000m,
                    CurrentAmount = 18500m,
                    ColorHex = "#4F46E5",
                    TargetDate = DateTime.Today.AddMonths(8),
                    Notes = "İş ve yazılım geliştirme donanım yenileme"
                }
            };

            await context.SavingsGoals.AddRangeAsync(goals);
            changed = true;
        }

        if (!await context.ExpenseTransactions.AnyAsync(e => e.IsRecurringExpense))
        {
            var candidates = await context.ExpenseTransactions
                .Where(e => e.Description.Contains("abonelik") ||
                            e.Description.Contains("kirası") ||
                            e.Description.Contains("faturaları"))
                .ToListAsync();

            foreach (var exp in candidates)
            {
                exp.IsRecurringExpense = true;
                changed = true;
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync();
        }
    }
}
