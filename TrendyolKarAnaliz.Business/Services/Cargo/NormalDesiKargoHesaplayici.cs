using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Seed;

namespace TrendyolKarAnaliz.Business.Services.Cargo;

/// <summary>
/// Desi/kg bazlı standart Trendyol kargo tarifesi hesaplama stratejisi.
/// </summary>
public class NormalDesiKargoHesaplayici : IKargoHesaplayici
{
    private readonly AppDbContext _context;

    public NormalDesiKargoHesaplayici(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<(decimal KdvHaricFiyat, string Yontem)> HesaplaAsync(
        string kargoFirmasi,
        decimal desi,
        decimal satisFiyati,
        bool zamanindaTeslimMi)
    {
        if (string.IsNullOrWhiteSpace(kargoFirmasi))
            throw new KargoTarifeBulunamadiException(kargoFirmasi ?? string.Empty, desi, "Kargo firması belirtilmedi.");

        if (desi < 0)
            throw new ArgumentException("Desi değeri negatif olamaz.", nameof(desi));

        var normalizedFirma = DataSeeder.NormalizeCarrierName(kargoFirmasi);
        var yuvarlanmisDesi = (int)Math.Round(desi, 0, MidpointRounding.AwayFromZero);

        var tarife = await _context.KargoTarifeleri
            .AsNoTracking()
            .FirstOrDefaultAsync(k =>
                k.AktifMi &&
                k.KargoFirmasi == normalizedFirma &&
                k.Desi == yuvarlanmisDesi);

        // İstenen desi tablo üst sınırını aşıyorsa ilgili firmanın en yüksek desi tarifesi fallback olarak kullanılır
        tarife ??= await _context.KargoTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi && k.KargoFirmasi == normalizedFirma)
            .OrderByDescending(k => k.Desi)
            .FirstOrDefaultAsync();

        if (tarife is null)
            throw new KargoTarifeBulunamadiException(normalizedFirma, desi);

        return (tarife.KdvHaricFiyat, "Normal Desi");
    }
}
