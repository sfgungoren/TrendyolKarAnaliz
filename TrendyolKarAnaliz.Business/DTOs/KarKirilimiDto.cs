namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Tekil ürün satışına ait 10 kalemli şeffaf net kâr kırılımı.
/// </summary>
public class KarKirilimiDto
{
    public decimal SatisFiyati { get; set; }
    public decimal MaliyetFiyati { get; set; }
    public decimal KullanilanKomisyonOrani { get; set; }
    public decimal KomisyonTutari { get; set; }
    public decimal KargoKdvHaric { get; set; }
    public decimal KargoKdv { get; set; }
    public decimal KargoToplam { get; set; }
    public string KargoYontemi { get; set; } = string.Empty;
    public decimal PlatformUcreti { get; set; }
    public decimal StopajTutari { get; set; }
    public decimal KdvMahsuplasma { get; set; }
    public decimal ReklamGideri { get; set; }
    public decimal IadeRiski { get; set; }
    public decimal NetKar { get; set; }
    public decimal NetKarMarjiYuzde { get; set; }
    public List<string> Uyarilar { get; set; } = [];

    /// <summary>
    /// Toplam kargo giderinin satış fiyatına oranı (%).
    /// </summary>
    public decimal KargoOraniYuzde => SatisFiyati > 0
        ? Math.Round((KargoToplam / SatisFiyati) * 100m, 2, MidpointRounding.AwayFromZero)
        : 0m;
}
