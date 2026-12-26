using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Kampanya simülasyonu ve katılım kaydı.
/// </summary>
public class KampanyaKaydi : BaseEntity
{
    private string _kampanyaAdi = string.Empty;
    private DateTime _baslangicTarihi;
    private DateTime _bitisTarihi;
    private decimal _indirimOrani;
    private decimal? _trendyolKatkiOrani;
    private decimal? _kampanyaKomisyonOrani;
    private decimal? _kuponSaticiPayiOrani;

    public string KampanyaAdi
    {
        get => _kampanyaAdi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Kampanya adı boş olamaz.", nameof(KampanyaAdi));
            _kampanyaAdi = value.Trim();
        }
    }

    public KampanyaTipi KampanyaTipi { get; set; }

    public DateTime BaslangicTarihi
    {
        get => _baslangicTarihi;
        set
        {
            if (_bitisTarihi != default && value > _bitisTarihi)
                throw new ArgumentException("Başlangıç tarihi bitiş tarihinden sonra olamaz.", nameof(BaslangicTarihi));
            _baslangicTarihi = value;
        }
    }

    public DateTime BitisTarihi
    {
        get => _bitisTarihi;
        set
        {
            if (_baslangicTarihi != default && value < _baslangicTarihi)
                throw new ArgumentException("Bitiş tarihi başlangıç tarihinden önce olamaz.", nameof(BitisTarihi));
            _bitisTarihi = value;
        }
    }

    public decimal IndirimOrani
    {
        get => _indirimOrani;
        set
        {
            OranDogrula(value, nameof(IndirimOrani));
            _indirimOrani = value;
        }
    }

    public decimal? TrendyolKatkiOrani
    {
        get => _trendyolKatkiOrani;
        set
        {
            OranDogrula(value, nameof(TrendyolKatkiOrani));
            _trendyolKatkiOrani = value;
        }
    }

    public decimal? KampanyaKomisyonOrani
    {
        get => _kampanyaKomisyonOrani;
        set
        {
            OranDogrula(value, nameof(KampanyaKomisyonOrani));
            _kampanyaKomisyonOrani = value;
        }
    }

    public decimal? KuponSaticiPayiOrani
    {
        get => _kuponSaticiPayiOrani;
        set
        {
            OranDogrula(value, nameof(KuponSaticiPayiOrani));
            _kuponSaticiPayiOrani = value;
        }
    }

    public int? UrunId { get; set; }
    public virtual Urun? Urun { get; set; }

    public int? UrunSetiId { get; set; }
    public virtual UrunSeti? UrunSeti { get; set; }

    public decimal SimuleNetKar { get; set; }

    public string? Notlar { get; set; }

    private static void OranDogrula(decimal? oran, string alanAdi)
    {
        if (oran.HasValue && (oran.Value < 0 || oran.Value > 100))
            throw new ArgumentException($"{alanAdi} 0 ile 100 arasında olmalıdır.", alanAdi);
    }

    public override string OzetBilgiGetir() =>
        $"{KampanyaAdi} ({KampanyaTipi}) - Simüle Net Kâr: {SimuleNetKar:N2} TL";
}
