namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Trendyol kategori, satıcı seviyesi ve marka bazlı komisyon tarife kaydı.
/// </summary>
public class KomisyonTarifesi : BaseEntity
{
    private string _kategori = string.Empty;
    private int _odemeVadeGunu;
    private decimal _bazKomisyonOrani;
    private decimal? _seviye5Orani;
    private decimal? _seviye4Orani;
    private decimal? _seviye3Orani;
    private decimal? _kadinGirisimciOrani;
    private decimal? _lokasyonBazliOrani;
    private decimal? _markaKomisyonOrani;

    public string Kategori
    {
        get => _kategori;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Kategori boş olamaz.", nameof(Kategori));
            _kategori = value.Trim();
        }
    }

    public string? AltKategori { get; set; }

    public string? UrunGrubu { get; set; }

    public int OdemeVadeGunu
    {
        get => _odemeVadeGunu;
        set
        {
            if (value < 0)
                throw new ArgumentException("Ödeme vade günü negatif olamaz.", nameof(OdemeVadeGunu));
            _odemeVadeGunu = value;
        }
    }

    public decimal BazKomisyonOrani
    {
        get => _bazKomisyonOrani;
        set
        {
            OranDogrula(value, nameof(BazKomisyonOrani));
            _bazKomisyonOrani = value;
        }
    }

    public decimal? Seviye5Orani
    {
        get => _seviye5Orani;
        set
        {
            OranDogrula(value, nameof(Seviye5Orani));
            _seviye5Orani = value;
        }
    }

    public decimal? Seviye4Orani
    {
        get => _seviye4Orani;
        set
        {
            OranDogrula(value, nameof(Seviye4Orani));
            _seviye4Orani = value;
        }
    }

    public decimal? Seviye3Orani
    {
        get => _seviye3Orani;
        set
        {
            OranDogrula(value, nameof(Seviye3Orani));
            _seviye3Orani = value;
        }
    }

    public decimal? KadinGirisimciOrani
    {
        get => _kadinGirisimciOrani;
        set
        {
            OranDogrula(value, nameof(KadinGirisimciOrani));
            _kadinGirisimciOrani = value;
        }
    }

    public decimal? LokasyonBazliOrani
    {
        get => _lokasyonBazliOrani;
        set
        {
            OranDogrula(value, nameof(LokasyonBazliOrani));
            _lokasyonBazliOrani = value;
        }
    }

    public string? MarkaAdi { get; set; }

    public decimal? MarkaKomisyonOrani
    {
        get => _markaKomisyonOrani;
        set
        {
            OranDogrula(value, nameof(MarkaKomisyonOrani));
            _markaKomisyonOrani = value;
        }
    }

    public virtual ICollection<UrunSeti> UrunSetleri { get; set; } = new List<UrunSeti>();

    private static void OranDogrula(decimal? oran, string alanAdi)
    {
        if (oran.HasValue && (oran.Value < 0 || oran.Value > 100))
            throw new ArgumentException($"{alanAdi} 0 ile 100 arasında olmalıdır.", alanAdi);
    }

    public override string OzetBilgiGetir() =>
        $"{Kategori} / {AltKategori ?? "-"} (Baz: %{BazKomisyonOrani:N2}, Vade: {OdemeVadeGunu} gün)";
}
