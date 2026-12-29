namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Ana ekran (Dashboard) KPI özetleri, gider dağılımı ve ürün performans sıralamaları.
/// </summary>
public class DashboardOzetDto
{
    public int ToplamUrunSayisi { get; set; }
    public int AktifUrunSayisi { get; set; }
    public int DusukStokluUrunSayisi { get; set; }
    public int ToplamSetSayisi { get; set; }
    public int AktifSetSayisi { get; set; }
    public int ToplamSiparisSayisi { get; set; }
    public decimal ToplamCiro { get; set; }
    public decimal ToplamTahminiNetKar { get; set; }
    public decimal OrtalamaKarMarjiYuzde { get; set; }
    public decimal BekleyenHakedisTutari { get; set; }
    public decimal VadesiGecmisHakedisTutari { get; set; }
    public decimal MutabikHakedisTutari { get; set; }
    public GiderDagilimiDto GiderDagilimi { get; set; } = new();
    public List<UrunKarOzetDto> EnKarliUrunler { get; set; } = [];
    public List<UrunKarOzetDto> ZararliVeyaDusukMarjliUrunler { get; set; } = [];

    /// <summary>Bütün aktif ürünlerin kâr özetleri (en düşük marjdan en yükseğe sıralı).</summary>
    public List<UrunKarOzetDto> UrunKarOzetleri { get; set; } = [];
}

/// <summary>
/// Katalog / sipariş bazlı toplam gider kalemlerinin dağılımı.
/// </summary>
public class GiderDagilimiDto
{
    public decimal ToplamMaliyet { get; set; }
    public decimal ToplamKomisyon { get; set; }
    public decimal ToplamKargo { get; set; }
    public decimal ToplamPlatformUcreti { get; set; }
    public decimal ToplamStopaj { get; set; }
    public decimal ToplamKdvMahsuplasma { get; set; }
    public decimal ToplamIadeRiski { get; set; }
}

/// <summary>
/// Dashboard ürün kârlılık tablosu için özet satır.
/// </summary>
public class UrunKarOzetDto
{
    public int UrunId { get; set; }
    public string TrendyolSku { get; set; } = string.Empty;
    public string Baslik { get; set; } = string.Empty;
    public string Kategori { get; set; } = string.Empty;
    public decimal SatisFiyati { get; set; }
    public decimal NetKar { get; set; }
    public decimal NetKarMarjiYuzde { get; set; }
    public decimal KargoOraniYuzde { get; set; }
    public int StokAdedi { get; set; }
}
