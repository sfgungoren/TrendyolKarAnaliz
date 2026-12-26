namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Birden fazla ürünün bir araya getirilmesiyle oluşturulan kârlı paket/set tanımı.
/// </summary>
public class UrunSeti : BaseEntity
{
    private string _setAdi = string.Empty;
    private decimal _satisFiyati;

    public string SetAdi
    {
        get => _setAdi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Set adı boş olamaz.", nameof(SetAdi));
            _setAdi = value.Trim();
        }
    }

    public string? KategoriEtiketi { get; set; }

    public int KomisyonTarifesiId { get; set; }

    public virtual KomisyonTarifesi? KomisyonTarifesi { get; set; }

    public decimal SatisFiyati
    {
        get => _satisFiyati;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Set satış fiyatı sıfırdan büyük olmalıdır.", nameof(SatisFiyati));
            _satisFiyati = value;
        }
    }

    public virtual ICollection<SetUrunu> SetUrunleri { get; set; } = new List<SetUrunu>();
    public virtual ICollection<KampanyaKaydi> Kampanyalar { get; set; } = new List<KampanyaKaydi>();

    public override string OzetBilgiGetir() =>
        $"{SetAdi} ({SatisFiyati:N2} TL, {SetUrunleri.Count} kalem ürün)";
}
