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

    Task<TrendyolSenkronSonucDto> VerileriSenkronizeEtAsync(
        DateTime baslangic,
        DateTime bitis,
        bool sadeceStokluUrunler,
        IProgress<(int Yuzde, string Mesaj)>? progress = null,
        CancellationToken cancellationToken = default);

    Task<HakedisDogrulamaOzetDto> HakedisDogrulamaRaporuGetirAsync(CancellationToken cancellationToken = default);

    Task<int> GercekKomisyonOranlariniUygulaAsync(
        IEnumerable<KomisyonUyusmazlikDto> uyusmazliklar,
        CancellationToken cancellationToken = default);

    Task<XmlSenkronSonucDto> XmlSenkronizeEtAsync(
        string xmlUrl,
        CancellationToken cancellationToken = default);

    Task<string> MevcutUrunlereMagazaVerisiUretAsync(CancellationToken cancellationToken = default);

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
    private readonly Func<YerelYapilandirmaDto> _yapilandirmaOkuyucu;
    private readonly Action<bool> _canliModKaydedici;

    public TrendyolEntegrasyonServisi(
        AppDbContext context,
        ITrendyolApiServisi apiServisi,
        IKarHesaplamaServisi karServisi,
        ISetServisi setServisi,
        HttpClient? xmlHttpClient = null,
        Func<YerelYapilandirmaDto>? yapilandirmaOkuyucu = null,
        Action<bool>? canliModKaydedici = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _apiServisi = apiServisi ?? throw new ArgumentNullException(nameof(apiServisi));
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
        _setServisi = setServisi ?? throw new ArgumentNullException(nameof(setServisi));
        _xmlHttpClient = xmlHttpClient ?? SharedXmlHttpClient;
        _yapilandirmaOkuyucu = yapilandirmaOkuyucu ?? YerelYapilandirmaServisi.Yukle;
        _canliModKaydedici = canliModKaydedici ?? (canli => YerelYapilandirmaServisi.Guncelle(c => c.CanliApiModu = canli));
    }

    public Task<(bool Basarili, string Mesaj)> BaglantiTestEtAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken = default)
    {
        return _apiServisi.BaglantiTestEtAsync(supplierId, apiKey, apiSecret, cancellationToken);
    }

    private sealed class AnlikIlerleme(Action<string> bildir) : IProgress<string>
    {
        public void Report(string value) => bildir(value);
    }

    public Task<TrendyolSenkronSonucDto> VerileriSenkronizeEtAsync(
        DateTime baslangic,
        DateTime bitis,
        IProgress<(int Yuzde, string Mesaj)>? progress = null,
        CancellationToken cancellationToken = default) =>
        VerileriSenkronizeEtAsync(baslangic, bitis, sadeceStokluUrunler: false, progress, cancellationToken);

    public async Task<TrendyolSenkronSonucDto> VerileriSenkronizeEtAsync(
        DateTime baslangic,
        DateTime bitis,
        bool sadeceStokluUrunler,
        IProgress<(int Yuzde, string Mesaj)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var cfg = _yapilandirmaOkuyucu();
        if (!YerelYapilandirmaServisi.TrendyolKimlikBilgileriTamMi(cfg))
        {
            throw new TrendyolApiException(
                "Trendyol API bilgileri (Supplier ID, API Key, API Secret) kayıtlı değil. Lütfen bilgileri girip kaydedin.");
        }

        var sonuc = new TrendyolSenkronSonucDto();
        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);

        // --- AŞAMA 1: ÖNCE TÜM TRENDYOL API VERİLERİNİ ÇEK (Hata olursa mevcut veritabanına dokunulmaz!) ---
        // Not: İç içe Progress<T> yerine senkron AnlikIlerleme kullanılır; böylece günlük satırları kronolojik sırada ve gerçek zamanında akar.
        progress?.Report((5, "Trendyol hesabından onaylı ürünler (Product v2) çekiliyor..."));
        var apiUrunleri = await _apiServisi.UrunleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            new AnlikIlerleme(m => progress?.Report((20, m))),
            cancellationToken);

        var toplamApiUrun = apiUrunleri.Count;
        var stoksuzApiUrun = apiUrunleri.Count(u => u.StokAdedi <= 0);
        if (sadeceStokluUrunler)
        {
            apiUrunleri = apiUrunleri.Where(u => u.StokAdedi > 0).ToList();
            progress?.Report((25, $"Yalnızca stoklu ürün filtresi uygulandı: {apiUrunleri.Count} stoklu ürün seçildi ({stoksuzApiUrun} stok=0 onaylı ürün atlandı)."));
        }

        progress?.Report((35, "Trendyol siparişleri çekiliyor..."));
        var apiSiparisleri = await _apiServisi.SiparisleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            baslangic,
            bitis,
            new AnlikIlerleme(m => progress?.Report((50, m))),
            cancellationToken);

        progress?.Report((65, "Trendyol cari hesap hakediş (Sale & Return) hareketleri çekiliyor..."));
        var hareketler = await _apiServisi.HakedisleriCekAsync(
            cfg.TrendyolSupplierId!,
            cfg.TrendyolApiKey!,
            cfg.TrendyolApiSecret!,
            baslangic,
            bitis,
            new AnlikIlerleme(m => progress?.Report((78, m))),
            cancellationToken);

        // --- AŞAMA 2: TÜM API ÇEKİMLERİ BAŞARILI — DEMO/ESKİ VERİLERİ TEMİZLE VE YALNIZCA CANLI VERİLERİ KAYDET ---
        // Not: KomisyonTarifeleri, KargoTarifeleri, KargoBaremTarifeleri ve SaticiAyarlari tablolarına KESİNLİKLE dokunulmaz.
        progress?.Report((84, "Eski/demo ürün ve sipariş kayıtları temizleniyor (tarifeler ve ayarlar korunuyor)..."));

        // Eğer kullanıcı zaten canlı moddaysa daha önce girdiği gerçek maliyet fiyatlarını SKU bazında koru
        var oncekiCanliMaliyetler = cfg.CanliApiModu
            ? await _context.Urunler
                .AsNoTracking()
                .ToDictionaryAsync(u => u.TrendyolSku, u => u.MaliyetFiyati, StringComparer.OrdinalIgnoreCase, cancellationToken)
            : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        // Product v2 yanıtında desi bulunmadığından kayıtlı desi değerlerini SKU bazında koru
        var oncekiCanliDesiler = cfg.CanliApiModu
            ? await _context.Urunler
                .AsNoTracking()
                .ToDictionaryAsync(u => u.TrendyolSku, u => u.Desi, StringComparer.OrdinalIgnoreCase, cancellationToken)
            : new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        // FK sırasına göre temizlik: KampanyaKayitlari -> SetUrunleri -> UrunSetleri -> SiparisHakedisleri -> Urunler
        _context.KampanyaKayitlari.RemoveRange(await _context.KampanyaKayitlari.ToListAsync(cancellationToken));
        _context.SetUrunleri.RemoveRange(await _context.SetUrunleri.ToListAsync(cancellationToken));
        _context.UrunSetleri.RemoveRange(await _context.UrunSetleri.ToListAsync(cancellationToken));
        _context.SiparisHakedisleri.RemoveRange(await _context.SiparisHakedisleri.ToListAsync(cancellationToken));
        _context.Urunler.RemoveRange(await _context.Urunler.ToListAsync(cancellationToken));
        await _context.SaveChangesAsync(cancellationToken);

        progress?.Report((88, "Gerçek Trendyol ürünleri kaydediliyor..."));
        var yeniUrunler = new Dictionary<string, Urun>(StringComparer.OrdinalIgnoreCase);
        var gercekKomisyonHaritasi = new Dictionary<int, decimal>();
        var skuKomisyonAdaylari = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var dto in apiUrunleri)
        {
            if (yeniUrunler.ContainsKey(dto.Sku))
                continue;

            var maliyet = oncekiCanliMaliyetler.TryGetValue(dto.Sku, out var kayitliMaliyet)
                ? kayitliMaliyet
                : Math.Round(dto.SatisFiyati * 0.50m, 2, MidpointRounding.AwayFromZero);

            var yeni = new Urun
            {
                TrendyolSku = dto.Sku,
                Baslik = dto.Baslik,
                Kategori = dto.Kategori,
                Marka = dto.Marka,
                MaliyetFiyati = maliyet,
                SatisFiyati = dto.SatisFiyati,
                StokAdedi = dto.StokAdedi,
                Desi = oncekiCanliDesiler.TryGetValue(dto.Sku, out var kayitliDesi) ? kayitliDesi : 1m,
                OzelKomisyonOrani = dto.KomisyonOrani is > 0m and <= 100m ? dto.KomisyonOrani : null,
                AktifMi = dto.AktifMi
            };

            await _context.Urunler.AddAsync(yeni, cancellationToken);
            yeniUrunler[dto.Sku] = yeni;
            sonuc.UrunEklenen++;

            if (dto.KomisyonOrani is > 0m and <= 100m)
                skuKomisyonAdaylari[dto.Sku] = dto.KomisyonOrani.Value;
        }

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var (sku, oran) in skuKomisyonAdaylari)
        {
            if (yeniUrunler.TryGetValue(sku, out var u))
                gercekKomisyonHaritasi[u.Id] = oran;
        }

        progress?.Report((92, "Gerçek Trendyol siparişleri ve tahmini kârlar kaydediliyor..."));
        var yeniSiparisler = new Dictionary<string, SiparisHakedis>(StringComparer.OrdinalIgnoreCase);

        foreach (var dto in apiSiparisleri)
        {
            if (yeniSiparisler.ContainsKey(dto.SiparisNo))
                continue;

            if (!yeniUrunler.TryGetValue(dto.UrunSku, out var urun))
            {
                var maliyet = oncekiCanliMaliyetler.TryGetValue(dto.UrunSku, out var kayitliMaliyet)
                    ? kayitliMaliyet
                    : Math.Round(dto.SatisFiyati * 0.50m, 2, MidpointRounding.AwayFromZero);

                urun = new Urun
                {
                    TrendyolSku = dto.UrunSku,
                    Baslik = dto.UrunBaslik,
                    Kategori = "Genel",
                    MaliyetFiyati = maliyet,
                    SatisFiyati = dto.SatisFiyati,
                    StokAdedi = 0,
                    Desi = dto.Desi
                };
                await _context.Urunler.AddAsync(urun, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                yeniUrunler[dto.UrunSku] = urun;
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
            yeniSiparisler[dto.SiparisNo] = yeniSiparis;
            sonuc.SiparisEklenen++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        // 3. Hakediş (Sale & Return) Eşleştirme & Komisyon Uyuşmazlığı Tespiti
        progress?.Report((96, "Hakediş hareketleri siparişlerle eşleştiriliyor..."));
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

            var eslesenSiparisler = yeniSiparisler.Values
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
        await transaction.CommitAsync(cancellationToken);

        foreach (var (urunId, gercekOran) in gercekKomisyonHaritasi)
        {
            var urun = yeniUrunler.Values.FirstOrDefault(u => u.Id == urunId);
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

        _canliModKaydedici(true);

        var stokluEklenen = yeniUrunler.Values.Count(u => u.StokAdedi > 0);
        var stoksuzEklenen = yeniUrunler.Values.Count - stokluEklenen;

        sonuc.Mesajlar.Add(
            $"Canlı Trendyol senkronizasyonu tamamlandı (demo veriler temizlendi): " +
            $"{sonuc.UrunEklenen} gerçek ürün ({stokluEklenen} stoklu, {stoksuzEklenen} stok=0), " +
            $"{sonuc.SiparisEklenen} gerçek sipariş (API ham: {apiSiparisleri.Count}), " +
            $"{sonuc.MutabikEslesen} hakediş kaydı (API ham: {hareketler.Count}) aktarıldı.");

        if (!sadeceStokluUrunler && stoksuzEklenen > 0)
        {
            sonuc.Mesajlar.Add(
                $"Not: Trendyol Product v2 tüm onaylı ürünleri (stok=0 dahil) döndürür; {stoksuzEklenen} ürün stok=0 olduğu için Bildirimler bölümünde listelenir. İsterseniz 'Yalnızca stokta olan ürünleri çek' seçeneğini kullanabilirsiniz.");
        }

        if (sonuc.SiparisEklenen == 0)
        {
            sonuc.Mesajlar.Add(
                "Not: Seçili tarih aralığında Trendyol API 0 sipariş döndürdü (Orders API genellikle son 1–3 ayı kapsar veya hesapta sipariş bulunmuyor). Demo/simülasyon için üstteki 'Mevcut Ürünlerime Sipariş & Set Verisi Üret' düğmesini kullanabilirsiniz.");
        }

        progress?.Report((99, "Veritabanı kaydı tamamlandı; özet hazırlanıyor..."));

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
    /// Veritabanındaki mevcut gerçek Trendyol ürünlerine yeni/yabancı ürün eklemeden veya silmeden:
    /// stoğu 0 olanları gerçekçi aktif stok değerlerine (biri düşük stok 4) günceller,
    /// yalnızca bu ürünler üzerinden son 45 güne yayılmış 25 tutarlı sipariş/hakediş,
    /// 4 aktif ürün seti ve 5 farklı tipte kampanya (biri tarih çakışmalı) üretir.
    /// CanliApiModu durumunu aynen korur.
    /// </summary>
    public async Task<string> MevcutUrunlereMagazaVerisiUretAsync(CancellationToken cancellationToken = default)
    {
        var urunler = await _context.Urunler
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

        if (urunler.Count < 2)
            throw new InvalidOperationException("Sipariş ve set verisi üretmek için veritabanında en az 2 kayıtlı ürün bulunmalıdır.");

        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);

        // 1. Mevcut ürünlerin stoklarını aktif mağaza durumuna getir (hiçbir ürün eklenmez/silinmez)
        int[] aktifStoklar = [14, 22, 30, 18, 4, 25, 16, 28];
        var stokGuncellenen = 0;
        for (var i = 0; i < urunler.Count; i++)
        {
            var u = urunler[i];
            if (u.StokAdedi <= 0)
            {
                // Son ürüne (veya 5. ürüne) düşük stok bildirimi çalışsın diye 4 ata
                u.StokAdedi = (i == Math.Min(urunler.Count - 1, 4))
                    ? 4
                    : aktifStoklar[i % aktifStoklar.Length];
                u.AktifMi = true;
                stokGuncellenen++;
            }
        }
        // En az bir ürünün düşük stoklu (<= 5) olmasını sağla
        if (!urunler.Any(u => u.StokAdedi is > 0 and <= 5))
        {
            urunler[^1].StokAdedi = 4;
            stokGuncellenen++;
        }

        // 2. Yalnızca eski sipariş, set ve kampanyaları temizle (Urunler ve tarife tabloları KORUNUR)
        _context.KampanyaKayitlari.RemoveRange(await _context.KampanyaKayitlari.ToListAsync(cancellationToken));
        _context.SetUrunleri.RemoveRange(await _context.SetUrunleri.ToListAsync(cancellationToken));
        _context.UrunSetleri.RemoveRange(await _context.UrunSetleri.ToListAsync(cancellationToken));
        _context.SiparisHakedisleri.RemoveRange(await _context.SiparisHakedisleri.ToListAsync(cancellationToken));
        await _context.SaveChangesAsync(cancellationToken);

        // 3. Yalnızca mevcut gerçek ürünler üzerinden son 45 güne yayılmış 25 adet tutarlı sipariş & hakediş
        var bugun = DateTime.Today;
        var kargoFirmalari = new[] { "TEX", "Aras", "Yurtiçi (YK)", "Sürat", "Kolay Gelsin", "PTT" };

        var senaryolar = new (int GunOnce, SiparisDurumu Durum, bool Zamaninda, int KargoIdx, bool Mutabik, decimal Sapma)[]
        {
            // 12 adet TeslimEdildi + Mutabık (gerçekçi ufak mutabakat sapmalarıyla)
            (44, SiparisDurumu.TeslimEdildi, true,  0, true,  0.00m),
            (42, SiparisDurumu.TeslimEdildi, true,  1, true, -2.10m),
            (40, SiparisDurumu.TeslimEdildi, true,  2, true,  0.00m),
            (39, SiparisDurumu.TeslimEdildi, true,  0, true,  0.85m),
            (37, SiparisDurumu.TeslimEdildi, false, 3, true, -3.40m),
            (36, SiparisDurumu.TeslimEdildi, true,  4, true,  0.00m),
            (35, SiparisDurumu.TeslimEdildi, true,  0, true, -1.25m),
            (33, SiparisDurumu.TeslimEdildi, true,  1, true,  0.00m),
            (32, SiparisDurumu.TeslimEdildi, true,  5, true,  0.60m),
            (31, SiparisDurumu.TeslimEdildi, true,  0, true,  0.00m),
            (30, SiparisDurumu.TeslimEdildi, false, 2, true, -2.80m),
            (29, SiparisDurumu.TeslimEdildi, true,  4, true,  0.00m),

            // 6 adet TeslimEdildi + Vadesi Geçmiş (MutabikMi = false)
            (38, SiparisDurumu.TeslimEdildi, true,  0, false, 0.00m),
            (36, SiparisDurumu.TeslimEdildi, false, 1, false, 0.00m),
            (34, SiparisDurumu.TeslimEdildi, true,  2, false, 0.00m),
            (33, SiparisDurumu.TeslimEdildi, true,  3, false, 0.00m),
            (31, SiparisDurumu.TeslimEdildi, false, 0, false, 0.00m),
            (30, SiparisDurumu.TeslimEdildi, true,  4, false, 0.00m),

            // 5 adet Vadesi Bekleyen (TeslimEdildi / Kargoda / Hazirlaniyor)
            (18, SiparisDurumu.TeslimEdildi, true,  0, false, 0.00m),
            (13, SiparisDurumu.TeslimEdildi, true,  1, false, 0.00m),
            (8,  SiparisDurumu.TeslimEdildi, true,  2, false, 0.00m),
            (3,  SiparisDurumu.Kargoda,      true,  0, false, 0.00m),
            (1,  SiparisDurumu.Hazirlaniyor, true,  4, false, 0.00m),

            // 2 adet İade Edildi
            (21, SiparisDurumu.IadeEdildi,   true,  0, false, 0.00m),
            (14, SiparisDurumu.IadeEdildi,   false, 3, false, 0.00m)
        };

        var olusturulanSiparisler = new List<SiparisHakedis>(senaryolar.Length);
        for (var i = 0; i < senaryolar.Length; i++)
        {
            var s = senaryolar[i];
            var urun = urunler[i % urunler.Count];
            var siparisTarihi = bugun.AddDays(-s.GunOnce).AddHours(9 + (i % 10));
            var kargoFirmasi = kargoFirmalari[s.KargoIdx % kargoFirmalari.Length];

            // Her siparişin kârı ve beklenen hakedişi KarHesaplamaServisi ile birebir tutarlı hesaplanır
            var kirilim = await _karServisi.HesaplaAsync(
                urun,
                satisFiyati: urun.SatisFiyati,
                zamanindaTeslimMi: s.Zamaninda,
                kargoFirmasi: kargoFirmasi,
                desi: urun.Desi,
                cancellationToken: cancellationToken);

            var (_, vadeGunu) = await _karServisi.KomisyonOraniBulAsync(urun, ayar, cancellationToken);
            var beklenenOdemeTarihi = siparisTarihi.Date.AddDays(vadeGunu);

            decimal beklenenHakedis;
            decimal tahminiNetKar;
            if (s.Durum == SiparisDurumu.IadeEdildi)
            {
                beklenenHakedis = -kirilim.KargoToplam;
                tahminiNetKar = -Math.Round(kirilim.KargoToplam * 1.5m, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                beklenenHakedis = Math.Round(
                    urun.SatisFiyati - kirilim.KomisyonTutari - kirilim.KargoToplam - kirilim.PlatformUcreti,
                    2,
                    MidpointRounding.AwayFromZero);
                tahminiNetKar = kirilim.NetKar;
            }

            olusturulanSiparisler.Add(new SiparisHakedis
            {
                TrendyolSiparisNo = $"TY-{siparisTarihi:yyyyMMdd}-{2001 + i}",
                UrunId = urun.Id,
                SatisFiyati = urun.SatisFiyati,
                SiparisTarihi = siparisTarihi,
                Durum = s.Durum,
                ZamanindaTeslimMi = s.Zamaninda,
                KargoFirmasi = kargoFirmasi,
                Desi = urun.Desi,
                TahminiNetKar = tahminiNetKar,
                BeklenenOdemeTarihi = beklenenOdemeTarihi,
                BeklenenHakedisTutari = beklenenHakedis,
                GerceklesenHakedisTutari = s.Mutabik ? Math.Round(beklenenHakedis + s.Sapma, 2) : null,
                OdemeTarihi = s.Mutabik ? beklenenOdemeTarihi.AddDays(i % 2) : null,
                MutabikMi = s.Mutabik
            });
        }

        await _context.SiparisHakedisleri.AddRangeAsync(olusturulanSiparisler, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        // 4. Yalnızca mevcut gerçek ürünleri birleştiren 4 adet aktif Ürün Seti
        var tarifeler = await _context.KomisyonTarifeleri
            .AsNoTracking()
            .Where(t => t.AktifMi)
            .OrderBy(t => t.Id)
            .ToListAsync(cancellationToken);
        var varsayilanTarifeId = tarifeler.First().Id;

        var setKombinasyonlari = new List<(string Ad, string Etiket, int[] Indeksler, decimal IndirimCarpani)>();
        var n = urunler.Count;
        setKombinasyonlari.Add(("Tek Kargo Avantajlı İkili Paket #1", "Tek Kargo Avantajı", [0, 1 % n], 0.95m));
        if (n >= 3)
            setKombinasyonlari.Add(("Tek Kargo Avantajlı İkili Paket #2", "Çapraz Satış", [1, 2], 0.95m));
        if (n >= 4)
            setKombinasyonlari.Add(("Sepet Büyütme Kombin Paketi #3", "Sepet Büyütme", [0, 2, 3], 0.93m));
        if (n >= 5)
            setKombinasyonlari.Add(("Özel Seçki İkili Fırsat Seti #4", "Özel Seçki", [3, 4], 0.95m));
        else if (n >= 3)
            setKombinasyonlari.Add(("Özel Seçki İkili Fırsat Seti #4", "Özel Seçki", [0, n - 1], 0.95m));
        else
            setKombinasyonlari.Add(("Avantajlı Çoklu Paket #2", "Çoklu Alım", [0, 1], 0.92m));

        var olusturulanSetler = new List<UrunSeti>();
        foreach (var (ad, etiket, indeksler, carpan) in setKombinasyonlari)
        {
            var benzersizIdler = indeksler.Select(idx => urunler[idx % n]).DistinctBy(u => u.Id).ToList();
            if (benzersizIdler.Count < 2)
                continue;

            var ilkUrun = benzersizIdler[0];
            var eslesenTarife = tarifeler.FirstOrDefault(t =>
                string.Equals(t.Kategori, ilkUrun.Kategori, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(t.UrunGrubu) && t.UrunGrubu.Contains(ilkUrun.Kategori, StringComparison.OrdinalIgnoreCase)));

            var setFiyati = Math.Round(benzersizIdler.Sum(u => u.SatisFiyati) * carpan, 2, MidpointRounding.AwayFromZero);
            var yeniSet = await _setServisi.SetOlusturAsync(
                new UrunSeti
                {
                    SetAdi = ad,
                    KategoriEtiketi = etiket,
                    KomisyonTarifesiId = eslesenTarife?.Id ?? varsayilanTarifeId,
                    SatisFiyati = setFiyati
                },
                benzersizIdler.Select(u => (u.Id, 1)),
                cancellationToken);

            olusturulanSetler.Add(yeniSet);
        }

        // 5. 5 Farklı Tipte Kayıtlı Kampanya (OrtakFinansman + KomisyonIndirimli aynı üründe tarih çakışmalı!)
        var kampanyaServisi = new Campaigns.KampanyaServisi(_context, _karServisi, _setServisi);
        var anaUrun = urunler[0];
        var ikinciUrun = urunler[1 % n];
        var ucuncuUrun = urunler[2 % n];
        var ilkSet = olusturulanSetler.FirstOrDefault();

        var kampanyaTaslaklari = new List<KampanyaKaydi>
        {
            new()
            {
                KampanyaAdi = "Ortak Finansman Sezon İndirimi (%18)",
                KampanyaTipi = KampanyaTipi.OrtakFinansman,
                BaslangicTarihi = bugun,
                BitisTarihi = bugun.AddDays(10),
                IndirimOrani = 18m,
                TrendyolKatkiOrani = 50m,
                UrunId = anaUrun.Id,
                Notlar = "Trendyol %50 ortak finansman katkılı kampanya."
            },
            new()
            {
                KampanyaAdi = "Komisyon İndirimli Fırsat (%10 — Tarih Çakışmalı)",
                KampanyaTipi = KampanyaTipi.KomisyonIndirimli,
                BaslangicTarihi = bugun.AddDays(4),
                BitisTarihi = bugun.AddDays(12),
                IndirimOrani = 10m,
                KampanyaKomisyonOrani = 12m,
                UrunId = anaUrun.Id,
                Notlar = "Ortak Finansman kampanyası ile tarih çakışması testi için örnek kayıt."
            },
            new()
            {
                KampanyaAdi = "Takip Et Kazan Mağaza Kuponu (%10)",
                KampanyaTipi = KampanyaTipi.Kupon,
                BaslangicTarihi = bugun.AddDays(2),
                BitisTarihi = bugun.AddDays(15),
                IndirimOrani = 10m,
                KuponSaticiPayiOrani = 100m,
                UrunId = ikinciUrun.Id,
                Notlar = "Komisyon orijinal fiyattan hesaplanır, kupon bedeli satıcıdan düşülür."
            },
            new()
            {
                KampanyaAdi = "Gece Flaş Trafik İndirimi (%38)",
                KampanyaTipi = KampanyaTipi.FlasIndirim,
                BaslangicTarihi = bugun.AddDays(1),
                BitisTarihi = bugun.AddDays(2),
                IndirimOrani = 38m,
                UrunId = ucuncuUrun.Id,
                Notlar = "Trafik çekme amaçlı bilinçli zarar (loss-leader) simülasyonu."
            }
        };

        if (ilkSet is not null)
        {
            kampanyaTaslaklari.Add(new KampanyaKaydi
            {
                KampanyaAdi = "Set Sepet Büyütme Fırsatı (%8)",
                KampanyaTipi = KampanyaTipi.SepetBuyutme,
                BaslangicTarihi = bugun,
                BitisTarihi = bugun.AddDays(14),
                IndirimOrani = 8m,
                UrunSetiId = ilkSet.Id,
                Notlar = "Tek kargo avantajlı ürün seti üzerinden sepet büyütme kampanyası."
            });
        }

        foreach (var k in kampanyaTaslaklari)
            await kampanyaServisi.EkleAsync(k, otomatikSimuleEt: true, cancellationToken);

        return $"Yalnızca mevcut {urunler.Count} gerçek ürününüz kullanılarak mağaza verileri oluşturuldu:\n" +
               $"• {stokGuncellenen} ürünün stoğu aktif satış durumuna güncellendi (hiçbir ürün eklenmedi/silinmedi)\n" +
               $"• {olusturulanSiparisler.Count} gerçekçi sipariş & hakediş kaydı (son 45 gün)\n" +
               $"• {olusturulanSetler.Count} aktif tek-kargo ürün seti\n" +
               $"• {kampanyaTaslaklari.Count} farklı tipte kampanya (tarih çakışmalı örnek dahil)";
    }

    /// <summary>
    /// Canlı API verilerini temizleyip sunum/test için 15 örnek ürün ve 25 örnek sipariş/hakediş demo verisine döner.
    /// </summary>
    public async Task DemoVerilerineSifirlaAsync(CancellationToken cancellationToken = default)
    {
        // Önce CanliApiModu=false yapılır ki DataSeeder örnek ürün ve siparişleri yeniden yüklesin
        _canliModKaydedici(false);

        _context.KampanyaKayitlari.RemoveRange(await _context.KampanyaKayitlari.ToListAsync(cancellationToken));
        _context.SetUrunleri.RemoveRange(await _context.SetUrunleri.ToListAsync(cancellationToken));
        _context.UrunSetleri.RemoveRange(await _context.UrunSetleri.ToListAsync(cancellationToken));
        _context.SiparisHakedisleri.RemoveRange(await _context.SiparisHakedisleri.ToListAsync(cancellationToken));
        _context.Urunler.RemoveRange(await _context.Urunler.ToListAsync(cancellationToken));
        await _context.SaveChangesAsync(cancellationToken);

        await DataSeeder.SeedAsync(_context, cancellationToken: cancellationToken);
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
