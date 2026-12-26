using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Satıcı profili ve kâr hesaplama parametre ayarları.
/// </summary>
public class SaticiAyarlari : BaseEntity
{
    private string _sirketAdi = string.Empty;
    private string _varsayilanKargoFirmasi = string.Empty;
    private decimal _platformHizmetBedeli;
    private decimal _kdvMahsuplasmaOrani;
    private decimal _iadeRiskiOrani;

    public string SirketAdi
    {
        get => _sirketAdi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Şirket adı boş olamaz.", nameof(SirketAdi));
            _sirketAdi = value.Trim();
        }
    }

    public SaticiSeviyesi SaticiSeviyesi { get; set; } = SaticiSeviyesi.Seviye3;

    public bool KadinGirisimciMi { get; set; }

    public bool LokasyonBazliMi { get; set; }

    public string VarsayilanKargoFirmasi
    {
        get => _varsayilanKargoFirmasi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Varsayılan kargo firması boş olamaz.", nameof(VarsayilanKargoFirmasi));
            _varsayilanKargoFirmasi = value.Trim();
        }
    }

    public decimal PlatformHizmetBedeli
    {
        get => _platformHizmetBedeli;
        set
        {
            if (value < 0)
                throw new ArgumentException("Platform hizmet bedeli negatif olamaz.", nameof(PlatformHizmetBedeli));
            _platformHizmetBedeli = value;
        }
    }

    public decimal KdvMahsuplasmaOrani
    {
        get => _kdvMahsuplasmaOrani;
        set
        {
            if (value < 0 || value > 100)
                throw new ArgumentException("KDV mahsuplaşma oranı 0 ile 100 arasında olmalıdır.", nameof(KdvMahsuplasmaOrani));
            _kdvMahsuplasmaOrani = value;
        }
    }

    public decimal IadeRiskiOrani
    {
        get => _iadeRiskiOrani;
        set
        {
            if (value < 0 || value > 100)
                throw new ArgumentException("İade riski oranı 0 ile 100 arasında olmalıdır.", nameof(IadeRiskiOrani));
            _iadeRiskiOrani = value;
        }
    }

    public override string OzetBilgiGetir() =>
        $"{SirketAdi} ({SaticiSeviyesi}, Kargo: {VarsayilanKargoFirmasi})";
}
