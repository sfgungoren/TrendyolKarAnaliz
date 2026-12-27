using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.DTOs;

public class TrendyolUrunDto
{
    public string Sku { get; set; } = string.Empty;
    public string Baslik { get; set; } = string.Empty;
    public string Kategori { get; set; } = "Genel";
    public string? Marka { get; set; }
    public decimal SatisFiyati { get; set; }
    public int StokAdedi { get; set; }
    public decimal Desi { get; set; } = 1m;
    public decimal? KomisyonOrani { get; set; }
    public bool AktifMi { get; set; } = true;
}

public class TrendyolSiparisDto
{
    public string SiparisNo { get; set; } = string.Empty;
    public string UrunSku { get; set; } = string.Empty;
    public string UrunBaslik { get; set; } = string.Empty;
    public decimal SatisFiyati { get; set; }
    public DateTime SiparisTarihi { get; set; }
    public SiparisDurumu Durum { get; set; } = SiparisDurumu.TeslimEdildi;
    public bool ZamanindaTeslimMi { get; set; } = true;
    public string KargoFirmasi { get; set; } = "TEX";
    public decimal Desi { get; set; } = 1m;
}

public class TrendyolHakedisHareketiDto
{
    public string SiparisNo { get; set; } = string.Empty;
    public string IslemTipi { get; set; } = string.Empty;
    public decimal AlacakTutari { get; set; }
    public decimal BorcTutari { get; set; }
    public decimal NetTutar => AlacakTutari - BorcTutari;
    public decimal? KomisyonOrani { get; set; }
    public decimal? KomisyonTutari { get; set; }
    public DateTime IslemTarihi { get; set; }
    public DateTime? OdemeTarihi { get; set; }
}

public class KomisyonUyusmazlikDto
{
    public int UrunId { get; set; }
    public string TrendyolSku { get; set; } = string.Empty;
    public string UrunBaslik { get; set; } = string.Empty;
    public decimal SistemKomisyonOrani { get; set; }
    public decimal GercekTrendyolKomisyonOrani { get; set; }
    public decimal FarkPuan => Math.Round(GercekTrendyolKomisyonOrani - SistemKomisyonOrani, 2);
}

public class TrendyolSenkronSonucDto
{
    public int UrunEklenen { get; set; }
    public int UrunGuncellenen { get; set; }
    public int SiparisEklenen { get; set; }
    public int SiparisGuncellenen { get; set; }
    public int MutabikEslesen { get; set; }
    public List<KomisyonUyusmazlikDto> KomisyonUyusmazliklari { get; set; } = [];
    public List<string> Mesajlar { get; set; } = [];
}

public class HakedisDogrulamaSatirDto
{
    public int SiparisId { get; set; }
    public string TrendyolSiparisNo { get; set; } = string.Empty;
    public string UrunSku { get; set; } = string.Empty;
    public string UrunBaslik { get; set; } = string.Empty;
    public DateTime SiparisTarihi { get; set; }
    public SiparisDurumu Durum { get; set; }
    public decimal SatisFiyati { get; set; }
    public decimal BeklenenHakedis { get; set; }
    public decimal GerceklesenHakedis { get; set; }
    public decimal SapmaTutari { get; set; }
    public decimal SapmaYuzde { get; set; }
    public DateTime? OdemeTarihi { get; set; }
}

public class HakedisDogrulamaOzetDto
{
    public int KarsilastirilanSiparisSayisi { get; set; }
    public decimal OrtalamaSapmaYuzde { get; set; }
    public decimal ToplamSapmaTutari { get; set; }
    public decimal IadeZarariTutari { get; set; }
    public int KomisyonUyusmazlikSayisi { get; set; }
    public List<HakedisDogrulamaSatirDto> Satirlar { get; set; } = [];
    public List<KomisyonUyusmazlikDto> KomisyonUyusmazliklari { get; set; } = [];
}

public class XmlSenkronSonucDto
{
    public int OkunanKayitSayisi { get; set; }
    public int GuncellenenUrunSayisi { get; set; }
    public int StokSifirlananUrunSayisi { get; set; }
    public int PasifeCekilenSetSayisi { get; set; }
    public List<string> Mesajlar { get; set; } = [];
}
