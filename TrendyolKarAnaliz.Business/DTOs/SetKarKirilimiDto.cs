namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Ürün seti (bundle) için tek kargo avantajlı kâr kırılımı.
/// </summary>
public class SetKarKirilimiDto
{
    public int SetId { get; set; }
    public string SetAdi { get; set; } = string.Empty;
    public decimal ToplamSatisFiyati { get; set; }
    public decimal ToplamMaliyetFiyati { get; set; }
    public decimal ToplamDesi { get; set; }
    public decimal KullanilanKomisyonOrani { get; set; }
    public decimal ToplamKomisyonTutari { get; set; }
    public decimal KargoKdvHaric { get; set; }
    public decimal KargoKdv { get; set; }
    public decimal ToplamKargoTutari { get; set; }
    public string KargoYontemi { get; set; } = string.Empty;
    public decimal PlatformUcreti { get; set; }
    public decimal StopajTutari { get; set; }
    public decimal KdvMahsuplasma { get; set; }
    public decimal IadeRiski { get; set; }
    public decimal TekilSatisToplamKargo { get; set; }
    public decimal KargoTasarrufu { get; set; }
    public decimal NetKar { get; set; }
    public decimal NetKarMarjiYuzde { get; set; }
    public List<SetUrunKirilimItemDto> Kalemler { get; set; } = [];
    public List<string> Uyarilar { get; set; } = [];
}

/// <summary>
/// Set içerisindeki her bir ürün kaleminin maliyet ve gelir dağılım detayı.
/// </summary>
public class SetUrunKirilimItemDto
{
    public int UrunId { get; set; }
    public string UrunBaslik { get; set; } = string.Empty;
    public int Adet { get; set; }
    public decimal BirimMaliyet { get; set; }
    public decimal PaylastirilanSatisFiyati { get; set; }
    public decimal KomisyonOrani { get; set; }
    public decimal KomisyonTutari { get; set; }
}
