using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using KisiselFinans.Business.Services;

namespace KisiselFinans.UI.Services;

public sealed record ChatMessageItem(string Role, string Text, DateTime Timestamp);

/// <summary>
/// Google Gemini REST API ile sohbet eden ve isteğe bağlı olarak aktif kullanıcının
/// PostgreSQL (NtpProje) özet finans verilerini gizlilik-güvenli bağlam olarak sunan servis.
/// </summary>
public static class GeminiChatService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(45)
    };

    private static (string ApiKey, string Model) ReadConfig()
    {
        string apiKey = string.Empty;
        string model = "gemini-flash-latest";

        // Önce yerel (gitignored) appsettings.Local.json, yoksa appsettings.json okunur
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
            Path.Combine(AppContext.BaseDirectory, "appsettings.Local.json")
        };

        foreach (var path in candidates)
        {
            try
            {
                if (!File.Exists(path))
                    continue;

                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("Gemini", out var gemini))
                {
                    if (gemini.TryGetProperty("ApiKey", out var keyEl))
                    {
                        var k = keyEl.GetString()?.Trim();
                        if (!string.IsNullOrWhiteSpace(k) && !string.Equals(k, "YOUR_GEMINI_API_KEY", StringComparison.OrdinalIgnoreCase))
                            apiKey = k;
                    }

                    if (gemini.TryGetProperty("Model", out var modelEl) && !string.IsNullOrWhiteSpace(modelEl.GetString()))
                        model = modelEl.GetString()!.Trim();
                }
            }
            catch
            {
            }
        }

        return (apiKey, model);
    }

    public static async Task<string> BuildUserFinancialContextAsync()
    {
        try
        {
            using var scope = FinanceServiceScope.Create();
            var summary = await scope.Dashboard.GetDashboardSummaryAsync().ConfigureAwait(false);
            var breakdown = await UiDataBridge.GetAssetBreakdownAsync().ConfigureAwait(false);
            var subs = await UiDataBridge.GetSubscriptionCardsAsync().ConfigureAwait(false);

            var activeSubs = subs.Where(s => s.IsActive).ToList();
            var sb = new StringBuilder();
            sb.AppendLine($"Tarih: {DateTime.Today:dd.MM.yyyy}");
            sb.AppendLine($"Toplam Net Varlık (TL): ₺{summary.TotalNetWorthTry:N2} ({summary.ActiveAccountCount} aktif hesap)");
            sb.AppendLine($"Varlık Kırılımı: Banka/Kart ₺{breakdown.BankAccountsTotal:N2}, Nakit ₺{breakdown.CashTotal:N2}, Birikim ₺{breakdown.SavingsAndFxTotal:N2}");
            sb.AppendLine($"Bu Ay Toplam Gelir: ₺{summary.CurrentMonthIncome:N2} ({summary.CurrentMonthIncomeCount} işlem)");
            sb.AppendLine($"Bu Ay Toplam Gider: ₺{summary.CurrentMonthExpense:N2} ({summary.CurrentMonthExpenseCount} işlem)");
            sb.AppendLine($"Bu Ay Net Akış: ₺{summary.CurrentMonthNetFlow:N2}");

            if (summary.CategoryExpenses.Count > 0)
            {
                sb.Append("Bu Ay Kategori Harcamaları: ");
                sb.AppendLine(string.Join(", ", summary.CategoryExpenses.Select(c => $"{c.CategoryName}: ₺{c.TotalAmount:N0} (%{c.Percentage:N0})")));
            }

            if (summary.BudgetAlerts.Count > 0)
            {
                sb.Append("Bütçe Uyarıları: ");
                sb.AppendLine(string.Join(" | ", summary.BudgetAlerts.Select(b => $"{b.CategoryName}: ₺{b.SpentAmount:N0}/₺{b.LimitAmount:N0} (%{b.UsagePercentage:N0})")));
            }

            if (activeSubs.Count > 0)
            {
                sb.AppendLine($"Aktif Abonelikler ({activeSubs.Count} adet, Toplam Aylık ₺{activeSubs.Sum(s => s.MonthlyEquivalent):N2}): " +
                              string.Join(", ", activeSubs.Take(8).Select(s => $"{s.Title} ₺{s.MonthlyEquivalent:N0}")));
            }

            if (summary.SavingsGoals.Count > 0)
            {
                sb.Append("Birikim Kumbaraları: ");
                sb.AppendLine(string.Join(", ", summary.SavingsGoals.Select(g => $"{g.Title}: ₺{g.CurrentAmount:N0}/₺{g.TargetAmount:N0} (%{g.ProgressPercentage:N0})")));
            }

            return sb.ToString();
        }
        catch
        {
            return "Kullanıcının güncel finans verileri şu an okunamadı.";
        }
    }

    public static async Task<string> SendMessageAsync(
        IReadOnlyList<ChatMessageItem> history,
        string userMessage,
        bool includeFinancialContext)
    {
        var (apiKey, primaryModel) = ReadConfig();
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("appsettings.json dosyasında 'Gemini:ApiKey' tanımlı değil.");

        var systemPrompt = new StringBuilder();
        systemPrompt.AppendLine("Sen Kişisel Finans ve Bütçe Takip uygulamasının Türkçe konuşan, samimi, net ve pratik yapay zeka finans asistanısın.");
        systemPrompt.AppendLine("Cevaplarını kısa, anlaşılır, maddeli ve günlük hayatta uygulanabilir şekilde ver. Gereksiz markdown sembolleri (###, ***) kullanma.");

        if (includeFinancialContext)
        {
            var contextText = await BuildUserFinancialContextAsync().ConfigureAwait(false);
            systemPrompt.AppendLine();
            systemPrompt.AppendLine("Kullanıcının güncel finansal özeti:");
            systemPrompt.AppendLine(contextText);
        }

        var contents = new List<object>();
        foreach (var msg in history.Where(m => m.Role == "user" || m.Role == "model").TakeLast(10))
        {
            // Gemini API contents dizisi "model" rolüyle başlayamaz
            if (contents.Count == 0 && msg.Role != "user")
                continue;

            contents.Add(new
            {
                role = msg.Role == "user" ? "user" : "model",
                parts = new[] { new { text = msg.Text } }
            });
        }

        contents.Add(new
        {
            role = "user",
            parts = new[] { new { text = userMessage } }
        });

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt.ToString() } }
            },
            contents,
            generationConfig = new
            {
                temperature = 0.6,
                maxOutputTokens = 800
            }
        };

        var jsonBody = JsonSerializer.Serialize(payload);
        var modelsToTry = new[] { primaryModel, "gemini-2.5-flash-lite", "gemini-flash-lite-latest", "gemini-2.5-flash" }
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        string? lastError = null;
        foreach (var model in modelsToTry)
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

            using var req = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("x-goog-api-key", apiKey);

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(18));
            HttpResponseMessage resp;
            try
            {
                resp = await Http.SendAsync(req, cts.Token).ConfigureAwait(false);
            }
            catch (TaskCanceledException)
            {
                lastError = $"Model zaman aşımına uğradı ({model}), diğer modele geçiliyor...";
                continue;
            }

            using (resp)
            {
                var respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

                if (resp.IsSuccessStatusCode)
                {
                    return ExtractReplyText(respText);
                }

                int code = (int)resp.StatusCode;
                if (code == 404 || code == 429 || code == 503)
                {
                    lastError = ParseGeminiError(respText, code);
                    continue;
                }

                lastError = ParseGeminiError(respText, code);
                break;
            }
        }

        throw new InvalidOperationException(lastError ?? "Gemini API'den yanıt alınamadı.");
    }

    private static string ExtractReplyText(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
            candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0 &&
                parts[0].TryGetProperty("text", out var textEl))
            {
                return textEl.GetString()?.Trim() ?? "Yanıt oluşturulamadı.";
            }
        }
        return "Yanıt oluşturulamadı.";
    }

    private static string ParseGeminiError(string responseJson, int statusCode)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            if (doc.RootElement.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                return $"Gemini API Hatası ({statusCode}): {msg.GetString()}";
            }
        }
        catch
        {
        }
        return $"Gemini API Hatası (HTTP {statusCode}). API anahtarınızı ve internet bağlantınızı kontrol ediniz.";
    }
}
