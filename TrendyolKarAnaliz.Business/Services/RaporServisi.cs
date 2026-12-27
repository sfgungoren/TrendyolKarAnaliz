using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Dashboard KPI, gider dağılımı ve kârlılık sıralama raporları servis arayüzü.
/// </summary>
public interface IRaporServisi
{
    Task<DashboardOzetDto> DashboardOzetiGetirAsync(
        int enKarliLimit = 5,
        int dusukStokEsigi = 20,
        CancellationToken cancellationToken = default);

    Task<BildirimOzetDto> BildirimOzetiGetirAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Katalog, sipariş ve hakediş verilerinden Dashboard özet metriklerini üreten raporlama servisi.
/// </summary>
public class RaporServisi : IRaporServisi
{
    private readonly AppDbContext _context;
    private readonly IKarHesaplamaServisi _karServisi;
    private readonly IHakedisServisi _hakedisServisi;

    public RaporServisi(
        AppDbContext context,
        IKarHesaplamaServisi karServisi,
        IHakedisServisi hakedisServisi)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
        _hakedisServisi = hakedisServisi ?? throw new ArgumentNullException(nameof(hakedisServisi));
    }

    public async Task<DashboardOzetDto> DashboardOzetiGetirAsync(
        int enKarliLimit = 5,
        int dusukStokEsigi = 20,
        CancellationToken cancellationToken = default)
    {
        var urunler = await _context.Urunler
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var setler = await _context.UrunSetleri
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var siparisler = await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .ToListAsync(cancellationToken);

        var hakedisOzet = await _hakedisServisi.OzetGetirAsync(cancellationToken);

        // Katalog bazlı ürün kâr özetleri (sipariş yoksa katalog bazlı tahmini gider dağılımında da kullanılır)
        var urunOzetleri = new List<UrunKarOzetDto>(urunler.Count);
        var katalogGiderDagilimi = new GiderDagilimiDto();
        foreach (var urun in urunler.Where(u => u.AktifMi))
        {
            var kirilim = await _karServisi.HesaplaAsync(urun, cancellationToken: cancellationToken);
            katalogGiderDagilimi.ToplamMaliyet += kirilim.MaliyetFiyati;
            katalogGiderDagilimi.ToplamKomisyon += kirilim.KomisyonTutari;
            katalogGiderDagilimi.ToplamKargo += kirilim.KargoToplam;
            katalogGiderDagilimi.ToplamPlatformUcreti += kirilim.PlatformUcreti;
            katalogGiderDagilimi.ToplamStopaj += kirilim.StopajTutari;
            katalogGiderDagilimi.ToplamKdvMahsuplasma += kirilim.KdvMahsuplasma;
            katalogGiderDagilimi.ToplamIadeRiski += kirilim.IadeRiski;

            urunOzetleri.Add(new UrunKarOzetDto
            {
                UrunId = urun.Id,
                TrendyolSku = urun.TrendyolSku,
                Baslik = urun.Baslik,
                Kategori = urun.Kategori,
                SatisFiyati = urun.SatisFiyati,
                NetKar = kirilim.NetKar,
                NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
                KargoOraniYuzde = kirilim.KargoOraniYuzde,
                StokAdedi = urun.StokAdedi
            });
        }

        // Aktif (iptal ve iade olmayan) siparişler üzerinden ciro ve 10 kalemli gider dağılımı
        var gecerliSiparisler = siparisler
            .Where(s => s.Durum is not (SiparisDurumu.Iptal or SiparisDurumu.IadeEdildi))
            .ToList();

        var giderDagilimi = new GiderDagilimiDto();
        decimal toplamCiro = 0m;
        decimal toplamNetKar = 0m;
        var katalogTahminiKullanildi = false;

        if (gecerliSiparisler.Count == 0 && urunOzetleri.Count > 0)
        {
            // Sipariş yoksa aktif ürünlerin 1'er adetlik tahmini gider dağılımını göster (grafik boş kalmaz)
            giderDagilimi = katalogGiderDagilimi;
            katalogTahminiKullanildi = true;
        }
        else
        {
            foreach (var siparis in gecerliSiparisler)
            {
                toplamCiro += siparis.SatisFiyati;

                if (siparis.Urun is not null)
                {
                    var kirilim = await _karServisi.HesaplaAsync(
                        siparis.Urun,
                        satisFiyati: siparis.SatisFiyati,
                        zamanindaTeslimMi: siparis.ZamanindaTeslimMi,
                        kargoFirmasi: siparis.KargoFirmasi,
                        desi: siparis.Desi,
                        cancellationToken: cancellationToken);

                    giderDagilimi.ToplamMaliyet += kirilim.MaliyetFiyati;
                    giderDagilimi.ToplamKomisyon += kirilim.KomisyonTutari;
                    giderDagilimi.ToplamKargo += kirilim.KargoToplam;
                    giderDagilimi.ToplamPlatformUcreti += kirilim.PlatformUcreti;
                    giderDagilimi.ToplamStopaj += kirilim.StopajTutari;
                    giderDagilimi.ToplamKdvMahsuplasma += kirilim.KdvMahsuplasma;
                    giderDagilimi.ToplamIadeRiski += kirilim.IadeRiski;
                    toplamNetKar += kirilim.NetKar;
                }
                else
                {
                    toplamNetKar += siparis.TahminiNetKar;
                }
            }
        }

        giderDagilimi.ToplamMaliyet = Yuvarla(giderDagilimi.ToplamMaliyet);
        giderDagilimi.ToplamKomisyon = Yuvarla(giderDagilimi.ToplamKomisyon);
        giderDagilimi.ToplamKargo = Yuvarla(giderDagilimi.ToplamKargo);
        giderDagilimi.ToplamPlatformUcreti = Yuvarla(giderDagilimi.ToplamPlatformUcreti);
        giderDagilimi.ToplamStopaj = Yuvarla(giderDagilimi.ToplamStopaj);
        giderDagilimi.ToplamKdvMahsuplasma = Yuvarla(giderDagilimi.ToplamKdvMahsuplasma);
        giderDagilimi.ToplamIadeRiski = Yuvarla(giderDagilimi.ToplamIadeRiski);

        toplamCiro = Yuvarla(toplamCiro);
        toplamNetKar = Yuvarla(toplamNetKar);

        var ortalamaMarj = toplamCiro > 0
            ? Yuvarla((toplamNetKar / toplamCiro) * 100m)
            : 0m;

        return new DashboardOzetDto
        {
            ToplamUrunSayisi = urunler.Count,
            AktifUrunSayisi = urunler.Count(u => u.AktifMi),
            DusukStokluUrunSayisi = urunler.Count(u => u.AktifMi && u.StokAdedi <= dusukStokEsigi),
            ToplamSetSayisi = setler.Count,
            AktifSetSayisi = setler.Count(s => s.AktifMi),
            ToplamSiparisSayisi = siparisler.Count,
            ToplamCiro = toplamCiro,
            ToplamTahminiNetKar = toplamNetKar,
            OrtalamaKarMarjiYuzde = ortalamaMarj,
            BekleyenHakedisTutari = hakedisOzet.BekleyenHakedisTutari,
            VadesiGecmisHakedisTutari = hakedisOzet.VadesiGecmisHakedisTutari,
            MutabikHakedisTutari = hakedisOzet.ToplamGerceklesenHakedis,
            GiderDagilimiKatalogTahminiMi = katalogTahminiKullanildi,
            GiderDagilimi = giderDagilimi,
            EnKarliUrunler = urunOzetleri
                .OrderByDescending(u => u.NetKar)
                .Take(enKarliLimit)
                .ToList(),
            ZararliVeyaDusukMarjliUrunler = urunOzetleri
                .Where(u => u.NetKar <= 0 || u.NetKarMarjiYuzde < 10m || u.KargoOraniYuzde >= 25m)
                .OrderBy(u => u.NetKar)
                .Take(enKarliLimit)
                .ToList()
        };
    }

    public async Task<BildirimOzetDto> BildirimOzetiGetirAsync(CancellationToken cancellationToken = default)
    {
        var bugun = DateTime.Today;

        var stokSifir = await _context.Urunler
            .AsNoTracking()
            .Where(u => u.AktifMi && u.StokAdedi <= 0)
            .OrderBy(u => u.TrendyolSku)
            .Select(u => $"[{u.TrendyolSku}] {u.Baslik} — Stok: 0")
            .ToListAsync(cancellationToken);

        var vadesiGecmis = await _context.SiparisHakedisleri
            .AsNoTracking()
            .Where(s => !s.MutabikMi && s.Durum == SiparisDurumu.TeslimEdildi && s.BeklenenOdemeTarihi < bugun)
            .OrderBy(s => s.BeklenenOdemeTarihi)
            .Select(s => $"{s.TrendyolSiparisNo} — Vade: {s.BeklenenOdemeTarihi:dd.MM.yyyy} ({s.BeklenenHakedisTutari:N2} ₺)")
            .ToListAsync(cancellationToken);

        var zararliKampanyalar = await _context.KampanyaKayitlari
            .AsNoTracking()
            .Where(k => k.AktifMi && k.SimuleNetKar < 0)
            .OrderBy(k => k.SimuleNetKar)
            .Select(k => $"{k.KampanyaAdi} ({k.KampanyaTipi}) — Simüle Kâr: {k.SimuleNetKar:N2} ₺")
            .ToListAsync(cancellationToken);

        return new BildirimOzetDto
        {
            StokSifirUrunler = stokSifir,
            VadesiGecmisSiparisler = vadesiGecmis,
            ZararRiskliKampanyalar = zararliKampanyalar
        };
    }

    private static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
