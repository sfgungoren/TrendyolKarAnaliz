using TrendyolKarAnaliz.DataAccess.Context;

namespace TrendyolKarAnaliz.Business.Services.Cargo;

/// <summary>
/// Koşullara göre uygun kargo hesaplama stratejisini üreten fabrika (Factory Pattern).
/// </summary>
public class KargoHesaplayiciFabrikasi
{
    private readonly AppDbContext _context;

    public KargoHesaplayiciFabrikasi(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <summary>
    /// Satış tutarı &lt; 350 TL, desi &lt;= 10 ve hariç tutulan firmalardan değilse
    /// <see cref="BaremKargoHesaplayici"/>; aksi halde <see cref="NormalDesiKargoHesaplayici"/> döner.
    /// </summary>
    public IKargoHesaplayici Olustur(string kargoFirmasi, decimal desi, decimal satisFiyati)
    {
        var normal = new NormalDesiKargoHesaplayici(_context);
        return BaremKargoHesaplayici.BaremUygunMu(kargoFirmasi, desi, satisFiyati)
            ? new BaremKargoHesaplayici(_context, normal)
            : normal;
    }
}
