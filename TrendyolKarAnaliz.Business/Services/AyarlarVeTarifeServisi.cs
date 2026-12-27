using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Satıcı profili ayarları, kargo firmaları ve komisyon tarifeleri için yardımcı servis arayüzü.
/// </summary>
public interface IAyarlarVeTarifeServisi
{
    Task<SaticiAyarlari> AktifAyarlariGetirAsync(CancellationToken cancellationToken = default);
    Task<SaticiAyarlari> AyarlariKaydetAsync(SaticiAyarlari ayar, CancellationToken cancellationToken = default);
    Task<List<string>> KargoFirmalariniGetirAsync(CancellationToken cancellationToken = default);
    Task<List<string>> KategorileriGetirAsync(CancellationToken cancellationToken = default);
    Task<List<string>> AltKategorileriGetirAsync(string kategori, CancellationToken cancellationToken = default);
    Task<List<KomisyonTarifesi>> KomisyonTarifeleriniGetirAsync(CancellationToken cancellationToken = default);
    Task<List<KargoTarifesi>> KargoTarifeleriniGetirAsync(CancellationToken cancellationToken = default);
    Task<List<KargoBaremTarifesi>> KargoBaremTarifeleriniGetirAsync(CancellationToken cancellationToken = default);
    Task<int> KomisyonTarifeleriniKaydetAsync(IEnumerable<KomisyonTarifesi> tarifeler, CancellationToken cancellationToken = default);
    Task<int> KargoTarifeleriniKaydetAsync(IEnumerable<KargoTarifesi> tarifeler, CancellationToken cancellationToken = default);
    Task<int> KargoBaremTarifeleriniKaydetAsync(IEnumerable<KargoBaremTarifesi> tarifeler, CancellationToken cancellationToken = default);
}

/// <summary>
/// UI katmanının ayar ve tarife listelerine DataAccess'e doğrudan bağlanmadan erişmesini sağlar.
/// </summary>
public class AyarlarVeTarifeServisi : IAyarlarVeTarifeServisi
{
    private readonly AppDbContext _context;

    public AyarlarVeTarifeServisi(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<SaticiAyarlari> AktifAyarlariGetirAsync(CancellationToken cancellationToken = default)
    {
        var ayar = await _context.SaticiAyarlari
            .AsNoTracking()
            .OrderBy(a => a.Id)
            .FirstOrDefaultAsync(a => a.AktifMi, cancellationToken);

        return ayar ?? new SaticiAyarlari
        {
            SirketAdi = "Anadolu Dijital Ticaret Ltd. Şti.",
            SaticiSeviyesi = SaticiSeviyesi.Seviye3,
            VarsayilanKargoFirmasi = "TEX",
            PlatformHizmetBedeli = 10.19m,
            KdvMahsuplasmaOrani = 2.50m,
            IadeRiskiOrani = 3.50m
        };
    }

    public async Task<SaticiAyarlari> AyarlariKaydetAsync(
        SaticiAyarlari ayar,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ayar);

        var mevcut = await _context.SaticiAyarlari
            .OrderBy(a => a.Id)
            .FirstOrDefaultAsync(a => a.AktifMi, cancellationToken);

        if (mevcut is null)
        {
            await _context.SaticiAyarlari.AddAsync(ayar, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return ayar;
        }

        mevcut.SirketAdi = ayar.SirketAdi;
        mevcut.SaticiSeviyesi = ayar.SaticiSeviyesi;
        mevcut.KadinGirisimciMi = ayar.KadinGirisimciMi;
        mevcut.LokasyonBazliMi = ayar.LokasyonBazliMi;
        mevcut.VarsayilanKargoFirmasi = ayar.VarsayilanKargoFirmasi;
        mevcut.PlatformHizmetBedeli = ayar.PlatformHizmetBedeli;
        mevcut.KdvMahsuplasmaOrani = ayar.KdvMahsuplasmaOrani;
        mevcut.IadeRiskiOrani = ayar.IadeRiskiOrani;

        await _context.SaveChangesAsync(cancellationToken);
        return mevcut;
    }

    public async Task<List<string>> KargoFirmalariniGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.KargoTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .Select(k => k.KargoFirmasi)
            .Distinct()
            .OrderBy(f => f)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> KategorileriGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .Select(k => k.Kategori)
            .Distinct()
            .OrderBy(k => k)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> AltKategorileriGetirAsync(
        string kategori,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(kategori))
            return [];

        return await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi && k.Kategori == kategori && k.AltKategori != null)
            .Select(k => k.AltKategori!)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<KomisyonTarifesi>> KomisyonTarifeleriniGetirAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .OrderBy(k => k.Kategori)
            .ThenBy(k => k.AltKategori)
            .ThenBy(k => k.UrunGrubu)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<KargoTarifesi>> KargoTarifeleriniGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.KargoTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .OrderBy(k => k.KargoFirmasi)
            .ThenBy(k => k.Desi)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<KargoBaremTarifesi>> KargoBaremTarifeleriniGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.KargoBaremTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .OrderBy(k => k.KargoFirmasi)
            .ThenBy(k => k.TutarAraligi)
            .ThenBy(k => k.TeslimatPerformansi)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> KomisyonTarifeleriniKaydetAsync(
        IEnumerable<KomisyonTarifesi> tarifeler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tarifeler);
        var gelen = tarifeler.ToDictionary(t => t.Id);
        var mevcutlar = await _context.KomisyonTarifeleri
            .Where(t => gelen.Keys.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var degisen = 0;
        foreach (var m in mevcutlar)
        {
            var g = gelen[m.Id];
            if (m.OdemeVadeGunu != g.OdemeVadeGunu ||
                m.BazKomisyonOrani != g.BazKomisyonOrani ||
                m.Seviye5Orani != g.Seviye5Orani ||
                m.Seviye4Orani != g.Seviye4Orani ||
                m.Seviye3Orani != g.Seviye3Orani ||
                m.KadinGirisimciOrani != g.KadinGirisimciOrani ||
                m.LokasyonBazliOrani != g.LokasyonBazliOrani ||
                m.MarkaKomisyonOrani != g.MarkaKomisyonOrani)
            {
                m.OdemeVadeGunu = g.OdemeVadeGunu;
                m.BazKomisyonOrani = g.BazKomisyonOrani;
                m.Seviye5Orani = g.Seviye5Orani;
                m.Seviye4Orani = g.Seviye4Orani;
                m.Seviye3Orani = g.Seviye3Orani;
                m.KadinGirisimciOrani = g.KadinGirisimciOrani;
                m.LokasyonBazliOrani = g.LokasyonBazliOrani;
                m.MarkaKomisyonOrani = g.MarkaKomisyonOrani;
                degisen++;
            }
        }

        if (degisen > 0)
            await _context.SaveChangesAsync(cancellationToken);
        return degisen;
    }

    public async Task<int> KargoTarifeleriniKaydetAsync(
        IEnumerable<KargoTarifesi> tarifeler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tarifeler);
        var gelen = tarifeler.ToDictionary(t => t.Id);
        var mevcutlar = await _context.KargoTarifeleri
            .Where(t => gelen.Keys.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var degisen = 0;
        foreach (var m in mevcutlar)
        {
            var g = gelen[m.Id];
            if (m.KdvHaricFiyat != g.KdvHaricFiyat)
            {
                m.KdvHaricFiyat = g.KdvHaricFiyat;
                degisen++;
            }
        }

        if (degisen > 0)
            await _context.SaveChangesAsync(cancellationToken);
        return degisen;
    }

    public async Task<int> KargoBaremTarifeleriniKaydetAsync(
        IEnumerable<KargoBaremTarifesi> tarifeler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tarifeler);
        var gelen = tarifeler.ToDictionary(t => t.Id);
        var mevcutlar = await _context.KargoBaremTarifeleri
            .Where(t => gelen.Keys.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var degisen = 0;
        foreach (var m in mevcutlar)
        {
            var g = gelen[m.Id];
            if (m.KdvHaricFiyat != g.KdvHaricFiyat)
            {
                m.KdvHaricFiyat = g.KdvHaricFiyat;
                degisen++;
            }
        }

        if (degisen > 0)
            await _context.SaveChangesAsync(cancellationToken);
        return degisen;
    }
}
