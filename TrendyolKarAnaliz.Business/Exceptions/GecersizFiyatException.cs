namespace TrendyolKarAnaliz.Business.Exceptions;

/// <summary>
/// Sıfır veya negatif satış/indirim fiyatı gibi geçersiz finansal tutarlarda fırlatılır.
/// </summary>
public class GecersizFiyatException : Exception
{
    public decimal GecersizFiyat { get; }

    public GecersizFiyatException(decimal gecersizFiyat, string? message = null)
        : base(message ?? $"Geçersiz fiyat değeri: {gecersizFiyat:N2} TL. Fiyat sıfırdan büyük olmalıdır.")
    {
        GecersizFiyat = gecersizFiyat;
    }
}
