using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Trendyol siparişi ve buna bağlı hakediş/ödeme mutabakat kaydı.
/// </summary>
public class SiparisHakedis : BaseEntity
{
    private string _trendyolSiparisNo = string.Empty;
    private decimal _satisFiyati;
    private string _kargoFirmasi = string.Empty;
    private decimal _desi;

    public string TrendyolSiparisNo
    {
        get => _trendyolSiparisNo;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Trendyol sipariş numarası boş olamaz.", nameof(TrendyolSiparisNo));
            _trendyolSiparisNo = value.Trim();
        }
    }

    public int UrunId { get; set; }
    public virtual Urun? Urun { get; set; }

    public decimal SatisFiyati
    {
        get => _satisFiyati;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Sipariş satış fiyatı sıfırdan büyük olmalıdır.", nameof(SatisFiyati));
            _satisFiyati = value;
        }
    }

    public DateTime SiparisTarihi { get; set; }

    public SiparisDurumu Durum { get; set; }

    public bool ZamanindaTeslimMi { get; set; } = true;

    public string KargoFirmasi
    {
        get => _kargoFirmasi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Kargo firması boş olamaz.", nameof(KargoFirmasi));
            _kargoFirmasi = value.Trim();
        }
    }

    public decimal Desi
    {
        get => _desi;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Sipariş desi değeri sıfırdan büyük olmalıdır.", nameof(Desi));
            _desi = value;
        }
    }

    public decimal TahminiNetKar { get; set; }

    public DateTime BeklenenOdemeTarihi { get; set; }

    public decimal BeklenenHakedisTutari { get; set; }

    public decimal? GerceklesenHakedisTutari { get; set; }

    public DateTime? OdemeTarihi { get; set; }

    public bool MutabikMi { get; set; }

    public override string OzetBilgiGetir() =>
        $"Sipariş {TrendyolSiparisNo} ({Durum}) - Beklenen Hakediş: {BeklenenHakedisTutari:N2} TL";
}
