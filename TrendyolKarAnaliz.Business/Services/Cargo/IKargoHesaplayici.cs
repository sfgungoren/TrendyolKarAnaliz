namespace TrendyolKarAnaliz.Business.Services.Cargo;

/// <summary>
/// Kargo ücreti hesaplama stratejisi arayüzü (Strategy Pattern).
/// </summary>
public interface IKargoHesaplayici
{
    /// <summary>
    /// Verilen kargo firması, desi, satış fiyatı ve teslimat performansına göre
    /// KDV hariç kargo ücretini ve kullanılan yöntemi ("Barem" / "Normal Desi") döner.
    /// </summary>
    Task<(decimal KdvHaricFiyat, string Yontem)> HesaplaAsync(
        string kargoFirmasi,
        decimal desi,
        decimal satisFiyati,
        bool zamanindaTeslimMi);
}
