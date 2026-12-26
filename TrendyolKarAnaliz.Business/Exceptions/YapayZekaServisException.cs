namespace TrendyolKarAnaliz.Business.Exceptions;

/// <summary>
/// Gemini Yapay Zeka API anahtarı eksikliğinde, ağ hatasında veya geçersiz API yanıtında fırlatılır.
/// </summary>
public class YapayZekaServisException : Exception
{
    public int? HttpDurumKodu { get; }

    public YapayZekaServisException(string message, int? httpDurumKodu = null)
        : base(message)
    {
        HttpDurumKodu = httpDurumKodu;
    }

    public YapayZekaServisException(string message, Exception innerException, int? httpDurumKodu = null)
        : base(message, innerException)
    {
        HttpDurumKodu = httpDurumKodu;
    }
}
