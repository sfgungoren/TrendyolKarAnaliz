namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// 350 TL altı siparişler için geçerli Trendyol barem kargo tarife kaydı.
/// </summary>
public class KargoBaremTarifesi : BaseEntity
{
    public static readonly string[] GecerliTutarAraliklari = ["0-199.99", "200-349.99"];
    public static readonly string[] GecerliTeslimatPerformanslari = ["zamaninda", "gec_teslim"];

    private string _kargoFirmasi = string.Empty;
    private string _tutarAraligi = string.Empty;
    private string _teslimatPerformansi = string.Empty;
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
    /// Barem sepet tutar aralığı ("0-199.99" veya "200-349.99").
    /// </summary>
    public string TutarAraligi
    {
        get => _tutarAraligi;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || !GecerliTutarAraliklari.Contains(value.Trim()))
                throw new ArgumentException("Tutar aralığı '0-199.99' veya '200-349.99' olmalıdır.", nameof(TutarAraligi));
            _tutarAraligi = value.Trim();
        }
    }

    /// <summary>
    /// Teslimat performansı ("zamaninda" veya "gec_teslim").
    /// </summary>
    public string TeslimatPerformansi
    {
        get => _teslimatPerformansi;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || !GecerliTeslimatPerformanslari.Contains(value.Trim()))
                throw new ArgumentException("Teslimat performansı 'zamaninda' veya 'gec_teslim' olmalıdır.", nameof(TeslimatPerformansi));
            _teslimatPerformansi = value.Trim();
        }
    }

    public decimal KdvHaricFiyat
    {
        get => _kdvHaricFiyat;
        set
        {
            if (value < 0)
                throw new ArgumentException("KDV hariç barem fiyatı negatif olamaz.", nameof(KdvHaricFiyat));
            _kdvHaricFiyat = value;
        }
    }

    public override string OzetBilgiGetir() =>
        $"{KargoFirmasi} [{TutarAraligi} / {TeslimatPerformansi}]: {KdvHaricFiyat:N2} TL + KDV";
}
