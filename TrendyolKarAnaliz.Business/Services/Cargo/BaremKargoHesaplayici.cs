using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Seed;

namespace TrendyolKarAnaliz.Business.Services.Cargo;

/// <summary>
/// Trendyol 350 TL altı ve 10 desi veya altı siparişler için sabit barem kargo hesaplama stratejisi.
/// </summary>
public class BaremKargoHesaplayici : IKargoHesaplayici
{
    public const decimal BaremUstSinirTl = 350m;
    public const decimal BaremAltDilimSinirTl = 200m;
    public const decimal BaremMaksimumDesi = 10m;

    private static readonly HashSet<string> HaricTutulanFirmalar = new(StringComparer.OrdinalIgnoreCase)
    {
        "CEVA",
        "CEVA Tedarik",
        "Horoz"
    };

    private readonly AppDbContext _context;
    private readonly NormalDesiKargoHesaplayici _normalFallback;

    public BaremKargoHesaplayici(AppDbContext context, NormalDesiKargoHesaplayici? normalFallback = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _normalFallback = normalFallback ?? new NormalDesiKargoHesaplayici(context);
    }

    /// <summary>
    /// Verilen parametrelerin Trendyol barem kargo sistemine uygun olup olmadığını kontrol eder.
    /// </summary>
    public static bool BaremUygunMu(string kargoFirmasi, decimal desi, decimal satisFiyati)
    {
        if (string.IsNullOrWhiteSpace(kargoFirmasi))
            return false;

        var normalized = DataSeeder.NormalizeCarrierName(kargoFirmasi);
        return satisFiyati < BaremUstSinirTl
            && desi <= BaremMaksimumDesi
            && !HaricTutulanFirmalar.Contains(normalized);
    }

    public async Task<(decimal KdvHaricFiyat, string Yontem)> HesaplaAsync(
        string kargoFirmasi,
        decimal desi,
        decimal satisFiyati,
        bool zamanindaTeslimMi)
    {
        if (satisFiyati <= 0)
            throw new GecersizFiyatException(satisFiyati);

        if (desi <= 0)
            throw new ArgumentException("Desi sıfırdan büyük olmalıdır.", nameof(desi));

        var normalizedFirma = DataSeeder.NormalizeCarrierName(kargoFirmasi);

        if (!BaremUygunMu(normalizedFirma, desi, satisFiyati))
            return await _normalFallback.HesaplaAsync(normalizedFirma, desi, satisFiyati, zamanindaTeslimMi);

        var tutarAraligi = satisFiyati < BaremAltDilimSinirTl ? "0-199.99" : "200-349.99";
        var teslimatPerformansi = zamanindaTeslimMi ? "zamaninda" : "gec_teslim";

        var baremTarife = await _context.KargoBaremTarifeleri
            .AsNoTracking()
            .FirstOrDefaultAsync(b =>
                b.AktifMi &&
                b.KargoFirmasi == normalizedFirma &&
                b.TutarAraligi == tutarAraligi &&
                b.TeslimatPerformansi == teslimatPerformansi);

        if (baremTarife is not null)
            return (baremTarife.KdvHaricFiyat, "Barem");

        // Barem tablosunda ilgili firma bulunamazsa normal desi tarifesine düşülür
        return await _normalFallback.HesaplaAsync(normalizedFirma, desi, satisFiyati, zamanindaTeslimMi);
    }
}
