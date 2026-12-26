namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Satıcının Trendyol kataloğundaki ürün kaydı.
/// </summary>
public class Urun : BaseEntity
{
    private string _trendyolSku = string.Empty;
    private string _baslik = string.Empty;
    private string _kategori = string.Empty;
    private decimal _maliyetFiyati;
    private decimal _satisFiyati;
    private int _stokAdedi;
    private decimal _desi;
    private decimal? _ozelKomisyonOrani;

    public string TrendyolSku
    {
        get => _trendyolSku;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Trendyol SKU boş olamaz.", nameof(TrendyolSku));
            _trendyolSku = value.Trim();
        }
    }

    public string Baslik
    {
        get => _baslik;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Ürün başlığı boş olamaz.", nameof(Baslik));
            _baslik = value.Trim();
        }
    }

    public string Kategori
    {
        get => _kategori;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Ürün kategorisi boş olamaz.", nameof(Kategori));
            _kategori = value.Trim();
        }
    }

    public string? AltKategori { get; set; }

    public string? UrunGrubu { get; set; }

    public string? Marka { get; set; }

    /// <summary>
    /// KDV dahil tedarik/maliyet fiyatı (TL).
    /// </summary>
    public decimal MaliyetFiyati
    {
        get => _maliyetFiyati;
        set
        {
            if (value < 0)
                throw new ArgumentException("Maliyet fiyatı negatif olamaz.", nameof(MaliyetFiyati));
            _maliyetFiyati = value;
        }
    }

    /// <summary>
    /// Trendyol satış fiyatı (TL).
    /// </summary>
    public decimal SatisFiyati
    {
        get => _satisFiyati;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Satış fiyatı sıfırdan büyük olmalıdır.", nameof(SatisFiyati));
            _satisFiyati = value;
        }
    }

    public int StokAdedi
    {
        get => _stokAdedi;
        set
        {
            if (value < 0)
                throw new ArgumentException("Stok adedi negatif olamaz.", nameof(StokAdedi));
            _stokAdedi = value;
        }
    }

    /// <summary>
    /// Kargo hesaplamasında kullanılan ürün desi/ağırlık değeri.
    /// </summary>
    public decimal Desi
    {
        get => _desi;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Desi değeri sıfırdan büyük olmalıdır.", nameof(Desi));
            _desi = value;
        }
    }

    /// <summary>
    /// Ürüne özel manuel komisyon oranı (%). Null ise kategori/marka tarifesinden alınır.
    /// </summary>
    public decimal? OzelKomisyonOrani
    {
        get => _ozelKomisyonOrani;
        set
        {
            if (value.HasValue && (value.Value < 0 || value.Value > 100))
                throw new ArgumentException("Özel komisyon oranı 0 ile 100 arasında olmalıdır.", nameof(OzelKomisyonOrani));
            _ozelKomisyonOrani = value;
        }
    }

    /// <summary>
    /// Virgülle ayrılmış ürün etiketleri (set önerisi ve gruplama için).
    /// </summary>
    public string? Etiketler { get; set; }

    public virtual ICollection<SetUrunu> SetUrunleri { get; set; } = new List<SetUrunu>();
    public virtual ICollection<SiparisHakedis> Siparisler { get; set; } = new List<SiparisHakedis>();
    public virtual ICollection<KampanyaKaydi> Kampanyalar { get; set; } = new List<KampanyaKaydi>();

    public override string OzetBilgiGetir() =>
        $"{TrendyolSku} - {Baslik} (Satış: {SatisFiyati:N2} TL, Maliyet: {MaliyetFiyati:N2} TL)";
}
