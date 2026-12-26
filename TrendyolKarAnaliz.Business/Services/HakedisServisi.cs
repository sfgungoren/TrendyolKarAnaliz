using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Sipariş hakediş takibi, vade sınıflandırması ve manuel mutabakat servis arayüzü.
/// </summary>
public interface IHakedisServisi
{
    Task<List<SiparisHakedis>> TumSiparisleriGetirAsync(CancellationToken cancellationToken = default);
    Task<List<SiparisHakedis>> BekleyenleriGetirAsync(CancellationToken cancellationToken = default);
    Task<List<SiparisHakedis>> VadesiGecmisleriGetirAsync(CancellationToken cancellationToken = default);
    Task<List<SiparisHakedis>> MutabikOlanlariGetirAsync(CancellationToken cancellationToken = default);
    Task<HakedisOzetDto> OzetGetirAsync(CancellationToken cancellationToken = default);

    Task<HakedisMutabakatSonucDto> MutabakatIsleAsync(
        int siparisHakedisId,
        decimal gerceklesenHakedisTutari,
        DateTime? odemeTarihi = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Trendyol hakediş ve ödeme mutabakatı (ledger) servisi.
/// </summary>
public class HakedisServisi : IHakedisServisi
{
    private readonly AppDbContext _context;

    public HakedisServisi(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<List<SiparisHakedis>> TumSiparisleriGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .OrderByDescending(s => s.SiparisTarihi)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SiparisHakedis>> BekleyenleriGetirAsync(CancellationToken cancellationToken = default)
    {
        var bugun = DateTime.Today;
        return await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .Where(s =>
                !s.MutabikMi &&
                s.Durum != SiparisDurumu.IadeEdildi &&
                s.Durum != SiparisDurumu.Iptal &&
                s.BeklenenOdemeTarihi >= bugun)
            .OrderBy(s => s.BeklenenOdemeTarihi)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SiparisHakedis>> VadesiGecmisleriGetirAsync(CancellationToken cancellationToken = default)
    {
        var bugun = DateTime.Today;
        return await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .Where(s =>
                !s.MutabikMi &&
                s.Durum == SiparisDurumu.TeslimEdildi &&
                s.BeklenenOdemeTarihi < bugun)
            .OrderBy(s => s.BeklenenOdemeTarihi)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SiparisHakedis>> MutabikOlanlariGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .Where(s => s.MutabikMi)
            .OrderByDescending(s => s.OdemeTarihi ?? s.BeklenenOdemeTarihi)
            .ToListAsync(cancellationToken);
    }

    public async Task<HakedisOzetDto> OzetGetirAsync(CancellationToken cancellationToken = default)
    {
        var bugun = DateTime.Today;
        var tumSiparisler = await _context.SiparisHakedisleri
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var mutabiklar = tumSiparisler.Where(s => s.MutabikMi).ToList();
        var vadesiGecmisler = tumSiparisler
            .Where(s => !s.MutabikMi && s.Durum == SiparisDurumu.TeslimEdildi && s.BeklenenOdemeTarihi < bugun)
            .ToList();
        var bekleyenler = tumSiparisler
            .Where(s => !s.MutabikMi &&
                        s.Durum != SiparisDurumu.IadeEdildi &&
                        s.Durum != SiparisDurumu.Iptal &&
                        s.BeklenenOdemeTarihi >= bugun)
            .ToList();
        var iadeVeIptaller = tumSiparisler
            .Where(s => s.Durum is SiparisDurumu.IadeEdildi or SiparisDurumu.Iptal)
            .ToList();

        var mutabikBeklenenToplam = mutabiklar.Sum(s => s.BeklenenHakedisTutari);
        var mutabikGerceklesenToplam = mutabiklar.Sum(s => s.GerceklesenHakedisTutari ?? 0m);
        var toplamSapma = Yuvarla(mutabikGerceklesenToplam - mutabikBeklenenToplam);
        var sapmaYuzde = mutabikBeklenenToplam != 0m
            ? Yuvarla((toplamSapma / Math.Abs(mutabikBeklenenToplam)) * 100m)
            : 0m;

        return new HakedisOzetDto
        {
            ToplamSiparisSayisi = tumSiparisler.Count,
            MutabikSiparisSayisi = mutabiklar.Count,
            BekleyenSiparisSayisi = bekleyenler.Count,
            VadesiGecmisSiparisSayisi = vadesiGecmisler.Count,
            IadeVeIptalSayisi = iadeVeIptaller.Count,
            ToplamBeklenenHakedis = Yuvarla(tumSiparisler.Sum(s => s.BeklenenHakedisTutari)),
            ToplamGerceklesenHakedis = Yuvarla(mutabikGerceklesenToplam),
            BekleyenHakedisTutari = Yuvarla(bekleyenler.Sum(s => s.BeklenenHakedisTutari)),
            VadesiGecmisHakedisTutari = Yuvarla(vadesiGecmisler.Sum(s => s.BeklenenHakedisTutari)),
            ToplamSapmaTutari = toplamSapma,
            SapmaYuzde = sapmaYuzde
        };
    }

    public async Task<HakedisMutabakatSonucDto> MutabakatIsleAsync(
        int siparisHakedisId,
        decimal gerceklesenHakedisTutari,
        DateTime? odemeTarihi = null,
        CancellationToken cancellationToken = default)
    {
        var kayit = await _context.SiparisHakedisleri
            .FirstOrDefaultAsync(s => s.Id == siparisHakedisId, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={siparisHakedisId} olan sipariş/hakediş kaydı bulunamadı.");

        var efektifOdemeTarihi = odemeTarihi ?? DateTime.Today;

        kayit.GerceklesenHakedisTutari = Yuvarla(gerceklesenHakedisTutari);
        kayit.OdemeTarihi = efektifOdemeTarihi;
        kayit.MutabikMi = true;

        await _context.SaveChangesAsync(cancellationToken);

        var sapmaTutari = Yuvarla(kayit.GerceklesenHakedisTutari.Value - kayit.BeklenenHakedisTutari);
        var sapmaYuzde = kayit.BeklenenHakedisTutari != 0m
            ? Yuvarla((sapmaTutari / Math.Abs(kayit.BeklenenHakedisTutari)) * 100m)
            : 0m;

        return new HakedisMutabakatSonucDto
        {
            SiparisHakedisId = kayit.Id,
            TrendyolSiparisNo = kayit.TrendyolSiparisNo,
            BeklenenHakedisTutari = kayit.BeklenenHakedisTutari,
            GerceklesenHakedisTutari = kayit.GerceklesenHakedisTutari.Value,
            SapmaTutari = sapmaTutari,
            SapmaYuzde = sapmaYuzde,
            OdemeTarihi = efektifOdemeTarihi,
            MutabikMi = kayit.MutabikMi
        };
    }

    private static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
