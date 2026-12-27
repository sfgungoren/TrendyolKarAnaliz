using System.Globalization;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Seed;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Trendyol;

/// <summary>
/// Trendyol API verilerini yerel SQLite veritabanıyla senkronize eden, hakediş doğrulaması yapan
/// ve tedarikçi XML stok/maliyet güncellemesi yürüten servis arayüzü.
/// </summary>
public interface ITrendyolEntegrasyonServisi
{
    Task<(bool Basarili, string Mesaj)> BaglantiTestEtAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken = default);

    Task<TrendyolSenkronSonucDto> VerileriSenkronizeEtAsync(
        DateTime baslangic,
        DateTime bitis,
        IProgress<(int Yuzde, string Mesaj)>? progress = null,
        CancellationToken cancellationToken = default);

    Task<HakedisDogrulamaOzetDto> HakedisDogrulamaRaporuGetirAsync(CancellationToken cancellationToken = default);

    Task<int> GercekKomisyonOranlariniUygulaAsync(
        IEnumerable<KomisyonUyusmazlikDto> uyusmazliklar,
        CancellationToken cancellationToken = default);

    Task<XmlSenkronSonucDto> XmlSenkronizeEtAsync(
        string xmlUrl,
        CancellationToken cancellationToken = default);

    Task DemoVerilerineSifirlaAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Trendyol Partner API senkronizasyonu, hakediş sapma doğrulaması ve XML stok/maliyet motoru.
/// </summary>
public class TrendyolEntegrasyonServisi : ITrendyolEntegrasyonServisi
{
    private static readonly HttpClient SharedXmlHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(45)
    };

    private readonly AppDbContext _context;
    private readonly ITrendyolApiServisi _apiServisi;
    private readonly IKarHesaplamaServisi _karServisi;
    private readonly ISetServisi _setServisi;
    private readonly HttpClient _xmlHttpClient;

    public TrendyolEntegrasyonServisi(
        AppDbContext context,
        ITrendyolApiServisi apiServisi,
        IKarHesaplamaServisi karServisi,
        ISetServisi setServisi,
        HttpClient? xmlHttpClient = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _apiServisi = apiServisi ?? throw new ArgumentNullException(nameof(apiServisi));
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
        _setServisi = setServisi ?? throw new ArgumentNullException(nameof(setServisi));
        _xmlHttpClient = xmlHttpClient ?? SharedXmlHttpClient;
    }

    public Task<(bool Basarili, string Mesaj)> BaglantiTestEtAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken = default)
    {
        return _apiServisi.BaglantiTestEtAsync(supplierId, apiKey, apiSecret, cancellationToken);
    }

    public async Task<TrendyolSenkronSonucDto> VerileriSenkronizeEtAsync(
        DateTime baslangic,
        DateTime bitis,
        IProgress<(int Yuzde, string Mesaj)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var cfg = YerelYapilandirmaServisi.Yukle();
        if (!YerelYapilandirmaServisi.TrendyolKimlikBilgileriTamMi(cfg))
        {
            throw new TrendyolApiException(
                "Trendyol API bilgileri (Supplier ID, API Key, API Secret) kayıtlı değil. Lütfen bilgileri girip kaydedin.");
        }

        var sonuc = new TrendyolSenkronSonucDto();
        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);

        // 1. Ürünleri Çek ve Upsert Et
        progress?.Report((10, "Trendyol hesabından ürünler çekiliyor..."));
        var apiUrunleri = await _apiServisi.UrunleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            new Progress<string>(m => progress?.Report((20, m))),
            cancellationToken);

        var mevcutUrunler = await _context.Urunler
            .ToDictionaryAsync(u => u.TrendyolSku, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var gercekKomisyonHaritasi = new Dictionary<int, decimal>();

        foreach (var dto in apiUrunleri)
        {
            if (mevcutUrunler.TryGetValue(dto.Sku, out var mevcut))
            {
                mevcut.Baslik = dto.Baslik;
                mevcut.Kategori = dto.Kategori;
                mevcut.Marka = dto.Marka;
                mevcut.SatisFiyati = dto.SatisFiyati;
                mevcut.StokAdedi = dto.StokAdedi;
                mevcut.Desi = dto.Desi;
                mevcut.AktifMi = dto.AktifMi;
                sonuc.UrunGuncellenen++;

                if (dto.KomisyonOrani is > 0m and <= 100m)
                    gercekKomisyonHaritasi[mevcut.Id] = dto.KomisyonOrani.Value;
            }
            else
            {
                var yeni = new Urun
                {
                    TrendyolSku = dto.Sku,
                    Baslik = dto.Baslik,
                    Kategori = dto.Kategori,
                    Marka = dto.Marka,
                    MaliyetFiyati = Math.Round(dto.SatisFiyati * 0.50m, 2, MidpointRounding.AwayFromZero),
                    SatisFiyati = dto.SatisFiyati,
                    StokAdedi = dto.StokAdedi,
                    Desi = dto.Desi,
                    OzelKomisyonOrani = dto.KomisyonOrani is > 0m and <= 100m ? dto.KomisyonOrani : null,
                    AktifMi = dto.AktifMi
                };
                await _context.Urunler.AddAsync(yeni, cancellationToken);
                mevcutUrunler[dto.Sku] = yeni;
                sonuc.UrunEklenen++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Stok 0 olan ürünlerin bağlı setlerini pasife çek
        foreach (var u in mevcutUrunler.Values.Where(x => x.StokAdedi == 0 && x.Id > 0))
            await _setServisi.StokKontrolVeSetPasifleAsync(u.Id, cancellationToken);

        // 2. Siparişleri Çek ve Tahmini Kâr/Hakediş Hesapla
        progress?.Report((45, "Trendyol siparişleri çekiliyor..."));
        var apiSiparisleri = await _apiServisi.SiparisleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            baslangic,
            bitis,
            new Progress<string>(m => progress?.Report((55, m))),
            cancellationToken);

        var mevcutSiparisler = await _context.SiparisHakedisleri
            .ToDictionaryAsync(s => s.TrendyolSiparisNo, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var dto in apiSiparisleri)
        {
            if (!mevcutUrunler.TryGetValue(dto.UrunSku, out var urun))
            {
                urun = new Urun
                {
                    TrendyolSku = dto.UrunSku,
                    Baslik = dto.UrunBaslik,
                    Kategori = "Genel",
                    MaliyetFiyati = Math.Round(dto.SatisFiyati * 0.50m, 2, MidpointRounding.AwayFromZero),
                    SatisFiyati = dto.SatisFiyati,
                    StokAdedi = 0,
                    Desi = dto.Desi
                };
                await _context.Urunler.AddAsync(urun, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                mevcutUrunler[dto.UrunSku] = urun;
                sonuc.UrunEklenen++;
            }

            var kirilim = await _karServisi.HesaplaAsync(
                urun,
                satisFiyati: dto.SatisFiyati,
                zamanindaTeslimMi: dto.ZamanindaTeslimMi,
                kargoFirmasi: dto.KargoFirmasi,
                desi: dto.Desi,
                cancellationToken: cancellationToken);

            var (_, vadeGunu) = await _karServisi.KomisyonOraniBulAsync(urun, ayar, cancellationToken);
            var beklenenOdeme = dto.SiparisTarihi.Date.AddDays(vadeGunu);
            var beklenenHakedis = dto.Durum switch
            {
                SiparisDurumu.Iptal => 0m,
                SiparisDurumu.IadeEdildi => -kirilim.KargoToplam,
                _ => Math.Round(dto.SatisFiyati - kirilim.KomisyonTutari - kirilim.KargoToplam - kirilim.PlatformUcreti, 2)
            };
            var tahminiKar = dto.Durum switch
            {
                SiparisDurumu.Iptal => 0m,
                SiparisDurumu.IadeEdildi => -Math.Round(kirilim.KargoToplam * 1.5m, 2),
                _ => kirilim.NetKar
            };

            if (mevcutSiparisler.TryGetValue(dto.SiparisNo, out var siparis))
            {
                siparis.Durum = dto.Durum;
                siparis.SatisFiyati = dto.SatisFiyati;
                siparis.ZamanindaTeslimMi = dto.ZamanindaTeslimMi;
                siparis.KargoFirmasi = dto.KargoFirmasi;
                siparis.Desi = dto.Desi;
                siparis.TahminiNetKar = tahminiKar;
                siparis.BeklenenHakedisTutari = beklenenHakedis;
                siparis.BeklenenOdemeTarihi = beklenenOdeme;
                sonuc.SiparisGuncellenen++;
            }
            else
            {
                var yeniSiparis = new SiparisHakedis
                {
                    TrendyolSiparisNo = dto.SiparisNo,
                    UrunId = urun.Id,
                    SatisFiyati = dto.SatisFiyati,
                    SiparisTarihi = dto.SiparisTarihi,
                    Durum = dto.Durum,
                    ZamanindaTeslimMi = dto.ZamanindaTeslimMi,
                    KargoFirmasi = dto.KargoFirmasi,
                    Desi = dto.Desi,
                    TahminiNetKar = tahminiKar,
                    BeklenenOdemeTarihi = beklenenOdeme,
                    BeklenenHakedisTutari = beklenenHakedis
                };
                await _context.SiparisHakedisleri.AddAsync(yeniSiparis, cancellationToken);
                mevcutSiparisler[dto.SiparisNo] = yeniSiparis;
                sonuc.SiparisEklenen++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        // 3. Hakediş (Settlements) Çek, Mutabakat Eşleştir ve Komisyon Uyuşmazlığı Tespit Et
        progress?.Report((75, "Trendyol cari hesap hakediş hareketleri çekiliyor..."));
        var hareketler = await _apiServisi.HakedisleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            baslangic,
            bitis,
            new Progress<string>(m => progress?.Report((85, m))),
            cancellationToken);

        var siparisBazliHakedis = hareketler
            .GroupBy(h => h.SiparisNo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var grup in siparisBazliHakedis)
        {
            var gercekNet = Math.Round(grup.Sum(h => h.NetTutar), 2);
            var odemeTarihi = grup.Max(h => h.OdemeTarihi) ?? grup.Max(h => h.IslemTarihi);
            var gercekKomisyon = grup
                .Where(h => h.KomisyonOrani is > 0m and <= 100m)
                .Select(h => h.KomisyonOrani!.Value)
                .FirstOrDefault();

            var eslesenSiparisler = mevcutSiparisler.Values
                .Where(s => string.Equals(s.TrendyolSiparisNo, grup.Key, StringComparison.OrdinalIgnoreCase) ||
                            s.TrendyolSiparisNo.StartsWith(grup.Key + "-", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (eslesenSiparisler.Count == 0)
                continue;

            var ilkSiparis = eslesenSiparisler[0];
            ilkSiparis.GerceklesenHakedisTutari = gercekNet;
            ilkSiparis.OdemeTarihi = odemeTarihi;
            ilkSiparis.MutabikMi = true;
            sonuc.MutabikEslesen++;

            if (gercekKomisyon > 0m)
                gercekKomisyonHaritasi[ilkSiparis.UrunId] = gercekKomisyon;
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Komisyon uyuşmazlıklarını tespit et
        foreach (var (urunId, gercekOran) in gercekKomisyonHaritasi)
        {
            var urun = mevcutUrunler.Values.FirstOrDefault(u => u.Id == urunId);
            if (urun is null) continue;

            var (sistemOran, _) = await _karServisi.KomisyonOraniBulAsync(urun, ayar, cancellationToken);
            if (Math.Abs(sistemOran - gercekOran) >= 0.25m)
            {
                sonuc.KomisyonUyusmazliklari.Add(new KomisyonUyusmazlikDto
                {
                    UrunId = urun.Id,
                    TrendyolSku = urun.TrendyolSku,
                    UrunBaslik = urun.Baslik,
                    SistemKomisyonOrani = sistemOran,
                    GercekTrendyolKomisyonOrani = gercekOran
                });
            }
        }

        YerelYapilandirmaServisi.Guncelle(c => c.CanliApiModu = true);

        sonuc.Mesajlar.Add(
            $"Senkronizasyon tamamlandı: {sonuc.UrunEklenen} yeni / {sonuc.UrunGuncellenen} güncel ürün, " +
            $"{sonuc.SiparisEklenen} yeni / {sonuc.SiparisGuncellenen} güncel sipariş, " +
            $"{sonuc.MutabikEslesen} hakediş eşleştirildi.");
        progress?.Report((100, "Trendyol senkronizasyonu tamamlandı!"));

        return sonuc;
    }

    public async Task<HakedisDogrulamaOzetDto> HakedisDogrulamaRaporuGetirAsync(
        CancellationToken cancellationToken = default)
    {
        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);
        var siparisler = await _context.SiparisHakedisleri
            .AsNoTracking()
            .Include(s => s.Urun)
            .OrderByDescending(s => s.SiparisTarihi)
            .ToListAsync(cancellationToken);

        var mutabiklar = siparisler
            .Where(s => s.MutabikMi && s.GerceklesenHakedisTutari.HasValue)
            .ToList();

        var satirlar = new List<HakedisDogrulamaSatirDto>(mutabiklar.Count);
        foreach (var s in mutabiklar)
        {
            var gercek = s.GerceklesenHakedisTutari!.Value;
            var sapma = Math.Round(gercek - s.BeklenenHakedisTutari, 2);
            var sapmaYuzde = s.BeklenenHakedisTutari != 0m
                ? Math.Round((sapma / Math.Abs(s.BeklenenHakedisTutari)) * 100m, 2)
                : 0m;

            satirlar.Add(new HakedisDogrulamaSatirDto
            {
                SiparisId = s.Id,
                TrendyolSiparisNo = s.TrendyolSiparisNo,
                UrunSku = s.Urun?.TrendyolSku ?? "-",
                UrunBaslik = s.Urun?.Baslik ?? $"Ürün #{s.UrunId}",
                SiparisTarihi = s.SiparisTarihi,
                Durum = s.Durum,
                SatisFiyati = s.SatisFiyati,
                BeklenenHakedis = s.BeklenenHakedisTutari,
                GerceklesenHakedis = gercek,
                SapmaTutari = sapma,
                SapmaYuzde = sapmaYuzde,
                OdemeTarihi = s.OdemeTarihi
            });
        }

        var iadeZarari = Math.Round(
            siparisler
                .Where(s => s.Durum == SiparisDurumu.IadeEdildi)
                .Sum(s => Math.Abs(s.TahminiNetKar)),
            2);

        // Sapması belirgin olan ürünlerde tahmini komisyon uyuşmazlığı analizi
        var uyusmazliklar = new List<KomisyonUyusmazlikDto>();
        foreach (var grup in mutabiklar.Where(s => s.Urun is not null && s.SatisFiyati > 0).GroupBy(s => s.UrunId))
        {
            var ornek = grup.First();
            var urun = ornek.Urun!;
            var (sistemOran, _) = await _karServisi.KomisyonOraniBulAsync(urun, ayar, cancellationToken);
            var ortalamaSapma = grup.Average(s => s.GerceklesenHakedisTutari!.Value - s.BeklenenHakedisTutari);

            if (Math.Abs(ortalamaSapma) >= 1.00m)
            {
                var imaEdilenOran = Math.Clamp(
                    Math.Round(sistemOran - (ortalamaSapma / ornek.SatisFiyati) * 100m, 2),
                    0m,
                    100m);

                if (Math.Abs(imaEdilenOran - sistemOran) >= 0.25m)
                {
                    uyusmazliklar.Add(new KomisyonUyusmazlikDto
                    {
                        UrunId = urun.Id,
                        TrendyolSku = urun.TrendyolSku,
                        UrunBaslik = urun.Baslik,
                        SistemKomisyonOrani = sistemOran,
                        GercekTrendyolKomisyonOrani = imaEdilenOran
                    });
                }
            }
        }

        var ortSapmaYuzde = satirlar.Count > 0
            ? Math.Round(satirlar.Average(x => Math.Abs(x.SapmaYuzde)), 2)
            : 0m;

        return new HakedisDogrulamaOzetDto
        {
            KarsilastirilanSiparisSayisi = satirlar.Count,
            OrtalamaSapmaYuzde = ortSapmaYuzde,
            ToplamSapmaTutari = Math.Round(satirlar.Sum(x => x.SapmaTutari), 2),
            IadeZarariTutari = iadeZarari,
            KomisyonUyusmazlikSayisi = uyusmazliklar.Count,
            Satirlar = satirlar,
            KomisyonUyusmazliklari = uyusmazliklar
        };
    }

    public async Task<int> GercekKomisyonOranlariniUygulaAsync(
        IEnumerable<KomisyonUyusmazlikDto> uyusmazliklar,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uyusmazliklar);
        var liste = uyusmazliklar.ToList();
        if (liste.Count == 0)
            return 0;

        var idListesi = liste.Select(x => x.UrunId).Distinct().ToList();
        var urunler = await _context.Urunler
            .Where(u => idListesi.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var guncellenen = 0;
        foreach (var item in liste)
        {
            if (urunler.TryGetValue(item.UrunId, out var urun))
            {
                urun.OzelKomisyonOrani = item.GercekTrendyolKomisyonOrani;
                guncellenen++;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return guncellenen;
    }

    /// <summary>
    /// Tedarikçi XML akışından (HTTP URL veya yerel XML dosyası) stok ve maliyet fiyatlarını günceller;
    /// stoğu 0'a düşen ürünlere bağlı aktif setleri otomatik pasife çeker.
    /// </summary>
    public async Task<XmlSenkronSonucDto> XmlSenkronizeEtAsync(
        string xmlUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(xmlUrl))
            throw new ArgumentException("Tedarikçi XML URL veya dosya yolu boş olamaz.", nameof(xmlUrl));

        var kaynak = xmlUrl.Trim();
        string xmlMetin;

        if (Uri.TryCreate(kaynak, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            try
            {
                xmlMetin = await _xmlHttpClient.GetStringAsync(uri, cancellationToken);
            }
            catch (Exception ex)
            {
                throw new TrendyolApiException($"Tedarikçi XML URL indirilemedi: {ex.Message}", ex);
            }
        }
        else if (File.Exists(kaynak))
        {
            xmlMetin = await File.ReadAllTextAsync(kaynak, cancellationToken);
        }
        else
        {
            throw new FileNotFoundException($"Geçerli bir XML URL veya yerel dosya bulunamadı: '{kaynak}'.");
        }

        XDocument doc;
        try
        {
            doc = XDocument.Parse(xmlMetin);
        }
        catch (Exception ex)
        {
            throw new TrendyolApiException($"XML dosyası geçerli formatta değil: {ex.Message}", ex);
        }

        var urunElementleri = doc.Descendants()
            .Where(e => e.Name.LocalName.Equals("Product", StringComparison.OrdinalIgnoreCase) ||
                        e.Name.LocalName.Equals("Urun", StringComparison.OrdinalIgnoreCase) ||
                        e.Name.LocalName.Equals("Item", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var sonuc = new XmlSenkronSonucDto { OkunanKayitSayisi = urunElementleri.Count };
        var mevcutUrunler = await _context.Urunler
            .ToDictionaryAsync(u => u.TrendyolSku, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var sifirlananUrunIdleri = new List<int>();

        foreach (var el in urunElementleri)
        {
            var sku = XmlElemanDegeri(el, "SKU", "StockCode", "TrendyolSku", "Barcode", "Kod", "UrunKodu");
            if (string.IsNullOrWhiteSpace(sku) || !mevcutUrunler.TryGetValue(sku.Trim(), out var urun))
                continue;

            var degisti = false;

            var stokStr = XmlElemanDegeri(el, "Stock", "Quantity", "Stok", "StokAdedi", "Adet");
            if (int.TryParse(stokStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var yeniStok) && yeniStok >= 0)
            {
                if (urun.StokAdedi != yeniStok)
                {
                    urun.StokAdedi = yeniStok;
                    degisti = true;
                }

                if (yeniStok == 0)
                {
                    sonuc.StokSifirlananUrunSayisi++;
                    sifirlananUrunIdleri.Add(urun.Id);
                }
            }

            var maliyetStr = XmlElemanDegeri(el, "Cost", "CostPrice", "Maliyet", "AlisFiyati", "Price", "Fiyat");
            if (XmlDecimalCoz(maliyetStr, out var yeniMaliyet) && yeniMaliyet >= 0)
            {
                if (urun.MaliyetFiyati != yeniMaliyet)
                {
                    urun.MaliyetFiyati = yeniMaliyet;
                    degisti = true;
                }
            }

            if (degisti)
                sonuc.GuncellenenUrunSayisi++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var urunId in sifirlananUrunIdleri.Distinct())
        {
            sonuc.PasifeCekilenSetSayisi += await _setServisi.StokKontrolVeSetPasifleAsync(urunId, cancellationToken);
        }

        sonuc.Mesajlar.Add(
            $"XML işlendi: {sonuc.OkunanKayitSayisi} kayıt okundu, {sonuc.GuncellenenUrunSayisi} ürün güncellendi, " +
            $"{sonuc.StokSifirlananUrunSayisi} ürünün stoğu 0 oldu ({sonuc.PasifeCekilenSetSayisi} bağlı set pasife çekildi).");

        return sonuc;
    }

    /// <summary>
    /// Canlı API verilerini temizleyip sunum/test için 15 örnek ürün ve 25 örnek sipariş/hakediş demo verisine döner.
    /// </summary>
    public async Task DemoVerilerineSifirlaAsync(CancellationToken cancellationToken = default)
    {
        _context.KampanyaKayitlari.RemoveRange(await _context.KampanyaKayitlari.ToListAsync(cancellationToken));
        _context.SetUrunleri.RemoveRange(await _context.SetUrunleri.ToListAsync(cancellationToken));
        _context.UrunSetleri.RemoveRange(await _context.UrunSetleri.ToListAsync(cancellationToken));
        _context.SiparisHakedisleri.RemoveRange(await _context.SiparisHakedisleri.ToListAsync(cancellationToken));
        _context.Urunler.RemoveRange(await _context.Urunler.ToListAsync(cancellationToken));
        await _context.SaveChangesAsync(cancellationToken);

        await DataSeeder.SeedAsync(_context, cancellationToken: cancellationToken);
        YerelYapilandirmaServisi.Guncelle(c => c.CanliApiModu = false);
    }

    private static string? XmlElemanDegeri(XElement parent, params string[] adayAdlar)
    {
        foreach (var ad in adayAdlar)
        {
            var child = parent.Elements().FirstOrDefault(x =>
                x.Name.LocalName.Equals(ad, StringComparison.OrdinalIgnoreCase));
            if (child is not null && !string.IsNullOrWhiteSpace(child.Value))
                return child.Value.Trim();

            var attr = parent.Attributes().FirstOrDefault(x =>
                x.Name.LocalName.Equals(ad, StringComparison.OrdinalIgnoreCase));
            if (attr is not null && !string.IsNullOrWhiteSpace(attr.Value))
                return attr.Value.Trim();
        }

        return null;
    }

    private static bool XmlDecimalCoz(string? raw, out decimal deger)
    {
        deger = 0m;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var normalized = raw.Trim().Replace("₺", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out deger))
            return true;

        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"), out deger);
    }
}
