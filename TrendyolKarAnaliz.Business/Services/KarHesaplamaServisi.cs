using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Trendyol 10 kalemli net kâr ve komisyon hesaplama servis arayüzü.
/// </summary>
public interface IKarHesaplamaServisi
{
    decimal KdvOraniYuzde { get; }
    decimal StopajOraniYuzde { get; }

    Task<KarKirilimiDto> HesaplaAsync(
        int urunId,
        decimal? satisFiyati = null,
        bool zamanindaTeslimMi = true,
        string? kargoFirmasi = null,
        decimal? desi = null,
        decimal reklamGideri = 0m,
        CancellationToken cancellationToken = default);

    Task<KarKirilimiDto> HesaplaAsync(
        Urun urun,
        decimal? satisFiyati = null,
        bool zamanindaTeslimMi = true,
        string? kargoFirmasi = null,
        decimal? desi = null,
        decimal reklamGideri = 0m,
        CancellationToken cancellationToken = default);

    Task<(decimal KomisyonOrani, int OdemeVadeGunu)> KomisyonOraniBulAsync(
        Urun urun,
        SaticiAyarlari ayar,
        CancellationToken cancellationToken = default);

    decimal EfektifKomisyonOraniHesapla(KomisyonTarifesi tarife, SaticiAyarlari ayar);

    Task<SaticiAyarlari> AktifSaticiAyarlariniGetirAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Tüm oranları veritabanından okuyarak 10 kalemli Trendyol net kâr kırılımını hesaplayan motor.
/// </summary>
public class KarHesaplamaServisi : IKarHesaplamaServisi
{
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    private readonly AppDbContext _context;
    private readonly KargoHesaplayiciFabrikasi _kargoFabrikasi;

    public decimal KdvOraniYuzde { get; }
    public decimal StopajOraniYuzde { get; }

    public KarHesaplamaServisi(
        AppDbContext context,
        KargoHesaplayiciFabrikasi? kargoFabrikasi = null,
        decimal kdvOraniYuzde = 20m,
        decimal stopajOraniYuzde = 1m)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _kargoFabrikasi = kargoFabrikasi ?? new KargoHesaplayiciFabrikasi(context);
        KdvOraniYuzde = kdvOraniYuzde;
        StopajOraniYuzde = stopajOraniYuzde;
    }

    public async Task<KarKirilimiDto> HesaplaAsync(
        int urunId,
        decimal? satisFiyati = null,
        bool zamanindaTeslimMi = true,
        string? kargoFirmasi = null,
        decimal? desi = null,
        decimal reklamGideri = 0m,
        CancellationToken cancellationToken = default)
    {
        var urun = await _context.Urunler
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == urunId, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={urunId} olan ürün bulunamadı.");

        return await HesaplaAsync(urun, satisFiyati, zamanindaTeslimMi, kargoFirmasi, desi, reklamGideri, cancellationToken);
    }

    public async Task<KarKirilimiDto> HesaplaAsync(
        Urun urun,
        decimal? satisFiyati = null,
        bool zamanindaTeslimMi = true,
        string? kargoFirmasi = null,
        decimal? desi = null,
        decimal reklamGideri = 0m,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urun);

        var efektifSatisFiyati = satisFiyati ?? urun.SatisFiyati;
        if (efektifSatisFiyati <= 0)
            throw new GecersizFiyatException(efektifSatisFiyati);

        if (reklamGideri < 0)
            throw new GecersizFiyatException(reklamGideri, "Reklam gideri negatif olamaz.");

        var ayar = await AktifSaticiAyarlariniGetirAsync(cancellationToken);
        var uyarilar = new List<string>();

        // 1. Komisyon (öncelik: Ürün Özel Oranı -> Marka -> Lokasyon/Kadın Girişimci/Seviye/Baz)
        var (komisyonOrani, _) = await KomisyonOraniBulAsync(urun, ayar, cancellationToken);
        if (komisyonOrani == 0m && !urun.OzelKomisyonOrani.HasValue)
            uyarilar.Add($"'{urun.Kategori}' kategorisi için komisyon tarifesi bulunamadı; komisyon %0 alındı.");

        var komisyonTutari = Yuvarla(efektifSatisFiyati * (komisyonOrani / 100m));

        // 2. Kargo (Strategy + Factory)
        var efektifKargoFirmasi = string.IsNullOrWhiteSpace(kargoFirmasi)
            ? ayar.VarsayilanKargoFirmasi
            : kargoFirmasi.Trim();
        var efektifDesi = desi ?? urun.Desi;

        var kargoHesaplayici = _kargoFabrikasi.Olustur(efektifKargoFirmasi, efektifDesi, efektifSatisFiyati);
        var (kargoKdvHaric, kargoYontemi) = await kargoHesaplayici.HesaplaAsync(
            efektifKargoFirmasi,
            efektifDesi,
            efektifSatisFiyati,
            zamanindaTeslimMi);

        var kargoKdv = Yuvarla(kargoKdvHaric * (KdvOraniYuzde / 100m));
        var kargoToplam = Yuvarla(kargoKdvHaric + kargoKdv);

        // 3. Platform hizmet bedeli
        var platformUcreti = ayar.PlatformHizmetBedeli;

        // 4. Stopaj (%1, KDV hariç satış fiyatı üzerinden: (Satis / 1.20) * 0.01)
        var kdvHaricSatisFiyati = efektifSatisFiyati / (1m + KdvOraniYuzde / 100m);
        var stopajTutari = Yuvarla(kdvHaricSatisFiyati * (StopajOraniYuzde / 100m));

        // 5. KDV mahsuplaşma farkı
        var kdvMahsuplasma = ayar.KdvMahsuplasmaOrani > 0
            ? Yuvarla(efektifSatisFiyati * (ayar.KdvMahsuplasmaOrani / 100m))
            : 0m;

        // 6. İade riski payı
        var iadeRiski = ayar.IadeRiskiOrani > 0
            ? Yuvarla(efektifSatisFiyati * (ayar.IadeRiskiOrani / 100m))
            : 0m;

        // 7. 10 kalemli Net Kâr hesabı
        var netKar = Yuvarla(
            efektifSatisFiyati
            - urun.MaliyetFiyati
            - komisyonTutari
            - kargoToplam
            - platformUcreti
            - stopajTutari
            - kdvMahsuplasma
            - reklamGideri
            - iadeRiski);

        var netKarMarjiYuzde = Yuvarla((netKar / efektifSatisFiyati) * 100m);

        var kargoOrani = (kargoToplam / efektifSatisFiyati) * 100m;
        if (kargoOrani >= 25m)
            uyarilar.Add($"Kargo maliyeti satış fiyatının %{kargoOrani:N1}'ini oluşturuyor; set/paket oluşturmanız önerilir.");

        if (netKar < 0)
            uyarilar.Add($"Bu fiyatla ürün başına {Math.Abs(netKar):N2} TL zarar edilmektedir.");

        return new KarKirilimiDto
        {
            SatisFiyati = efektifSatisFiyati,
            MaliyetFiyati = urun.MaliyetFiyati,
            KullanilanKomisyonOrani = komisyonOrani,
            KomisyonTutari = komisyonTutari,
            KargoKdvHaric = kargoKdvHaric,
            KargoKdv = kargoKdv,
            KargoToplam = kargoToplam,
            KargoYontemi = kargoYontemi,
            PlatformUcreti = platformUcreti,
            StopajTutari = stopajTutari,
            KdvMahsuplasma = kdvMahsuplasma,
            ReklamGideri = reklamGideri,
            IadeRiski = iadeRiski,
            NetKar = netKar,
            NetKarMarjiYuzde = netKarMarjiYuzde,
            Uyarilar = uyarilar
        };
    }

    public async Task<(decimal KomisyonOrani, int OdemeVadeGunu)> KomisyonOraniBulAsync(
        Urun urun,
        SaticiAyarlari ayar,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urun);
        ArgumentNullException.ThrowIfNull(ayar);

        var kategoriTarifeleri = await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi && k.Kategori == urun.Kategori)
            .ToListAsync(cancellationToken);

        // 1. Öncelik: Ürün üzerinde tanımlı manuel/özel komisyon oranı
        if (urun.OzelKomisyonOrani.HasValue)
        {
            var vade = EnUygunKategoriTarifesiniSec(kategoriTarifeleri, urun)?.OdemeVadeGunu ?? 28;
            return (urun.OzelKomisyonOrani.Value, vade);
        }

        // 2. Öncelik: Marka eşleşmesi (MarkaAdi içerisinde ürün markası geçiyorsa)
        if (!string.IsNullOrWhiteSpace(urun.Marka) && kategoriTarifeleri.Count > 0)
        {
            var markaSatiri = EnUygunMarkaTarifesiniSec(kategoriTarifeleri, urun);
            if (markaSatiri?.MarkaKomisyonOrani is decimal markaOrani)
                return (markaOrani, markaSatiri.OdemeVadeGunu);
        }

        // 3. Öncelik: Kategori / AltKategori / ÜrünGrubu + Satıcı Profili (Lokasyon / Kadın Girişimci / Seviye / Baz)
        var kategoriSatiri = EnUygunKategoriTarifesiniSec(kategoriTarifeleri, urun);
        if (kategoriSatiri is null)
            return (0m, 28);

        var efektifOran = EfektifKomisyonOraniHesapla(kategoriSatiri, ayar);
        return (efektifOran, kategoriSatiri.OdemeVadeGunu);
    }

    /// <summary>
    /// Bir komisyon tarife satırından satıcı ayarlarına göre geçerli komisyon oranını seçer.
    /// Öncelik sırası: Lokasyon Bazlı -> Kadın Girişimci -> Satıcı Seviyesi (5/4/3) -> Baz Komisyon.
    /// </summary>
    public decimal EfektifKomisyonOraniHesapla(KomisyonTarifesi tarife, SaticiAyarlari ayar)
    {
        ArgumentNullException.ThrowIfNull(tarife);
        ArgumentNullException.ThrowIfNull(ayar);

        if (ayar.LokasyonBazliMi && tarife.LokasyonBazliOrani.HasValue)
            return tarife.LokasyonBazliOrani.Value;

        if (ayar.KadinGirisimciMi && tarife.KadinGirisimciOrani.HasValue)
            return tarife.KadinGirisimciOrani.Value;

        var seviyeOrani = ayar.SaticiSeviyesi switch
        {
            SaticiSeviyesi.Seviye5 => tarife.Seviye5Orani,
            SaticiSeviyesi.Seviye4 => tarife.Seviye4Orani,
            SaticiSeviyesi.Seviye3 => tarife.Seviye3Orani,
            _ => null
        };

        return seviyeOrani ?? tarife.BazKomisyonOrani;
    }

    public async Task<SaticiAyarlari> AktifSaticiAyarlariniGetirAsync(CancellationToken cancellationToken = default)
    {
        var ayar = await _context.SaticiAyarlari
            .AsNoTracking()
            .OrderBy(a => a.Id)
            .FirstOrDefaultAsync(a => a.AktifMi, cancellationToken);

        return ayar ?? new SaticiAyarlari
        {
            SirketAdi = "Varsayılan Satıcı",
            SaticiSeviyesi = SaticiSeviyesi.Seviye3,
            VarsayilanKargoFirmasi = "TEX",
            PlatformHizmetBedeli = 10.19m,
            KdvMahsuplasmaOrani = 2.50m,
            IadeRiskiOrani = 3.50m
        };
    }

    private static KomisyonTarifesi? EnUygunMarkaTarifesiniSec(
        List<KomisyonTarifesi> kategoriTarifeleri,
        Urun urun)
    {
        var arananMarka = urun.Marka!.Trim();

        var markaAdaylari = kategoriTarifeleri
            .Where(t => !string.IsNullOrWhiteSpace(t.MarkaAdi) && MarkaEslesiyorMu(t.MarkaAdi!, arananMarka))
            .ToList();

        if (markaAdaylari.Count == 0)
            return null;

        // Alt kategori ve ürün grubu eşleşmesine göre en spesifik satırı seç
        return markaAdaylari
            .OrderByDescending(t => AltKategoriEslesiyorMu(t.AltKategori, urun.AltKategori))
            .ThenByDescending(t => UrunGrubuEslesiyorMu(t.UrunGrubu, urun.UrunGrubu))
            .FirstOrDefault();
    }

    private static KomisyonTarifesi? EnUygunKategoriTarifesiniSec(
        List<KomisyonTarifesi> kategoriTarifeleri,
        Urun urun)
    {
        if (kategoriTarifeleri.Count == 0)
            return null;

        // Önce alt kategori + ürün grubu + markasız satır, yoksa aynı kategori/alt kategorideki genel baz satır
        return kategoriTarifeleri
            .OrderByDescending(t => AltKategoriEslesiyorMu(t.AltKategori, urun.AltKategori))
            .ThenByDescending(t => UrunGrubuEslesiyorMu(t.UrunGrubu, urun.UrunGrubu))
            .ThenByDescending(t => string.IsNullOrWhiteSpace(t.MarkaAdi))
            .FirstOrDefault();
    }

    private static bool MarkaEslesiyorMu(string markaListesi, string arananMarka)
    {
        var tokens = markaListesi.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            if (string.Equals(token, arananMarka, StringComparison.OrdinalIgnoreCase) ||
                TurkishCulture.CompareInfo.Compare(token, arananMarka, CompareOptions.IgnoreCase) == 0)
            {
                return true;
            }
        }

        return TurkishCulture.CompareInfo.IndexOf(markaListesi, arananMarka, CompareOptions.IgnoreCase) >= 0;
    }

    private static bool AltKategoriEslesiyorMu(string? tarifeAltKategori, string? urunAltKategori)
    {
        if (string.IsNullOrWhiteSpace(tarifeAltKategori) || string.IsNullOrWhiteSpace(urunAltKategori))
            return false;

        return TurkishCulture.CompareInfo.Compare(
            tarifeAltKategori.Trim(),
            urunAltKategori.Trim(),
            CompareOptions.IgnoreCase) == 0;
    }

    private static bool UrunGrubuEslesiyorMu(string? tarifeUrunGrubu, string? urunGrubu)
    {
        if (string.IsNullOrWhiteSpace(tarifeUrunGrubu) || string.IsNullOrWhiteSpace(urunGrubu))
            return false;

        return TurkishCulture.CompareInfo.IndexOf(
            tarifeUrunGrubu,
            urunGrubu.Trim(),
            CompareOptions.IgnoreCase) >= 0;
    }

    private static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
