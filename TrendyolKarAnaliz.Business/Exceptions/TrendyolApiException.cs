namespace TrendyolKarAnaliz.Business.Exceptions;

/// <summary>
/// Trendyol Partner API kimlik doğrulama (401/403), hız sınırı (429) veya bağlantı hatalarında fırlatılır.
/// </summary>
public class TrendyolApiException : Exception
{
    public int? HttpDurumKodu { get; }
    public bool YetkiHatasiMi => HttpDurumKodu is 401 or 403;
    public bool RateLimitMi => HttpDurumKodu == 429;

    public TrendyolApiException(string message, int? httpDurumKodu = null)
        : base(message)
    {
        HttpDurumKodu = httpDurumKodu;
    }

    public TrendyolApiException(string message, Exception innerException, int? httpDurumKodu = null)
        : base(message, innerException)
    {
        HttpDurumKodu = httpDurumKodu;
    }
}
