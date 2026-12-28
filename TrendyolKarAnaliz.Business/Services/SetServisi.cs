using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Ürün seti (bundle) CRUD, tek kargo kâr hesabı, otomatik stok pasifleştirme ve akıllı set öneri servis arayüzü.
/// </summary>
public interface ISetServisi
{
    Task<List<UrunSeti>> TumSetleriGetirAsync(bool sadeceAktif = false, CancellationToken cancellationToken = default);
    Task<UrunSeti?> SetGetirAsync(int setId, CancellationToken cancellationToken = default);
    Task<UrunSeti> SetOlusturAsync(UrunSeti set, IEnumerable<(int UrunId, int Adet)> kalemler, CancellationToken cancellationToken = default);
    Task<UrunSeti> SetGuncelleAsync(UrunSeti set, IEnumerable<(int UrunId, int Adet)>? yeniKalemler = null, CancellationToken cancellationToken = default);
    Task SetSilAsync(int setId, CancellationToken cancellationToken = default);

    Task<SetKarKirilimiDto> SetKariHesaplaAsync(
        int setId,
        decimal? ozelSatisFiyati = null,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default);

    Task<int> StokKontrolVeSetPasifleAsync(int urunId, CancellationToken cancellationToken = default);

    Task<List<SetOneriDto>> SetOnerileriGetirAsync(
        decimal minKargoOrani = 0.25m,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Kural tabanlı ürün seti (bundling) yönetim, kâr analizi ve akıllı öneri servisi.
/// </summary>
public class SetServisi : ISetServisi
{
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly HashSet<string> GenelEtiketler = new(StringComparer.OrdinalIgnoreCase)
    {
        "set-adayi",
        "genel",
        "unisex",
        "basic",
        "hediyelik"
    };

    private readonly AppDbContext _context;
    private readonly IKarHesaplamaServisi _karServisi;
    private readonly KargoHesaplayiciFabrikasi _kargoFabrikasi;

    public SetServisi(
        AppDbContext context,
        IKarHesaplamaServisi karServisi,
        KargoHesaplayiciFabrikasi? kargoFabrikasi = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
        _kargoFabrikasi = kargoFabrikasi ?? new KargoHesaplayiciFabrikasi(context);
    }

    public async Task<List<UrunSeti>> TumSetleriGetirAsync(
        bool sadeceAktif = false,
        CancellationToken cancellationToken = default)
    {
        var query = _context.UrunSetleri
            .AsNoTracking()
            .Include(s => s.KomisyonTarifesi)
            .Include(s => s.SetUrunleri)
                .ThenInclude(su => su.Urun)
            .AsQueryable();

        if (sadeceAktif)
            query = query.Where(s => s.AktifMi);

        return await query.OrderByDescending(s => s.Id).ToListAsync(cancellationToken);
    }

    public async Task<UrunSeti?> SetGetirAsync(int setId, CancellationToken cancellationToken = default)
    {
        return await _context.UrunSetleri
            .Include(s => s.KomisyonTarifesi)
            .Include(s => s.SetUrunleri)
                .ThenInclude(su => su.Urun)
            .FirstOrDefaultAsync(s => s.Id == setId, cancellationToken);
    }

    public async Task<UrunSeti> SetOlusturAsync(
        UrunSeti set,
        IEnumerable<(int UrunId, int Adet)> kalemler,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(kalemler);

        var kalemListesi = kalemler
            .GroupBy(k => k.UrunId)
            .Select(g => (UrunId: g.Key, Adet: g.Sum(x => x.Adet)))
            .ToList();

        if (kalemListesi.Count == 0)
            throw new ArgumentException("Bir set en az bir ürün içermelidir.", nameof(kalemler));

        var urunIdleri = kalemListesi.Select(k => k.UrunId).ToList();
        var urunler = await _context.Urunler
            .Where(u => urunIdleri.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        foreach (var (urunId, adet) in kalemListesi)
        {
            if (!urunler.TryGetValue(urunId, out var urun))
                throw new KeyNotFoundException($"Set için belirtilen ürün bulunamadı (ID={urunId}).");

            if (urun.StokAdedi < adet)
                throw new YetersizStokException(urun.Id, urun.Baslik, urun.StokAdedi, adet);

            set.SetUrunleri.Add(new SetUrunu
            {
                UrunId = urunId,
                Adet = adet
            });
        }

        await _context.UrunSetleri.AddAsync(set, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return set;
    }

    public async Task<UrunSeti> SetGuncelleAsync(
        UrunSeti set,
        IEnumerable<(int UrunId, int Adet)>? yeniKalemler = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(set);

        var mevcut = await _context.UrunSetleri
            .Include(s => s.SetUrunleri)
            .FirstOrDefaultAsync(s => s.Id == set.Id, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={set.Id} olan ürün seti bulunamadı.");

        mevcut.SetAdi = set.SetAdi;
        mevcut.KategoriEtiketi = set.KategoriEtiketi;
        mevcut.KomisyonTarifesiId = set.KomisyonTarifesiId;
        mevcut.SatisFiyati = set.SatisFiyati;
        mevcut.AktifMi = set.AktifMi;

        if (yeniKalemler is not null)
        {
            var kalemListesi = yeniKalemler
                .GroupBy(k => k.UrunId)
                .Select(g => (UrunId: g.Key, Adet: g.Sum(x => x.Adet)))
                .ToList();

            if (kalemListesi.Count == 0)
                throw new ArgumentException("Bir set en az bir ürün içermelidir.", nameof(yeniKalemler));

            var urunIdleri = kalemListesi.Select(k => k.UrunId).ToList();
            var urunler = await _context.Urunler
                .Where(u => urunIdleri.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, cancellationToken);

            _context.SetUrunleri.RemoveRange(mevcut.SetUrunleri);
            mevcut.SetUrunleri.Clear();

            foreach (var (urunId, adet) in kalemListesi)
            {
                if (!urunler.TryGetValue(urunId, out var urun))
                    throw new KeyNotFoundException($"Set için belirtilen ürün bulunamadı (ID={urunId}).");

                if (mevcut.AktifMi && urun.StokAdedi < adet)
                    throw new YetersizStokException(urun.Id, urun.Baslik, urun.StokAdedi, adet);

                mevcut.SetUrunleri.Add(new SetUrunu
                {
                    UrunSetiId = mevcut.Id,
                    UrunId = urunId,
                    Adet = adet
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return mevcut;
    }

    public async Task SetSilAsync(int setId, CancellationToken cancellationToken = default)
    {
        var set = await _context.UrunSetleri.FindAsync([setId], cancellationToken)
            ?? throw new KeyNotFoundException($"ID={setId} olan ürün seti bulunamadı.");

        _context.UrunSetleri.Remove(set);
        await _context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Tek kargo avantajlı ürün seti kâr kırılımını hesaplar.
    /// </summary>
    public async Task<SetKarKirilimiDto> SetKariHesaplaAsync(
        int setId,
        decimal? ozelSatisFiyati = null,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        var set = await _context.UrunSetleri
            .AsNoTracking()
            .Include(s => s.KomisyonTarifesi)
            .Include(s => s.SetUrunleri)
                .ThenInclude(su => su.Urun)
            .FirstOrDefaultAsync(s => s.Id == setId, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={setId} olan ürün seti bulunamadı.");

        if (set.SetUrunleri.Count == 0)
            throw new InvalidOperationException($"'{set.SetAdi}' setinde hiç ürün kalemi bulunmuyor.");

        var satisFiyati = ozelSatisFiyati ?? set.SatisFiyati;
        if (satisFiyati <= 0)
            throw new GecersizFiyatException(satisFiyati);

        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);
        var uyarilar = new List<string>();

        var toplamMaliyet = set.SetUrunleri.Sum(su => (su.Urun?.MaliyetFiyati ?? 0m) * su.Adet);
        var toplamDesi = set.SetUrunleri.Sum(su => (su.Urun?.Desi ?? 1m) * su.Adet);

        // Sete atanan komisyon tarifesinden efektif oran hesaplanır (Python'daki ImportError hatası düzeltildi)
        decimal komisyonOrani = 0m;
        if (set.KomisyonTarifesi is not null)
        {
            komisyonOrani = _karServisi.EfektifKomisyonOraniHesapla(set.KomisyonTarifesi, ayar);
        }
        else
        {
            uyarilar.Add("Sete komisyon tarifesi atanmamış; komisyon %0 olarak hesaplandı.");
        }

        var toplamKomisyon = Yuvarla(satisFiyati * (komisyonOrani / 100m));

        // Tek kargo maliyeti (tüm set tek pakette gönderilir)
        var kargoFirmasi = ayar.VarsayilanKargoFirmasi;
        var setKargoHesaplayici = _kargoFabrikasi.Olustur(kargoFirmasi, toplamDesi, satisFiyati);
        var (kargoKdvHaric, kargoYontemi) = await setKargoHesaplayici.HesaplaAsync(
            kargoFirmasi,
            toplamDesi,
            satisFiyati,
            zamanindaTeslimMi);

        var kdvOrani = _karServisi.KdvOraniYuzde;
        var stopajOrani = _karServisi.StopajOraniYuzde;

        var kargoKdv = Yuvarla(kargoKdvHaric * (kdvOrani / 100m));
        var toplamKargo = Yuvarla(kargoKdvHaric + kargoKdv);

        // Tekil satış yapılsaydı ödenecek toplam kargo maliyeti ile karşılaştırma (kargo tasarrufu)
        decimal tekilToplamKargo = 0m;
        var kalemler = new List<SetUrunKirilimItemDto>(set.SetUrunleri.Count);

        foreach (var su in set.SetUrunleri)
        {
            if (su.Urun is null)
                continue;

            var tekilHesaplayici = _kargoFabrikasi.Olustur(kargoFirmasi, su.Urun.Desi, su.Urun.SatisFiyati);
            var (tekilKargoHaric, _) = await tekilHesaplayici.HesaplaAsync(
                kargoFirmasi,
                su.Urun.Desi,
                su.Urun.SatisFiyati,
                zamanindaTeslimMi);

            tekilToplamKargo += Yuvarla(tekilKargoHaric * (1m + kdvOrani / 100m)) * su.Adet;

            var maliyetPayi = toplamMaliyet > 0
                ? (su.Urun.MaliyetFiyati * su.Adet) / toplamMaliyet
                : 1m / set.SetUrunleri.Count;

            var paylastirilanSatis = Yuvarla(satisFiyati * maliyetPayi);
            kalemler.Add(new SetUrunKirilimItemDto
            {
                UrunId = su.UrunId,
                UrunBaslik = su.Urun.Baslik,
                Adet = su.Adet,
                BirimMaliyet = su.Urun.MaliyetFiyati,
                PaylastirilanSatisFiyati = paylastirilanSatis,
                KomisyonOrani = komisyonOrani,
                KomisyonTutari = Yuvarla(paylastirilanSatis * (komisyonOrani / 100m))
            });
        }

        tekilToplamKargo = Yuvarla(tekilToplamKargo);
        var kargoTasarrufu = Yuvarla(Math.Max(0m, tekilToplamKargo - toplamKargo));

        // Tek sipariş platform bedeli + dinamik KDV/stopaj + mahsuplaşma + iade riski
        var platformUcreti = ayar.PlatformHizmetBedeli;
        var stopajTutari = Yuvarla((satisFiyati / (1m + kdvOrani / 100m)) * (stopajOrani / 100m));
        var kdvMahsuplasma = ayar.KdvMahsuplasmaOrani > 0
            ? Yuvarla(satisFiyati * (ayar.KdvMahsuplasmaOrani / 100m))
            : 0m;
        var iadeRiski = ayar.IadeRiskiOrani > 0
            ? Yuvarla(satisFiyati * (ayar.IadeRiskiOrani / 100m))
            : 0m;

        var netKar = Yuvarla(
            satisFiyati
            - toplamMaliyet
            - toplamKomisyon
            - toplamKargo
            - platformUcreti
            - stopajTutari
            - kdvMahsuplasma
            - iadeRiski);

        var marjYuzde = Yuvarla((netKar / satisFiyati) * 100m);

        if (netKar < 0)
            uyarilar.Add($"Bu set fiyatıyla paket başına {Math.Abs(netKar):N2} TL zarar edilmektedir.");

        return new SetKarKirilimiDto
        {
            SetId = set.Id,
            SetAdi = set.SetAdi,
            ToplamSatisFiyati = satisFiyati,
            ToplamMaliyetFiyati = toplamMaliyet,
            ToplamDesi = toplamDesi,
            KullanilanKomisyonOrani = komisyonOrani,
            ToplamKomisyonTutari = toplamKomisyon,
            KargoKdvHaric = kargoKdvHaric,
            KargoKdv = kargoKdv,
            ToplamKargoTutari = toplamKargo,
            KargoYontemi = kargoYontemi,
            PlatformUcreti = platformUcreti,
            StopajTutari = stopajTutari,
            KdvMahsuplasma = kdvMahsuplasma,
            IadeRiski = iadeRiski,
            TekilSatisToplamKargo = tekilToplamKargo,
            KargoTasarrufu = kargoTasarrufu,
            NetKar = netKar,
            NetKarMarjiYuzde = marjYuzde,
            Kalemler = kalemler,
            Uyarilar = uyarilar
        };
    }

    /// <summary>
    /// Belirli bir ürünün stoku 0'a düştüğünde bağlı tüm aktif setleri otomatik olarak pasife çeker.
    /// </summary>
    public async Task<int> StokKontrolVeSetPasifleAsync(int urunId, CancellationToken cancellationToken = default)
    {
        var urun = await _context.Urunler
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == urunId, cancellationToken);

        if (urun is null || urun.StokAdedi > 0)
            return 0;

        var etkilenenSetler = await _context.UrunSetleri
            .Where(s => s.AktifMi && s.SetUrunleri.Any(su => su.UrunId == urunId))
            .ToListAsync(cancellationToken);

        if (etkilenenSetler.Count == 0)
            return 0;

        foreach (var set in etkilenenSetler)
        {
            set.AktifMi = false;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return etkilenenSetler.Count;
    }

    /// <summary>
    /// Kargo oranı &gt;= %25 olan düşük marjlı ürünler + ortak etiket ve alt kategori uyumu temelinde
    /// tek kargo avantajlı akıllı set önerileri üretir.
    /// </summary>
    public async Task<List<SetOneriDto>> SetOnerileriGetirAsync(
        decimal minKargoOrani = 0.25m,
        CancellationToken cancellationToken = default)
    {
        var urunler = await _context.Urunler
            .AsNoTracking()
            .Where(u => u.AktifMi && u.StokAdedi > 0)
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

        if (urunler.Count < 2)
            return [];

        var ayar = await _karServisi.AktifSaticiAyarlariniGetirAsync(cancellationToken);
        var kirilimlar = new Dictionary<int, KarKirilimiDto>(urunler.Count);

        foreach (var urun in urunler)
        {
            kirilimlar[urun.Id] = await _karServisi.HesaplaAsync(urun, cancellationToken: cancellationToken);
        }

        var oneriler = new List<SetOneriDto>();
        var gorulenImzalar = new HashSet<string>(StringComparer.Ordinal);

        // 1. Öncelik: Kargo oranı >= %25 olan düşük marjlı ürünler için kargo kurtarıcı setler
        var yuksekKargoOranliUrunler = urunler
            .Where(u => kirilimlar[u.Id].SatisFiyati > 0 &&
                        (kirilimlar[u.Id].KargoToplam / kirilimlar[u.Id].SatisFiyati) >= minKargoOrani)
            .OrderByDescending(u => kirilimlar[u.Id].KargoOraniYuzde)
            .ToList();

        foreach (var tetikleyici in yuksekKargoOranliUrunler)
        {
            var tetikEtiketler = EtiketleriAyikla(tetikleyici.Etiketler);

            var partnerler = urunler
                .Where(u => u.Id != tetikleyici.Id)
                .Select(u => new
                {
                    Urun = u,
                    OrtakEtiketSayisi = EtiketleriAyikla(u.Etiketler).Intersect(tetikEtiketler, StringComparer.OrdinalIgnoreCase).Count(),
                    AyniAltKategori = !string.IsNullOrWhiteSpace(tetikleyici.AltKategori) &&
                                      string.Equals(u.AltKategori, tetikleyici.AltKategori, StringComparison.OrdinalIgnoreCase),
                    AyniKategori = string.Equals(u.Kategori, tetikleyici.Kategori, StringComparison.OrdinalIgnoreCase)
                })
                .Where(x => x.OrtakEtiketSayisi > 0 || x.AyniAltKategori || x.AyniKategori)
                .OrderByDescending(x => x.OrtakEtiketSayisi)
                .ThenByDescending(x => x.AyniAltKategori)
                .ThenByDescending(x => x.AyniKategori)
                .ThenByDescending(x => x.Urun.SatisFiyati)
                .Select(x => x.Urun)
                .Take(2)
                .ToList();

            if (partnerler.Count == 0)
                continue;

            var kume = new List<Urun> { tetikleyici, partnerler[0] };
            var imza = ImzaOlustur(kume);
            if (!gorulenImzalar.Add(imza))
                continue;

            var setAdi = $"{BaslikDuzenle(tetikleyici.AltKategori ?? tetikleyici.Kategori)} Avantajlı Seti";
            var oneri = await OneriOlusturAsync(
                kume,
                tetikleyici,
                kirilimlar,
                ayar,
                setAdi,
                neden: $"Kargo oranı %{kirilimlar[tetikleyici.Id].KargoOraniYuzde:N1} — tek kargo ile kârlılık artışı",
                kaynak: "Kargo/Maliyet Bazlı",
                imza);

            oneriler.Add(oneri);
        }

        // 2. Öncelik: Ortak etiket bazlı tematik set önerileri
        var etiketGruplari = new Dictionary<string, List<Urun>>(StringComparer.OrdinalIgnoreCase);
        foreach (var urun in urunler)
        {
            foreach (var etiket in EtiketleriAyikla(urun.Etiketler))
            {
                if (!etiketGruplari.TryGetValue(etiket, out var grup))
                {
                    grup = [];
                    etiketGruplari[etiket] = grup;
                }
                grup.Add(urun);
            }
        }

        foreach (var (etiket, grup) in etiketGruplari.Where(g => g.Value.Count >= 2))
        {
            var kume = grup
                .OrderByDescending(u => kirilimlar[u.Id].KargoOraniYuzde)
                .Take(3)
                .ToList();

            var imza = ImzaOlustur(kume);
            if (!gorulenImzalar.Add(imza))
                continue;

            var tetikleyici = kume[0];
            var setAdi = $"{BaslikDuzenle(etiket)} Kombin Seti";
            var oneri = await OneriOlusturAsync(
                kume,
                tetikleyici,
                kirilimlar,
                ayar,
                setAdi,
                neden: $"Ortak '{etiket}' etiketi ile tamamlayıcı çapraz satış fırsatı",
                kaynak: "Etiket Bazlı",
                imza);

            oneriler.Add(oneri);
        }

        // 3. Öncelik: Aynı alt kategori uyumu
        var altKategoriGruplari = urunler
            .Where(u => !string.IsNullOrWhiteSpace(u.AltKategori))
            .GroupBy(u => u.AltKategori!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() >= 2);

        foreach (var grup in altKategoriGruplari)
        {
            var kume = grup
                .OrderByDescending(u => kirilimlar[u.Id].KargoOraniYuzde)
                .Take(3)
                .ToList();

            var imza = ImzaOlustur(kume);
            if (!gorulenImzalar.Add(imza))
                continue;

            var tetikleyici = kume[0];
            var setAdi = $"{BaslikDuzenle(grup.Key)} Özel Seti";
            var oneri = await OneriOlusturAsync(
                kume,
                tetikleyici,
                kirilimlar,
                ayar,
                setAdi,
                neden: $"Aynı alt kategoride ({grup.Key}) sepet büyütme fırsatı",
                kaynak: "Alt Kategori Bazlı",
                imza);

            oneriler.Add(oneri);
        }

        // 4. Öncelik (Çapraz Satış / Kargo Paylaşımı): Küçük/gerçek mağazalarda (ör. 5 ürün)
        // kargo oranı >= %12 veya düşük/negatif kârlı ürünler için kategori farkı gözetmeksizin
        // 3-5 mantıklı çapraz satış / tek kargo set önerisi üret
        var maksimumCiftSayisi = (urunler.Count * (urunler.Count - 1)) / 2;
        var hedefMinimumOneri = Math.Min(5, maksimumCiftSayisi);
        if (oneriler.Count < hedefMinimumOneri)
        {
            var adayTetikleyiciler = urunler
                .Where(u =>
                    (kirilimlar[u.Id].SatisFiyati > 0 && (kirilimlar[u.Id].KargoToplam / kirilimlar[u.Id].SatisFiyati) >= 0.12m) ||
                    kirilimlar[u.Id].NetKar <= 0m ||
                    kirilimlar[u.Id].NetKarMarjiYuzde < 20m)
                .OrderByDescending(u => kirilimlar[u.Id].KargoOraniYuzde)
                .ThenBy(u => kirilimlar[u.Id].NetKar)
                .ToList();

            if (adayTetikleyiciler.Count == 0)
            {
                adayTetikleyiciler = urunler
                    .OrderByDescending(u => kirilimlar[u.Id].KargoOraniYuzde)
                    .ToList();
            }

            foreach (var tetikleyici in adayTetikleyiciler)
            {
                if (oneriler.Count >= hedefMinimumOneri)
                    break;

                var partnerAdaylari = urunler
                    .Where(u => u.Id != tetikleyici.Id)
                    .OrderByDescending(u => string.Equals(u.Kategori, tetikleyici.Kategori, StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(u => kirilimlar[u.Id].NetKar)
                    .ThenBy(u => u.Desi)
                    .ToList();

                foreach (var partner in partnerAdaylari)
                {
                    if (oneriler.Count >= hedefMinimumOneri)
                        break;

                    var kume = new List<Urun> { tetikleyici, partner };
                    var imza = ImzaOlustur(kume);
                    if (!gorulenImzalar.Add(imza))
                        continue;

                    var kisaAd1 = tetikleyici.Baslik.Length > 22 ? tetikleyici.Baslik[..22].Trim() : tetikleyici.Baslik;
                    var kisaAd2 = partner.Baslik.Length > 22 ? partner.Baslik[..22].Trim() : partner.Baslik;
                    var setAdi = $"Avantajlı İkili Set ({kisaAd1} + {kisaAd2})";

                    var tetikKirilim = kirilimlar[tetikleyici.Id];
                    var neden = tetikKirilim.NetKar <= 0
                        ? $"Tekil satışta zararlı ({tetikKirilim.NetKar:N2} ₺) — kargo paylaşımı ile kâra geçirme"
                        : $"Kargo oranı %{tetikKirilim.KargoOraniYuzde:N1} — çapraz satış ve tek kargo paylaşımı";

                    var oneri = await OneriOlusturAsync(
                        kume,
                        tetikleyici,
                        kirilimlar,
                        ayar,
                        setAdi,
                        neden: neden,
                        kaynak: "Çapraz Satış / Kargo Paylaşımı",
                        imza);

                    oneriler.Add(oneri);
                }
            }
        }

        return oneriler
            .OrderByDescending(o => o.TahminiKargoTasarrufu)
            .ThenByDescending(o => o.TahminiSetNetKari)
            .Take(15)
            .ToList();
    }

    private async Task<SetOneriDto> OneriOlusturAsync(
        List<Urun> kume,
        Urun tetikleyici,
        Dictionary<int, KarKirilimiDto> kirilimlar,
        SaticiAyarlari ayar,
        string setAdi,
        string neden,
        string kaynak,
        string imza)
    {
        var toplamSatis = kume.Sum(u => u.SatisFiyati);
        // Set için %5 cazip paket indirimi önerilir
        var onerilenSetFiyati = Yuvarla(toplamSatis * 0.95m);
        var toplamMaliyet = kume.Sum(u => u.MaliyetFiyati);
        var toplamDesi = kume.Sum(u => u.Desi);

        var tekilKargoToplam = kume.Sum(u => kirilimlar[u.Id].KargoToplam);

        var kargoHesaplayici = _kargoFabrikasi.Olustur(ayar.VarsayilanKargoFirmasi, toplamDesi, onerilenSetFiyati);
        var (setKargoHaric, _) = await kargoHesaplayici.HesaplaAsync(
            ayar.VarsayilanKargoFirmasi,
            toplamDesi,
            onerilenSetFiyati,
            true);

        var kdvOrani = _karServisi.KdvOraniYuzde;
        var stopajOrani = _karServisi.StopajOraniYuzde;
        var setKargoToplam = Yuvarla(setKargoHaric * (1m + kdvOrani / 100m));
        var kargoTasarrufu = Yuvarla(Math.Max(0m, tekilKargoToplam - setKargoToplam));

        var ortalamaKomisyonOrani = kume.Average(u => kirilimlar[u.Id].KullanilanKomisyonOrani);
        var komisyonTutari = Yuvarla(onerilenSetFiyati * (ortalamaKomisyonOrani / 100m));
        var stopajTutari = Yuvarla((onerilenSetFiyati / (1m + kdvOrani / 100m)) * (stopajOrani / 100m));
        var kdvMahs = Yuvarla(onerilenSetFiyati * (ayar.KdvMahsuplasmaOrani / 100m));
        var iadeRiski = Yuvarla(onerilenSetFiyati * (ayar.IadeRiskiOrani / 100m));

        var tahminiNetKar = Yuvarla(
            onerilenSetFiyati
            - toplamMaliyet
            - komisyonTutari
            - setKargoToplam
            - ayar.PlatformHizmetBedeli
            - stopajTutari
            - kdvMahs
            - iadeRiski);

        return new SetOneriDto
        {
            Imza = imza,
            OnerilenSetAdi = setAdi,
            TetikleyiciUrunId = tetikleyici.Id,
            TetikleyiciUrunAdi = tetikleyici.Baslik,
            TetikleyiciKargoOraniYuzde = kirilimlar[tetikleyici.Id].KargoOraniYuzde,
            Neden = neden,
            Kaynak = kaynak,
            OnerilenUrunIdleri = kume.Select(u => u.Id).ToList(),
            PartnerUrunAdlari = kume.Where(u => u.Id != tetikleyici.Id).Select(u => u.Baslik).ToList(),
            OnerilenSetSatisFiyati = onerilenSetFiyati,
            TahminiKargoTasarrufu = kargoTasarrufu,
            TahminiSetNetKari = tahminiNetKar
        };
    }

    private static List<string> EtiketleriAyikla(string? etiketler)
    {
        if (string.IsNullOrWhiteSpace(etiketler))
            return [];

        return etiketler
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => !GenelEtiketler.Contains(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string ImzaOlustur(IEnumerable<Urun> urunler) =>
        string.Join("_", urunler.Select(u => u.Id).OrderBy(id => id));

    private static string BaslikDuzenle(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "Avantajlı";

        var cleaned = text.Replace('-', ' ').Trim();
        return TurkishCulture.TextInfo.ToTitleCase(cleaned.ToLower(TurkishCulture));
    }

    private static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
