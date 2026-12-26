namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Kargo firması ve desi/kg bazlı standart kargo tarife kaydı.
/// </summary>
public class KargoTarifesi : BaseEntity
{
    private string _kargoFirmasi = string.Empty;
    private int _desi;
    private decimal _kdvHaricFiyat;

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

    /// <summary>
    /// Desi/kg değeri (Trendyol tarifesinde 0 desiden başlar).
    /// </summary>
    public int Desi
    {
        get => _desi;
        set
        {
            if (value < 0)
                throw new ArgumentException("Kargo tarifesi desi değeri negatif olamaz.", nameof(Desi));
            _desi = value;
        }
    }

    public decimal KdvHaricFiyat
    {
        get => _kdvHaricFiyat;
        set
        {
            if (value < 0)
                throw new ArgumentException("KDV hariç kargo fiyatı negatif olamaz.", nameof(KdvHaricFiyat));
            _kdvHaricFiyat = value;
        }
    }

    public override string OzetBilgiGetir() =>
        $"{KargoFirmasi} ({Desi} Desi): {KdvHaricFiyat:N2} TL + KDV";
}
