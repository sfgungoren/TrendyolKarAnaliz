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
    public const decimal VarsayilanGuvenliKomisyonOrani = 18.00m;

    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly char[] KelimeAyiricilar = [' ', ',', '&', '/', '-', '(', ')', '.', '|'];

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

        // 1. Komisyon (Öncelik: Ürün Özel Oranı -> Marka -> Kategori/AltKategori/ÜrünGrubu tam veya kısmi eşleşme -> Güvenli %18 varsayılan)
        var (komisyonOrani, _, varsayilanKullanildi) = await KomisyonOraniDetayliBulAsync(urun, ayar, cancellationToken);
        if (varsayilanKullanildi)
            uyarilar.Add("Kategori tarife tablosunda birebir eşleşmedi, varsayılan %18 komisyon uygulandı.");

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
        var (oran, vade, _) = await KomisyonOraniDetayliBulAsync(urun, ayar, cancellationToken);
        return (oran, vade);
    }

    private async Task<(decimal KomisyonOrani, int OdemeVadeGunu, bool VarsayilanKullanildi)> KomisyonOraniDetayliBulAsync(
        Urun urun,
        SaticiAyarlari ayar,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(urun);
        ArgumentNullException.ThrowIfNull(ayar);

        var tumTarifeler = await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(k => k.AktifMi)
            .ToListAsync(cancellationToken);

        // 1. Öncelik: Ürün üzerinde tanımlı özel/API komisyon oranı
        if (urun.OzelKomisyonOrani.HasValue)
        {
            var eslesen = EnUygunTarifeyiBul(tumTarifeler, urun);
            return (urun.OzelKomisyonOrani.Value, eslesen?.OdemeVadeGunu ?? 28, false);
        }

        // 2. Öncelik: Tam kategori eşleşmesi içinde marka override
        var tamKategoriTarifeleri = tumTarifeler
            .Where(t => MetinEsitMi(t.Kategori, urun.Kategori))
            .ToList();

        if (!string.IsNullOrWhiteSpace(urun.Marka) && tamKategoriTarifeleri.Count > 0)
        {
            var markaSatiri = EnUygunMarkaTarifesiniSec(tamKategoriTarifeleri, urun);
            if (markaSatiri?.MarkaKomisyonOrani is decimal markaOrani && markaOrani > 0)
                return (markaOrani, markaSatiri.OdemeVadeGunu, false);
        }

        // 3. Öncelik: Tam kategori eşleşmesi
        if (tamKategoriTarifeleri.Count > 0)
        {
            var kategoriSatiri = EnUygunKategoriTarifesiniSec(tamKategoriTarifeleri, urun);
            if (kategoriSatiri is not null)
            {
                var oran = EfektifKomisyonOraniHesapla(kategoriSatiri, ayar);
                if (oran > 0)
                    return (oran, kategoriSatiri.OdemeVadeGunu, false);
            }
        }

        // 4. Öncelik: Trendyol API yaprak kategori adları için Kategori / AltKategori / UrunGrubu üzerinde kısmi (Contains) eşleşme
        var kismiTarife = KismiEslesmeIleTarifeBul(tumTarifeler, urun);
        if (kismiTarife is not null)
        {
            if (!string.IsNullOrWhiteSpace(urun.Marka) &&
                !string.IsNullOrWhiteSpace(kismiTarife.MarkaAdi) &&
                MarkaEslesiyorMu(kismiTarife.MarkaAdi!, urun.Marka!.Trim()) &&
                kismiTarife.MarkaKomisyonOrani is decimal kismiMarkaOrani &&
                kismiMarkaOrani > 0)
            {
                return (kismiMarkaOrani, kismiTarife.OdemeVadeGunu, false);
            }

            var oran = EfektifKomisyonOraniHesapla(kismiTarife, ayar);
            if (oran > 0)
                return (oran, kismiTarife.OdemeVadeGunu, false);
        }

        // 5. Güvenli varsayılan: Asla %0 dönmez; varsayılan %18 Trendyol komisyonu uygulanır
        return (VarsayilanGuvenliKomisyonOrani, 28, true);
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

    private static KomisyonTarifesi? EnUygunTarifeyiBul(List<KomisyonTarifesi> tumTarifeler, Urun urun)
    {
        var tam = tumTarifeler.Where(t => MetinEsitMi(t.Kategori, urun.Kategori)).ToList();
        return tam.Count > 0
            ? EnUygunKategoriTarifesiniSec(tam, urun)
            : KismiEslesmeIleTarifeBul(tumTarifeler, urun);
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

        return markaAdaylari
            .OrderByDescending(t => MetinEsitMi(t.AltKategori, urun.AltKategori))
            .ThenByDescending(t => IceriyorMu(t.UrunGrubu, urun.UrunGrubu))
            .FirstOrDefault();
    }

    private static KomisyonTarifesi? EnUygunKategoriTarifesiniSec(
        List<KomisyonTarifesi> kategoriTarifeleri,
        Urun urun)
    {
        if (kategoriTarifeleri.Count == 0)
            return null;

        return kategoriTarifeleri
            .OrderByDescending(t => MetinEsitMi(t.AltKategori, urun.AltKategori))
            .ThenByDescending(t => IceriyorMu(t.UrunGrubu, urun.UrunGrubu))
            .ThenByDescending(t => string.IsNullOrWhiteSpace(t.MarkaAdi))
            .FirstOrDefault();
    }

    /// <summary>
    /// Trendyol API'den gelen yaprak kategori adlarını (ör. "Bebek Uyku Tulumu", "Banyo Havlusu")
    /// KomisyonTarifeleri tablosundaki Kategori, AltKategori ve UrunGrubu sütunlarıyla kısmi/Contains eşleştirir.
    /// </summary>
    private static KomisyonTarifesi? KismiEslesmeIleTarifeBul(List<KomisyonTarifesi> tumTarifeler, Urun urun)
    {
        if (tumTarifeler.Count == 0)
            return null;

        var urunTerimleri = new[] { urun.Kategori, urun.AltKategori, urun.UrunGrubu }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .ToList();

        if (urunTerimleri.Count == 0)
            return null;

        var urunKelimeleri = urunTerimleri
            .SelectMany(KelimelereAyir)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        KomisyonTarifesi? enIyi = null;
        var enIyiSkor = 0;

        foreach (var t in tumTarifeler)
        {
            var skor = 0;

            foreach (var terim in urunTerimleri)
            {
                if (IceriyorMu(t.UrunGrubu, terim) || IceriyorMu(terim, t.UrunGrubu))
                    skor += 10;
                if (IceriyorMu(t.AltKategori, terim) || IceriyorMu(terim, t.AltKategori))
                    skor += 8;
                if (IceriyorMu(t.Kategori, terim) || IceriyorMu(terim, t.Kategori))
                    skor += 6;
            }

            if (skor == 0 && urunKelimeleri.Count > 0)
            {
                foreach (var kelime in urunKelimeleri)
                {
                    if (IceriyorMu(t.UrunGrubu, kelime)) skor += 4;
                    if (IceriyorMu(t.AltKategori, kelime)) skor += 3;
                    if (IceriyorMu(t.Kategori, kelime)) skor += 2;
                }
            }

            if (skor > 0)
            {
                if (!string.IsNullOrWhiteSpace(urun.Marka) &&
                    !string.IsNullOrWhiteSpace(t.MarkaAdi) &&
                    MarkaEslesiyorMu(t.MarkaAdi!, urun.Marka!.Trim()))
                {
                    skor += 5;
                }
                else if (string.IsNullOrWhiteSpace(t.MarkaAdi))
                {
                    skor += 1;
                }

                if (skor > enIyiSkor)
                {
                    enIyiSkor = skor;
                    enIyi = t;
                }
            }
        }

        // En az anlamlı bir kısmi eşleşme varsa dön (tek zayıf tesadüf hariç)
        return enIyiSkor >= 3 ? enIyi : null;
    }

    private static IEnumerable<string> KelimelereAyir(string metin)
    {
        return metin
            .Split(KelimeAyiricilar, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(k => k.Length >= 3 && !k.Equals("ve", StringComparison.OrdinalIgnoreCase) && !k.Equals("ile", StringComparison.OrdinalIgnoreCase));
    }

    private static bool MarkaEslesiyorMu(string markaListesi, string arananMarka)
    {
        var tokens = markaListesi.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            if (MetinEsitMi(token, arananMarka))
                return true;
        }

        return IceriyorMu(markaListesi, arananMarka);
    }

    private static bool MetinEsitMi(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
            return false;

        return TurkishCulture.CompareInfo.Compare(a.Trim(), b.Trim(), CompareOptions.IgnoreCase) == 0;
    }

    private static bool IceriyorMu(string? kaynak, string? aranan)
    {
        if (string.IsNullOrWhiteSpace(kaynak) || string.IsNullOrWhiteSpace(aranan))
            return false;

        var temizAranan = aranan.Trim();
        if (temizAranan.Length < 2)
            return false;

        return TurkishCulture.CompareInfo.IndexOf(kaynak, temizAranan, CompareOptions.IgnoreCase) >= 0;
    }

    private static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
