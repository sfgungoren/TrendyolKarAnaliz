using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Business.Services.AI;

/// <summary>
/// Google Gemini 3.5 Flash Lite REST API üzerinden çalışan yapay zeka danışmanlık servisi.
/// API anahtarı asla koda gömülmez; appsettings.Local.json veya GEMINI_API_KEY ortam değişkeninden okunur.
/// </summary>
public class GeminiYapayZekaServisi : IYapayZekaServisi
{
    public const string VarsayilanModel = "gemini-3.5-flash-lite";

    public const string GeminiEndpointUrl =
        "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.5-flash-lite:generateContent";

    private static readonly string[] DesteklenenModeller =
    [
        "gemini-3.5-flash-lite",
        "gemini-3-flash-preview",
        "gemini-flash-lite-latest"
    ];

    public static string ModelEndpointOlustur(string modelAdi) =>
        $"https://generativelanguage.googleapis.com/v1beta/models/{modelAdi}:generateContent";

    private const string LocalConfigFileName = "appsettings.Local.json";
    private const string ApiKeyEnvVarName = "GEMINI_API_KEY";
    private const int AsistanUrunSiniri = 50;
    private const string PlaceholderKey = "BURAYA_GEMINI_API_ANAHTARINIZI_YAZIN";

    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(45)
    };

    private readonly HttpClient _httpClient;
    private readonly string? _apiKeyOverride;

    public GeminiYapayZekaServisi(HttpClient? httpClient = null, string? apiKeyOverride = null)
    {
        _httpClient = httpClient ?? SharedHttpClient;
        _apiKeyOverride = apiKeyOverride;
    }

    public async Task<string> UrunKarVeSetAnaliziYapAsync(
        Urun urun,
        KarKirilimiDto karKirilimi,
        IEnumerable<Urun> katalog,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urun);
        ArgumentNullException.ThrowIfNull(karKirilimi);
        ArgumentNullException.ThrowIfNull(katalog);

        var digerUrunler = katalog
            .Where(u => u.Id != urun.Id && u.AktifMi && u.StokAdedi > 0)
            .Take(15)
            .ToList();

        var katalogMetni = new StringBuilder();
        foreach (var item in digerUrunler)
        {
            katalogMetni.AppendLine(
                $"- [{item.TrendyolSku}] {item.Baslik} | Kategori: {item.Kategori}/{item.AltKategori ?? "-"} | Satış: {item.SatisFiyati:N2} TL | Maliyet: {item.MaliyetFiyati:N2} TL | Desi: {item.Desi:N1} | Etiketler: {item.Etiketler ?? "-"}");
        }

        var prompt = $"""
            Sen Türkiye'de Trendyol satıcılarına danışmanlık yapan kıdemli bir e-ticaret finans ve büyüme uzmanısın.
            Aşağıdaki ürünün kâr analizini incele ve tamamen Türkçe, somut rakamlara dayalı, aksiyon alınabilir bir analiz raporu hazırla.

            === ANALİZ EDİLEN ÜRÜN ===
            SKU: {urun.TrendyolSku}
            Başlık: {urun.Baslik}
            Kategori: {urun.Kategori} / {urun.AltKategori ?? "-"} / {urun.UrunGrubu ?? "-"}
            Marka: {urun.Marka ?? "-"}
            Satış Fiyatı: {karKirilimi.SatisFiyati:N2} TL
            Ürün Maliyeti (KDV dahil): {karKirilimi.MaliyetFiyati:N2} TL
            Desi: {urun.Desi:N1} | Stok: {urun.StokAdedi} adet
            Komisyon (%{karKirilimi.KullanilanKomisyonOrani:N2}): {karKirilimi.KomisyonTutari:N2} TL
            Kargo ({karKirilimi.KargoYontemi}, KDV dahil): {karKirilimi.KargoToplam:N2} TL (Satışa oranı: %{karKirilimi.KargoOraniYuzde:N1})
            Platform Hizmet Bedeli: {karKirilimi.PlatformUcreti:N2} TL
            Stopaj (%1): {karKirilimi.StopajTutari:N2} TL
            KDV Mahsuplaşma Farkı: {karKirilimi.KdvMahsuplasma:N2} TL
            İade Riski Payı: {karKirilimi.IadeRiski:N2} TL
            NET KÂR: {karKirilimi.NetKar:N2} TL (Marj: %{karKirilimi.NetKarMarjiYuzde:N2})

            === KATALOGDAKİ DİĞER AKTİF ÜRÜNLER ===
            {(katalogMetni.Length > 0 ? katalogMetni.ToString() : "Katalogda başka aktif ürün bulunmuyor.")}

            Lütfen yanıtını şu 4 başlık altında ver:
            1. Kârlılık ve Gider Teşhisi (özellikle kargo oranı ve komisyon etkisini yorumla)
            2. Tek Kargo Avantajlı Set (Bundle) Önerisi (yukarıdaki katalogdan en uyumlu 1-2 ürünü seç, önerilen set adını, set satış fiyatını ve tahmini kargo tasarrufu + net kâr artışını rakamla göster)
            3. Fiyatlandırma / Barem Eşiği Stratejisi (200 TL / 350 TL barem sınırlarına göre somut fiyat tavsiyesi)
            4. Hızlı Aksiyon Listesi (3 maddelik net öneri)
            """;

        return await GeminiCagirAsync(prompt, cancellationToken);
    }

    public async Task<string> SaticiAsistaniSorAsync(
        string kullaniciSorusu,
        DashboardOzetDto ozet,
        IEnumerable<Urun> urunler,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(kullaniciSorusu))
            throw new ArgumentException("Kullanıcı sorusu boş olamaz.", nameof(kullaniciSorusu));

        ArgumentNullException.ThrowIfNull(ozet);
        ArgumentNullException.ThrowIfNull(urunler);

        // Net kâr ve marj kâr motorundan gelir; model bu değerleri kendisi hesaplamaz
        var urunSozlugu = urunler.ToDictionary(u => u.Id);
        var urunListesi = new StringBuilder();
        foreach (var o in ozet.UrunKarOzetleri.Take(AsistanUrunSiniri))
        {
            if (!urunSozlugu.TryGetValue(o.UrunId, out var u))
                continue;

            urunListesi.AppendLine(
                $"- [{u.TrendyolSku}] {u.Baslik} | {u.Kategori} | Satış: {u.SatisFiyati:N2} TL | Maliyet: {u.MaliyetFiyati:N2} TL | Net Kâr: {o.NetKar:N2} TL | Kâr Marjı: %{o.NetKarMarjiYuzde:N2} | Kargo Oranı: %{o.KargoOraniYuzde:N2} | Stok: {u.StokAdedi} | Desi: {u.Desi:N1}");
        }

        var prompt = $"""
            Sen Trendyol Satıcı Kâr Analizi uygulamasının yerleşik yapay zeka finans ve SEO asistanısın.
            Kullanıcının sorusunu yalnızca aşağıdaki gerçek mağaza verilerini baz alarak Türkçe, net, profesyonel ve somut rakamlarla yanıtla.
            Eğer kullanıcı ürün başlığı veya açıklaması isterse Trendyol SEO kurallarına uygun (anahtar kelime zengini, net, güven verici) içerik üret.

            === MAĞAZA DASHBOARD ÖZETİ ===
            Aktif Ürün: {ozet.AktifUrunSayisi} / {ozet.ToplamUrunSayisi} (Düşük stoklu: {ozet.DusukStokluUrunSayisi})
            Aktif Set: {ozet.AktifSetSayisi} / {ozet.ToplamSetSayisi}
            Toplam Sipariş: {ozet.ToplamSiparisSayisi}
            Toplam Ciro: {ozet.ToplamCiro:N2} TL
            Toplam Tahmini Net Kâr: {ozet.ToplamTahminiNetKar:N2} TL (Ortalama Marj: %{ozet.OrtalamaKarMarjiYuzde:N2})
            Bekleyen Hakediş: {ozet.BekleyenHakedisTutari:N2} TL | Vadesi Geçmiş Hakediş: {ozet.VadesiGecmisHakedisTutari:N2} TL | Mutabık Hakediş: {ozet.MutabikHakedisTutari:N2} TL
            Gider Dağılımı -> Maliyet: {ozet.GiderDagilimi.ToplamMaliyet:N2} TL, Komisyon: {ozet.GiderDagilimi.ToplamKomisyon:N2} TL, Kargo: {ozet.GiderDagilimi.ToplamKargo:N2} TL, Platform: {ozet.GiderDagilimi.ToplamPlatformUcreti:N2} TL, Stopaj: {ozet.GiderDagilimi.ToplamStopaj:N2} TL

            === AKTİF ÜRÜNLER (en düşük kâr marjından en yükseğe sıralı) ===
            {(urunListesi.Length > 0 ? urunListesi.ToString() : "Aktif ürün bulunmuyor.")}
            Net kâr ve marj değerleri uygulama tarafından bütün giderler düşülerek hesaplanmıştır. Bu değerleri aynen kullan, yeniden hesaplama.

            === KULLANICI SORUSU ===
            {kullaniciSorusu.Trim()}
            """;

        return await GeminiCagirAsync(prompt, cancellationToken);
    }

    /// <summary>
    /// API anahtarını önce appsettings.Local.json dosyasından, yoksa GEMINI_API_KEY ortam değişkeninden çözer.
    /// </summary>
    public string ApiAnahtariniCoz()
    {
        if (!string.IsNullOrWhiteSpace(_apiKeyOverride) && !PlaceholderMi(_apiKeyOverride))
            return _apiKeyOverride.Trim();

        var localConfigKey = LocalConfigdenAnahtarOku();
        if (!string.IsNullOrWhiteSpace(localConfigKey) && !PlaceholderMi(localConfigKey))
            return localConfigKey.Trim();

        var envKey = Environment.GetEnvironmentVariable(ApiKeyEnvVarName);
        if (!string.IsNullOrWhiteSpace(envKey) && !PlaceholderMi(envKey))
            return envKey.Trim();

        throw new YapayZekaServisException(
            $"Gemini API anahtarı bulunamadı. Lütfen proje kök dizininde '{LocalConfigFileName}' dosyası oluşturup " +
            $"\"GeminiApiKey\" alanını doldurun (örnek: appsettings.Local.example.json) veya '{ApiKeyEnvVarName}' ortam değişkenini tanımlayın.");
    }

    /// <summary>
    /// Yerel appsettings.Local.json dosyasına (mevcut diğer Trendyol ayarlarını koruyarak) Gemini API anahtarını kaydeder.
    /// </summary>
    public static string YerelApiAnahtariniKaydet(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("API anahtarı boş olamaz.", nameof(apiKey));

        return YerelYapilandirmaServisi.Guncelle(cfg => cfg.GeminiApiKey = apiKey.Trim());
    }

    /// <summary>
    /// Geçerli bir API anahtarının yerel dosyada veya ortam değişkeninde tanımlı olup olmadığını kontrol eder.
    /// </summary>
    public static (bool Tanimli, string Kaynak) ApiAnahtariDurumunuGetir()
    {
        try
        {
            var local = LocalConfigdenAnahtarOku();
            if (!string.IsNullOrWhiteSpace(local) && !PlaceholderMi(local))
                return (true, LocalConfigFileName);
        }
        catch
        {
            // JSON okuma hatası durumunda tanımsız say
        }

        var env = Environment.GetEnvironmentVariable(ApiKeyEnvVarName);
        if (!string.IsNullOrWhiteSpace(env) && !PlaceholderMi(env))
            return (true, $"Ortam Değişkeni ({ApiKeyEnvVarName})");

        return (false, "Tanımlı değil");
    }

    private static string? ProjeKokDizininiBul()
    {
        foreach (var baslangic in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(baslangic);
            for (var seviye = 0; seviye < 6 && current is not null; seviye++)
            {
                if (File.Exists(Path.Combine(current.FullName, "TrendyolKarAnaliz.sln")) ||
                    File.Exists(Path.Combine(current.FullName, "appsettings.Local.example.json")))
                {
                    return current.FullName;
                }
                current = current.Parent;
            }
        }
        return null;
    }

    private async Task<string> GeminiCagirAsync(string prompt, CancellationToken cancellationToken)
    {
        var apiKey = ApiAnahtariniCoz();

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.4
            }
        };

        var jsonPayload = JsonSerializer.Serialize(payload);
        YapayZekaServisException? sonHata = null;

        foreach (var model in DesteklenenModeller)
        {
            var endpointUrl = ModelEndpointOlustur(model);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl)
            {
                Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
            };

            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Add("x-goog-api-key", apiKey);

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new YapayZekaServisException(
                    "Gemini API isteği zaman aşımına uğradı. İnternet bağlantınızı kontrol edip tekrar deneyin.", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new YapayZekaServisException(
                    $"Gemini API sunucusuna bağlanılamadı: {ex.Message}", ex);
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.IsSuccessStatusCode)
                    return YanitMetniniAyikla(body);

                var statusCode = (int)response.StatusCode;
                var hataMesaji = HataMesajiniAyikla(body) ?? response.ReasonPhrase ?? "Bilinmeyen API hatası";
                sonHata = new YapayZekaServisException(
                    $"Gemini API hatası (HTTP {statusCode}, model: {model}): {hataMesaji}",
                    statusCode);

                // Model bulunamadı (404), kota/hız sınırı (429) veya geçici servis hatası (503) durumunda yedek modele geç
                if (statusCode is 404 or 429 or 503)
                    continue;

                throw sonHata;
            }
        }

        throw sonHata ?? new YapayZekaServisException("Uygun Gemini modeli bulunamadı.");
    }

    private static string? LocalConfigdenAnahtarOku()
    {
        var aramaDizinleri = new List<string>
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };

        foreach (var baslangic in aramaDizinleri.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var current = new DirectoryInfo(baslangic);
            for (var seviye = 0; seviye < 6 && current is not null; seviye++)
            {
                var dosyaYolu = Path.Combine(current.FullName, LocalConfigFileName);
                if (File.Exists(dosyaYolu))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(dosyaYolu, Encoding.UTF8));
                        if (doc.RootElement.TryGetProperty("GeminiApiKey", out var prop) &&
                            prop.ValueKind == JsonValueKind.String)
                        {
                            return prop.GetString();
                        }
                    }
                    catch (JsonException ex)
                    {
                        throw new YapayZekaServisException(
                            $"'{dosyaYolu}' dosyası geçerli JSON formatında değil: {ex.Message}", ex);
                    }
                }

                current = current.Parent;
            }
        }

        return null;
    }

    private static bool PlaceholderMi(string key) =>
        string.Equals(key.Trim(), PlaceholderKey, StringComparison.OrdinalIgnoreCase);

    private static string YanitMetniniAyikla(string jsonBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonBody);
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                candidates.ValueKind == JsonValueKind.Array &&
                candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out var content) &&
                    content.TryGetProperty("parts", out var parts) &&
                    parts.ValueKind == JsonValueKind.Array)
                {
                    var sb = new StringBuilder();
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("text", out var textProp) &&
                            textProp.ValueKind == JsonValueKind.String)
                        {
                            sb.Append(textProp.GetString());
                        }
                    }

                    var metin = sb.ToString().Trim();
                    if (!string.IsNullOrEmpty(metin))
                        return metin;
                }
            }
        }
        catch (JsonException ex)
        {
            throw new YapayZekaServisException("Gemini API yanıtı ayrıştırılamadı.", ex);
        }

        throw new YapayZekaServisException("Gemini API geçerli bir metin yanıtı döndürmedi.");
    }

    private static string? HataMesajiniAyikla(string jsonBody)
    {
        if (string.IsNullOrWhiteSpace(jsonBody))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(jsonBody);
            if (doc.RootElement.TryGetProperty("error", out var error) &&
                error.TryGetProperty("message", out var message) &&
                message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }
        }
        catch (JsonException)
        {
            // JSON olmayan hata gövdelerinde ham metnin başını döndür
        }

        return jsonBody.Length > 200 ? jsonBody[..200] : jsonBody;
    }
}
