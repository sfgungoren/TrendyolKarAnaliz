namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Sipariş ve hakediş mutabakat özet metrikleri.
/// </summary>
public class HakedisOzetDto
{
    public int ToplamSiparisSayisi { get; set; }
    public int MutabikSiparisSayisi { get; set; }
    public int BekleyenSiparisSayisi { get; set; }
    public int VadesiGecmisSiparisSayisi { get; set; }
    public int IadeVeIptalSayisi { get; set; }
    public decimal ToplamBeklenenHakedis { get; set; }
    public decimal ToplamGerceklesenHakedis { get; set; }
    public decimal BekleyenHakedisTutari { get; set; }
    public decimal VadesiGecmisHakedisTutari { get; set; }
    public decimal ToplamSapmaTutari { get; set; }
    public decimal SapmaYuzde { get; set; }
}

/// <summary>
/// Tek bir siparişin manuel mutabakat işlemi sonucunda hesaplanan sapma bilgisi.
/// </summary>
public class HakedisMutabakatSonucDto
{
    public int SiparisHakedisId { get; set; }
    public string TrendyolSiparisNo { get; set; } = string.Empty;
    public decimal BeklenenHakedisTutari { get; set; }
    public decimal GerceklesenHakedisTutari { get; set; }
    public decimal SapmaTutari { get; set; }
    public decimal SapmaYuzde { get; set; }
    public DateTime OdemeTarihi { get; set; }
    public bool MutabikMi { get; set; }
}
