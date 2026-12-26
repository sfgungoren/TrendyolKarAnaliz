namespace TrendyolKarAnaliz.Entities.Enums;

/// <summary>
/// Trendyol sipariş yaşam döngüsü durumları.
/// </summary>
public enum SiparisDurumu
{
    Hazirlaniyor = 1,
    Kargoda = 2,
    TeslimEdildi = 3,
    IadeEdildi = 4,
    Iptal = 5
}
