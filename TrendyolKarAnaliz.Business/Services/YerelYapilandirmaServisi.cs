using System.Text;
using System.Text.Json;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// .gitignore kapsamındaki appsettings.Local.json dosyasındaki hassas yapılandırma modeli.
/// </summary>
public class YerelYapilandirmaDto
{
    public string? GeminiApiKey { get; set; }
    public string? TrendyolSupplierId { get; set; }
    public string? TrendyolApiKey { get; set; }
    public string? TrendyolApiSecret { get; set; }
    public string? TedarikciXmlUrl { get; set; }
    public bool CanliApiModu { get; set; }
}

/// <summary>
/// Gemini ve Trendyol Partner API anahtarlarını kaynak koda gömmeden yalnızca yerel
/// appsettings.Local.json dosyasında güvenli şekilde okuyan ve kaydeden servis.
/// </summary>
public static class YerelYapilandirmaServisi
{
    public const string LocalConfigFileName = "appsettings.Local.json";

    private static readonly JsonSerializerOptions JsonAyarlari = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> PlaceholderDegerler = new(StringComparer.OrdinalIgnoreCase)
    {
        "BURAYA_GEMINI_API_ANAHTARINIZI_YAZIN",
        "BURAYA_SUPPLIER_ID_YAZIN",
        "BURAYA_TRENDYOL_API_KEY_YAZIN",
        "BURAYA_TRENDYOL_API_SECRET_YAZIN"
    };

    public static YerelYapilandirmaDto Yukle()
    {
        var dosyaYolu = MevcutConfigDosyasiniBul();
        if (dosyaYolu is null)
            return new YerelYapilandirmaDto();

        try
        {
            var icerik = File.ReadAllText(dosyaYolu, Encoding.UTF8);
            var dto = JsonSerializer.Deserialize<YerelYapilandirmaDto>(icerik, JsonAyarlari)
                      ?? new YerelYapilandirmaDto();

            dto.GeminiApiKey = Temizle(dto.GeminiApiKey);
            dto.TrendyolSupplierId = Temizle(dto.TrendyolSupplierId);
            dto.TrendyolApiKey = Temizle(dto.TrendyolApiKey);
            dto.TrendyolApiSecret = Temizle(dto.TrendyolApiSecret);
            dto.TedarikciXmlUrl = Temizle(dto.TedarikciXmlUrl);
            return dto;
        }
        catch
        {
            return new YerelYapilandirmaDto();
        }
    }

    public static string Kaydet(YerelYapilandirmaDto yeniAyar)
    {
        ArgumentNullException.ThrowIfNull(yeniAyar);

        var hedefDizin = ProjeKokDizininiBul() ?? AppContext.BaseDirectory;
        var dosyaYolu = Path.Combine(hedefDizin, LocalConfigFileName);

        var json = JsonSerializer.Serialize(yeniAyar, JsonAyarlari);
        File.WriteAllText(dosyaYolu, json, Encoding.UTF8);
        return dosyaYolu;
    }

    public static string Guncelle(Action<YerelYapilandirmaDto> guncelleyici)
    {
        ArgumentNullException.ThrowIfNull(guncelleyici);
        var mevcut = Yukle();
        guncelleyici(mevcut);
        return Kaydet(mevcut);
    }

    public static bool TrendyolKimlikBilgileriTamMi(YerelYapilandirmaDto? dto = null)
    {
        dto ??= Yukle();
        return !string.IsNullOrWhiteSpace(dto.TrendyolSupplierId)
            && !string.IsNullOrWhiteSpace(dto.TrendyolApiKey)
            && !string.IsNullOrWhiteSpace(dto.TrendyolApiSecret);
    }

    public static string? MevcutConfigDosyasiniBul()
    {
        foreach (var baslangic in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var current = new DirectoryInfo(baslangic);
            for (var seviye = 0; seviye < 6 && current is not null; seviye++)
            {
                var aday = Path.Combine(current.FullName, LocalConfigFileName);
                if (File.Exists(aday))
                    return aday;
                current = current.Parent;
            }
        }
        return null;
    }

    public static string? ProjeKokDizininiBul()
    {
        foreach (var baslangic in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }
                     .Distinct(StringComparer.OrdinalIgnoreCase))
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

    private static string? Temizle(string? deger)
    {
        if (string.IsNullOrWhiteSpace(deger))
            return null;
        var trimmed = deger.Trim();
        return PlaceholderDegerler.Contains(trimmed) ? null : trimmed;
    }
}
