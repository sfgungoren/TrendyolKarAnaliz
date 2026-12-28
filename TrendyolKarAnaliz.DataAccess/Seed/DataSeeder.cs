using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.DataAccess.Seed;

/// <summary>
/// SQLite veritabanını oluşturan ve CSV tarifeleri ile örnek verileri idempotent olarak yükleyen sınıf.
/// </summary>
public static class DataSeeder
{
    private const string CommissionCsvFileName = "commission_rates.csv";
    private const string CargoCsvFileName = "cargo_rates.csv";
    private const string CargoBaremCsvFileName = "cargo_barem_rates.csv";

    /// <summary>
    /// Veritabanı yoksa oluşturur ve tarife + satıcı ayarlarını idempotent olarak yükler.
    /// Canlı Trendyol API modu aktifse (appsettings.Local.json -> CanliApiModu=true) demo ürün/sipariş eklemez.
    /// </summary>
    public static async Task SeedAsync(
        AppDbContext context,
        string? seedDataDirectory = null,
        CancellationToken cancellationToken = default,
        bool? demoVerisiYukle = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        await context.Database.EnsureCreatedAsync(cancellationToken);

        var seedDir = ResolveSeedDataDirectory(seedDataDirectory);

        await SeedKomisyonTarifeleriAsync(context, Path.Combine(seedDir, CommissionCsvFileName), cancellationToken);
        await SeedKargoTarifeleriAsync(context, Path.Combine(seedDir, CargoCsvFileName), cancellationToken);
        await SeedKargoBaremTarifeleriAsync(context, Path.Combine(seedDir, CargoBaremCsvFileName), cancellationToken);
        await SeedSaticiAyarlariAsync(context, cancellationToken);

        var demoYuklensinMi = demoVerisiYukle ?? !CanliApiModuAktifMi();
        if (!demoYuklensinMi)
            return;

        await SeedOrnekUrunlerAsync(context, cancellationToken);
        await SeedOrnekSiparisHakedisleriAsync(context, cancellationToken);
    }

    private static bool CanliApiModuAktifMi()
    {
        foreach (var baslangic in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var current = new DirectoryInfo(baslangic);
            for (var seviye = 0; seviye < 6 && current is not null; seviye++)
            {
                var configYolu = Path.Combine(current.FullName, "appsettings.Local.json");
                if (File.Exists(configYolu))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(configYolu, Encoding.UTF8));
                        if (doc.RootElement.TryGetProperty("CanliApiModu", out var prop) &&
                            prop.ValueKind == JsonValueKind.True)
                        {
                            return true;
                        }
                    }
                    catch
                    {
                        return false;
                    }
                    return false;
                }
                current = current.Parent;
            }
        }
        return false;
    }

    /// <summary>
    /// Senkron kullanım (WinForms başlangıç akışı vb.) için yardımcı sarmalayıcı.
    /// </summary>
    public static void Seed(AppDbContext context, string? seedDataDirectory = null)
    {
        SeedAsync(context, seedDataDirectory).GetAwaiter().GetResult();
    }

    private static string ResolveSeedDataDirectory(string? explicitDirectory)
    {
        if (!string.IsNullOrWhiteSpace(explicitDirectory) && Directory.Exists(explicitDirectory))
            return explicitDirectory;

        var baseDirCandidate = Path.Combine(AppContext.BaseDirectory, "SeedData");
        if (Directory.Exists(baseDirCandidate))
            return baseDirCandidate;

        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "SeedData");
            if (Directory.Exists(candidate))
                return candidate;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"SeedData klasörü bulunamadı. Kontrol edilen başlangıç dizini: '{baseDirCandidate}'.");
    }

    private static async Task SeedKomisyonTarifeleriAsync(
        AppDbContext context,
        string csvPath,
        CancellationToken cancellationToken)
    {
        if (await context.KomisyonTarifeleri.AnyAsync(cancellationToken))
            return;

        if (!File.Exists(csvPath))
            throw new FileNotFoundException("Komisyon tarifeleri CSV dosyası bulunamadı.", csvPath);

        var rows = ReadCsvRows(csvPath);
        if (rows.Count <= 1)
            return;

        var headerMap = BuildHeaderMap(rows[0]);
        var entities = new List<KomisyonTarifesi>(rows.Count - 1);

        for (var i = 1; i < rows.Count; i++)
        {
            var fields = rows[i];
            if (fields.Count == 0 || fields.All(string.IsNullOrWhiteSpace))
                continue;

            var kategori = GetField(fields, headerMap, "category");
            if (string.IsNullOrWhiteSpace(kategori))
                continue;

            var bazKomisyon = ParseNullablePercent(GetField(fields, headerMap, "base_commission_pct"));
            if (!bazKomisyon.HasValue)
                continue;

            var odemeVade = ParsePaymentTermDays(GetField(fields, headerMap, "payment_term_days"));
            var rawMarka = GetField(fields, headerMap, "brand_name");
            var markaAdi = string.IsNullOrWhiteSpace(rawMarka) || rawMarka.Trim() == "-"
                ? null
                : rawMarka.Trim();

            entities.Add(new KomisyonTarifesi
            {
                Kategori = kategori,
                AltKategori = NullIfEmpty(GetField(fields, headerMap, "subcategory")),
                UrunGrubu = NullIfEmpty(GetField(fields, headerMap, "product_group")),
                OdemeVadeGunu = odemeVade,
                BazKomisyonOrani = bazKomisyon.Value,
                Seviye5Orani = ParseNullablePercent(GetField(fields, headerMap, "seviye5_pct")),
                Seviye4Orani = ParseNullablePercent(GetField(fields, headerMap, "seviye4_pct")),
                Seviye3Orani = ParseNullablePercent(GetField(fields, headerMap, "seviye3_pct")),
                KadinGirisimciOrani = ParseNullablePercent(GetField(fields, headerMap, "kadin_girisimci_pct")),
                LokasyonBazliOrani = ParseNullablePercent(GetField(fields, headerMap, "location_based_pct")),
                MarkaAdi = markaAdi,
                MarkaKomisyonOrani = ParseNullablePercent(GetField(fields, headerMap, "brand_commission_pct"))
            });
        }

        await context.KomisyonTarifeleri.AddRangeAsync(entities, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedKargoTarifeleriAsync(
        AppDbContext context,
        string csvPath,
        CancellationToken cancellationToken)
    {
        if (await context.KargoTarifeleri.AnyAsync(cancellationToken))
            return;

        if (!File.Exists(csvPath))
            throw new FileNotFoundException("Kargo tarifeleri CSV dosyası bulunamadı.", csvPath);

        var rows = ReadCsvRows(csvPath);
        if (rows.Count <= 1)
            return;

        var headers = rows[0];
        var carriers = new List<(int ColumnIndex, string CarrierName)>();

        for (var col = 1; col < headers.Count; col++)
        {
            var rawCarrier = headers[col].Trim();
            if (string.IsNullOrWhiteSpace(rawCarrier))
                continue;

            var normalizedCarrier = NormalizeCarrierName(rawCarrier);
            carriers.Add((col, normalizedCarrier));
        }

        var entities = new List<KargoTarifesi>(rows.Count * carriers.Count);

        for (var i = 1; i < rows.Count; i++)
        {
            var fields = rows[i];
            if (fields.Count == 0 || string.IsNullOrWhiteSpace(fields[0]))
                continue;

            if (!int.TryParse(fields[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var desi) || desi < 0)
                continue;

            foreach (var (colIndex, carrierName) in carriers)
            {
                if (colIndex >= fields.Count)
                    continue;

                var priceText = fields[colIndex].Trim();
                if (string.IsNullOrWhiteSpace(priceText))
                    continue;

                if (decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price >= 0)
                {
                    entities.Add(new KargoTarifesi
                    {
                        KargoFirmasi = carrierName,
                        Desi = desi,
                        KdvHaricFiyat = price
                    });
                }
            }
        }

        await context.KargoTarifeleri.AddRangeAsync(entities, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedKargoBaremTarifeleriAsync(
        AppDbContext context,
        string csvPath,
        CancellationToken cancellationToken)
    {
        if (await context.KargoBaremTarifeleri.AnyAsync(cancellationToken))
            return;

        if (!File.Exists(csvPath))
            throw new FileNotFoundException("Kargo barem tarifeleri CSV dosyası bulunamadı.", csvPath);

        var rows = ReadCsvRows(csvPath);
        if (rows.Count <= 1)
            return;

        var headerMap = BuildHeaderMap(rows[0]);
        var entities = new List<KargoBaremTarifesi>(rows.Count - 1);

        for (var i = 1; i < rows.Count; i++)
        {
            var fields = rows[i];
            if (fields.Count == 0 || fields.All(string.IsNullOrWhiteSpace))
                continue;

            var carrier = NormalizeCarrierName(GetField(fields, headerMap, "carrier_name"));
            var bracket = GetField(fields, headerMap, "order_total_bracket");
            var performance = GetField(fields, headerMap, "delivery_performance");
            var priceText = GetField(fields, headerMap, "price_excl_vat_tl");

            if (string.IsNullOrWhiteSpace(carrier) ||
                string.IsNullOrWhiteSpace(bracket) ||
                string.IsNullOrWhiteSpace(performance))
            {
                continue;
            }

            if (decimal.TryParse(priceText.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price >= 0)
            {
                entities.Add(new KargoBaremTarifesi
                {
                    KargoFirmasi = carrier,
                    TutarAraligi = bracket.Trim(),
                    TeslimatPerformansi = performance.Trim(),
                    KdvHaricFiyat = price
                });
            }
        }

        await context.KargoBaremTarifeleri.AddRangeAsync(entities, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedSaticiAyarlariAsync(
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.SaticiAyarlari.AnyAsync(cancellationToken))
            return;

        var varsayilanAyar = new SaticiAyarlari
        {
            SirketAdi = "Anadolu Dijital Ticaret Ltd. Şti.",
            SaticiSeviyesi = SaticiSeviyesi.Seviye3,
            KadinGirisimciMi = false,
            LokasyonBazliMi = false,
            VarsayilanKargoFirmasi = "TEX",
            PlatformHizmetBedeli = 10.19m,
            KdvMahsuplasmaOrani = 2.50m,
            IadeRiskiOrani = 3.50m
        };

        await context.SaticiAyarlari.AddAsync(varsayilanAyar, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedOrnekUrunlerAsync(
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.Urunler.AnyAsync(cancellationToken))
            return;

        var urunler = new List<Urun>
        {
            // Düşük fiyatlı / yüksek kargo oranlı ürünler (Set Öneri Motoru için ideal adaylar)
            new()
            {
                TrendyolSku = "TR-EV-001",
                Baslik = "Mikrofiber Temizlik Bezi 3'lü Paket (40x40 cm)",
                Kategori = "Ev",
                AltKategori = "Ev Gereçleri",
                UrunGrubu = "Temizlik Gereçleri",
                Marka = "EvPlus",
                MaliyetFiyati = 42.00m,
                SatisFiyati = 119.90m,
                StokAdedi = 185,
                Desi = 1.0m,
                Etiketler = "temizlik,mutfak,mikrofiber,ev,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-EV-002",
                Baslik = "Kapaklı Silikon Buz Kalıbı 15 Bölmeli",
                Kategori = "Ev",
                AltKategori = "Sofra & Mutfak",
                UrunGrubu = "Mutfak Gereçleri",
                Marka = "EvPlus",
                MaliyetFiyati = 36.50m,
                SatisFiyati = 109.90m,
                StokAdedi = 140,
                Desi = 1.0m,
                Etiketler = "mutfak,silikon,buz-kalibi,ev,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-EV-003",
                Baslik = "Bambu Mutfak Kaşık ve Spatula Seti 5 Parça",
                Kategori = "Ev",
                AltKategori = "Sofra & Mutfak",
                UrunGrubu = "Mutfak Gereçleri",
                Marka = "BambuHome",
                MaliyetFiyati = 98.00m,
                SatisFiyati = 259.90m,
                StokAdedi = 74,
                Desi = 2.0m,
                Etiketler = "mutfak,bambu,spatula,ev,hediyelik"
            },
            new()
            {
                TrendyolSku = "TR-EV-004",
                Baslik = "Minimalist Seramik Dekoratif Vazo 22 cm",
                Kategori = "Ev",
                AltKategori = "Ev Dekorasyon",
                UrunGrubu = "Dekoratif Kutu, Kapı Süsü, Kitap Tutucu, Magnet, Masa Saati, Vazo",
                Marka = "AtölyeLina",
                MaliyetFiyati = 145.00m,
                SatisFiyati = 389.00m,
                StokAdedi = 42,
                Desi = 3.5m,
                Etiketler = "dekorasyon,vazo,seramik,salon,hediyelik"
            },
            new()
            {
                TrendyolSku = "TR-EV-005",
                Baslik = "%100 Pamuklu 2'li Banyo Havlu Seti (70x140 cm)",
                Kategori = "Ev",
                AltKategori = "Banyo",
                UrunGrubu = "Banyo Tekstili",
                Marka = "DenizliLoom",
                MaliyetFiyati = 195.00m,
                SatisFiyati = 479.90m,
                StokAdedi = 65,
                Desi = 3.0m,
                Etiketler = "banyo,havlu,pamuk,ev-tekstili"
            },
            new()
            {
                TrendyolSku = "TR-AKS-001",
                Baslik = "316L Çelik Zirkon Taşlı Minimal Kolye",
                Kategori = "Aksesuar",
                AltKategori = "Takı",
                UrunGrubu = "Çelik Kolye",
                Marka = "LuminaTakı",
                MaliyetFiyati = 44.00m,
                SatisFiyati = 139.90m,
                StokAdedi = 210,
                Desi = 0.5m,
                Etiketler = "taki,celik,kolye,hediyelik,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-AKS-002",
                Baslik = "316L Çelik Gold Kelepçe Bileklik (Kararmaz)",
                Kategori = "Aksesuar",
                AltKategori = "Takı",
                UrunGrubu = "Çelik Bileklik",
                Marka = "LuminaTakı",
                MaliyetFiyati = 52.00m,
                SatisFiyati = 169.90m,
                StokAdedi = 160,
                Desi = 0.5m,
                Etiketler = "taki,celik,bileklik,hediyelik,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-AKS-003",
                Baslik = "UV400 Polarize Unisex Güneş Gözlüğü Siyah",
                Kategori = "Aksesuar",
                AltKategori = "Gözlük",
                UrunGrubu = "Güneş Gözlüğü",
                Marka = "Solera",
                MaliyetFiyati = 112.00m,
                SatisFiyati = 349.90m,
                StokAdedi = 88,
                Desi = 1.0m,
                Etiketler = "gozluk,aksesuar,yaz,unisex"
            },
            new()
            {
                TrendyolSku = "TR-GIY-001",
                Baslik = "Oversize %100 Pamuk Basic Tişört Antrasit",
                Kategori = "Giyim",
                AltKategori = "Giyim",
                UrunGrubu = "Üst Giyim",
                Marka = "ModaKuzey",
                MaliyetFiyati = 118.00m,
                SatisFiyati = 299.90m,
                StokAdedi = 130,
                Desi = 1.0m,
                Etiketler = "giyim,tisort,pamuk,basic,unisex"
            },
            new()
            {
                TrendyolSku = "TR-GIY-002",
                Baslik = "3'lü Bambu Dikişsiz Soket Çorap Paketi",
                Kategori = "Giyim",
                AltKategori = "Giyim",
                UrunGrubu = "İç Giyim",
                Marka = "ModaKuzey",
                MaliyetFiyati = 35.00m,
                SatisFiyati = 99.90m,
                StokAdedi = 310,
                Desi = 0.5m,
                Etiketler = "giyim,corap,bambu,basic,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-KOZ-001",
                Baslik = "Hyaluronik Asit & B5 Nemlendirici Yüz Serumu 30 ml",
                Kategori = "Kozmetik & Kişisel B",
                AltKategori = "aKkıomzmetik",
                UrunGrubu = "Cilt Bakım",
                Marka = "DermaNatura",
                MaliyetFiyati = 96.00m,
                SatisFiyati = 319.90m,
                StokAdedi = 95,
                Desi = 1.0m,
                Etiketler = "kozmetik,cilt-bakim,serum,nemlendirici"
            },
            new()
            {
                TrendyolSku = "TR-KOZ-002",
                Baslik = "Doğal Kabak Lifli Eşek Sütlü El Yapımı Sabun",
                Kategori = "Kozmetik & Kişisel B",
                AltKategori = "aKkıimşisel Bakım",
                UrunGrubu = "Banyo & Duş Ürünleri",
                Marka = "DermaNatura",
                MaliyetFiyati = 28.00m,
                SatisFiyati = 89.90m,
                StokAdedi = 240,
                Desi = 1.0m,
                Etiketler = "kozmetik,sabun,banyo,cilt-bakim,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-ELK-001",
                Baslik = "Type-C 65W Örgülü Hızlı Şarj Kablosu 2 Metre",
                Kategori = "Elektronik",
                AltKategori = "Elektronik Aksesuarl",
                UrunGrubu = "Telefon Aksesuarları",
                Marka = "VoltPro",
                MaliyetFiyati = 56.00m,
                SatisFiyati = 159.90m,
                StokAdedi = 190,
                Desi = 1.0m,
                Etiketler = "elektronik,sarj-kablosu,type-c,aksesuar,set-adayi"
            },
            new()
            {
                TrendyolSku = "TR-SUP-001",
                Baslik = "Kolombiya Çekirdek Filtre Kahve Orta Kavrum 250g",
                Kategori = "Süpermarket",
                AltKategori = "Gıda & İçecek",
                UrunGrubu = "Filtre ve Çekirdek Kahve",
                Marka = "RoastAnatolia",
                MaliyetFiyati = 104.00m,
                SatisFiyati = 239.90m,
                StokAdedi = 115,
                Desi = 1.0m,
                Etiketler = "kahve,filtre-kahve,gida,icecek"
            },
            new()
            {
                TrendyolSku = "TR-SPR-001",
                Baslik = "Kaymaz TPE Yoga ve Pilates Matı 6mm Taşıma Askılı",
                Kategori = "Spor",
                AltKategori = "Spor Ekipmanları",
                UrunGrubu = "Fitness & Kondisyon",
                Marka = "FitLine",
                MaliyetFiyati = 215.00m,
                SatisFiyati = 529.90m,
                StokAdedi = 54,
                Desi = 5.0m,
                Etiketler = "spor,yoga,pilates,mat,fitness"
            }
        };

        await context.Urunler.AddRangeAsync(urunler, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedOrnekSiparisHakedisleriAsync(
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        if (await context.SiparisHakedisleri.AnyAsync(cancellationToken))
            return;

        var urunler = await context.Urunler
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

        if (urunler.Count == 0)
            return;

        var bugun = DateTime.Today;
        var kargoFirmalari = new[] { "TEX", "Aras", "Yurtiçi (YK)", "Sürat", "Kolay Gelsin", "PTT" };

        // 25 adet geçmiş sipariş + hakediş kaydı:
        // - 11 adet Mutabık (ödemesi yatmış, bazılarında ufak kesinti farkı var)
        // - 6 adet Vadesi Geçmiş / Geciken (TeslimEdildi, BeklenenOdemeTarihi < bugün, MutabikMi = false)
        // - 5 adet Bekleyen (vadesi henüz gelmemiş TeslimEdildi / Kargoda / Hazirlaniyor)
        // - 2 adet İade Edildi
        // - 1 adet İptal
        var senaryolar = new (
            int UrunIndex,
            int GunOnce,
            int VadeGunu,
            SiparisDurumu Durum,
            bool Zamaninda,
            int KargoIndex,
            bool Mutabik,
            decimal FarkTutari)[]
        {
            // --- Mutabık (ödemesi alınmış) 11 kayıt ---
            (0,  58, 28, SiparisDurumu.TeslimEdildi, true,  0, true,  0.00m),
            (2,  55, 28, SiparisDurumu.TeslimEdildi, true,  1, true,  0.00m),
            (3,  52, 28, SiparisDurumu.TeslimEdildi, true,  2, true, -2.40m),
            (4,  49, 28, SiparisDurumu.TeslimEdildi, true,  0, true,  0.00m),
            (5,  46, 28, SiparisDurumu.TeslimEdildi, false, 3, true, -1.85m),
            (7,  44, 28, SiparisDurumu.TeslimEdildi, true,  4, true,  0.00m),
            (8,  41, 28, SiparisDurumu.TeslimEdildi, true,  0, true,  0.00m),
            (10, 39, 28, SiparisDurumu.TeslimEdildi, true,  1, true,  0.00m),
            (12, 37, 21, SiparisDurumu.TeslimEdildi, true,  5, true,  0.00m),
            (13, 35, 28, SiparisDurumu.TeslimEdildi, true,  0, true,  0.50m),
            (14, 33, 28, SiparisDurumu.TeslimEdildi, true,  2, true,  0.00m),

            // --- Vadesi Geçmiş (ödemesi henüz mutabık olmamış) 6 kayıt ---
            (1,  36, 28, SiparisDurumu.TeslimEdildi, true,  0, false, 0.00m),
            (6,  34, 28, SiparisDurumu.TeslimEdildi, false, 1, false, 0.00m),
            (9,  32, 28, SiparisDurumu.TeslimEdildi, true,  3, false, 0.00m),
            (11, 31, 28, SiparisDurumu.TeslimEdildi, true,  0, false, 0.00m),
            (12, 26, 21, SiparisDurumu.TeslimEdildi, true,  4, false, 0.00m),
            (3,  30, 28, SiparisDurumu.TeslimEdildi, false, 2, false, 0.00m),

            // --- Bekleyen (vadesi henüz gelmemiş) 5 kayıt ---
            (4,  18, 28, SiparisDurumu.TeslimEdildi, true,  0, false, 0.00m),
            (7,  14, 28, SiparisDurumu.TeslimEdildi, true,  1, false, 0.00m),
            (14,  9, 28, SiparisDurumu.TeslimEdildi, true,  2, false, 0.00m),
            (8,   3, 28, SiparisDurumu.Kargoda,      true,  0, false, 0.00m),
            (10,  1, 28, SiparisDurumu.Hazirlaniyor, true,  4, false, 0.00m),

            // --- İade & İptal 3 kayıt ---
            (5,  22, 28, SiparisDurumu.IadeEdildi,   true,  0, false, 0.00m),
            (9,  16, 28, SiparisDurumu.IadeEdildi,   false, 3, false, 0.00m),
            (1,   5, 28, SiparisDurumu.Iptal,        true,  5, false, 0.00m)
        };

        var siparisler = new List<SiparisHakedis>(senaryolar.Length);

        for (var idx = 0; idx < senaryolar.Length; idx++)
        {
            var s = senaryolar[idx];
            var urun = urunler[s.UrunIndex % urunler.Count];
            var siparisTarihi = bugun.AddDays(-s.GunOnce).AddHours(10 + (idx % 9));
            var beklenenOdemeTarihi = siparisTarihi.Date.AddDays(s.VadeGunu);
            var kargoFirmasi = kargoFirmalari[s.KargoIndex % kargoFirmalari.Length];

            // Yaklaşık gerçekçi kargo & komisyon kestirimi (gerçek hesaplama Faz 2 ProfitEngine'de yapılacak)
            var yaklasikKomisyonOrani = urun.Kategori == "Elektronik" ? 0.14m : 0.20m;
            var yaklasikKomisyon = Math.Round(urun.SatisFiyati * yaklasikKomisyonOrani, 2);
            var yaklasikKargoKdvDahil = urun.SatisFiyati < 200m
                ? (s.Zamaninda ? 54.00m : 92.00m)
                : (urun.SatisFiyati < 350m
                    ? (s.Zamaninda ? 92.00m : 108.00m)
                    : Math.Round((85.00m + (urun.Desi * 12.00m)) * 1.20m, 2));
            const decimal platformBedeli = 10.19m;

            decimal beklenenHakedis;
            decimal tahminiNetKar;

            if (s.Durum == SiparisDurumu.Iptal)
            {
                beklenenHakedis = 0m;
                tahminiNetKar = 0m;
            }
            else if (s.Durum == SiparisDurumu.IadeEdildi)
            {
                // İadede gidiş-dönüş kargo satıcıya yansır
                beklenenHakedis = -Math.Round(yaklasikKargoKdvDahil, 2);
                tahminiNetKar = -Math.Round(yaklasikKargoKdvDahil * 1.5m, 2);
            }
            else
            {
                beklenenHakedis = Math.Round(
                    urun.SatisFiyati - yaklasikKomisyon - yaklasikKargoKdvDahil - platformBedeli, 2);
                var stopaj = Math.Round((urun.SatisFiyati / 1.20m) * 0.01m, 2);
                tahminiNetKar = Math.Round(beklenenHakedis - urun.MaliyetFiyati - stopaj, 2);
            }

            decimal? gerceklesenHakedis = s.Mutabik
                ? Math.Round(beklenenHakedis + s.FarkTutari, 2)
                : null;

            DateTime? odemeTarihi = s.Mutabik
                ? beklenenOdemeTarihi.AddDays(idx % 2)
                : null;

            siparisler.Add(new SiparisHakedis
            {
                TrendyolSiparisNo = $"TY-{siparisTarihi:yyyyMMdd}-{1001 + idx}",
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
                GerceklesenHakedisTutari = gerceklesenHakedis,
                OdemeTarihi = odemeTarihi,
                MutabikMi = s.Mutabik
            });
        }

        await context.SiparisHakedisleri.AddRangeAsync(siparisler, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Kargo firma adını barem tablosu ile birebir eşleşecek şekilde normalize eder.
    /// Örn: "Yurtiçi" -> "Yurtiçi (YK)".
    /// </summary>
    public static string NormalizeCarrierName(string carrierName)
    {
        var trimmed = carrierName.Trim();
        return string.Equals(trimmed, "Yurtiçi", StringComparison.OrdinalIgnoreCase)
            ? "Yurtiçi (YK)"
            : trimmed;
    }

    private static Dictionary<string, int> BuildHeaderMap(List<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Count; i++)
        {
            var key = headers[i].Trim().TrimStart('\uFEFF');
            if (!string.IsNullOrEmpty(key) && !map.ContainsKey(key))
            {
                map[key] = i;
            }
        }
        return map;
    }

    private static string GetField(List<string> fields, Dictionary<string, int> headerMap, string columnName)
    {
        if (!headerMap.TryGetValue(columnName, out var index) || index >= fields.Count)
            return string.Empty;
        return fields[index].Trim();
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int ParsePaymentTermDays(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return 28;

        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
            return parsed;

        // PDF kaynaklı bozuk hücreler (örn: "a2l8zemeleri" -> 28, "ı2m1, Motosiklet E" -> 21) için rakam kurtarma
        var digitsOnly = new string(raw.Where(char.IsDigit).ToArray());
        if (int.TryParse(digitsOnly, NumberStyles.Integer, CultureInfo.InvariantCulture, out var recovered) && recovered is >= 0 and <= 365)
            return recovered;

        return 28;
    }

    private static decimal? ParseNullablePercent(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "-")
            return null;

        if (decimal.TryParse(raw.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) &&
            parsed is >= 0m and <= 100m)
        {
            return parsed;
        }

        // PDF kaynaklı bozuk hücreler (örn: "k1ip4m.0a0nları, Motos" -> 14.00) için sayı kurtarma
        var cleaned = new StringBuilder(raw.Length);
        var hasDot = false;
        foreach (var ch in raw)
        {
            if (char.IsDigit(ch))
            {
                cleaned.Append(ch);
            }
            else if (ch == '.' && !hasDot)
            {
                cleaned.Append(ch);
                hasDot = true;
            }
        }

        if (cleaned.Length > 0 &&
            decimal.TryParse(cleaned.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var recovered) &&
            recovered is >= 0m and <= 100m)
        {
            return recovered;
        }

        return null;
    }

    /// <summary>
    /// RFC 4180 uyumlu UTF-8 CSV okuyucu (tırnaklı alanlar ve alan içi virgülleri destekler).
    /// </summary>
    private static List<List<string>> ReadCsvRows(string filePath)
    {
        var content = File.ReadAllText(filePath, Encoding.UTF8);
        var rows = new List<List<string>>();
        var currentRow = new List<string>();
        var currentField = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < content.Length; i++)
        {
            var ch = content[i];

            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    currentField.Append(ch);
                }
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (ch == '\r')
                {
                    // CRLF çiftini atla
                    if (i + 1 < content.Length && content[i + 1] == '\n')
                        i++;

                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    rows.Add(currentRow);
                    currentRow = [];
                }
                else if (ch == '\n')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    rows.Add(currentRow);
                    currentRow = [];
                }
                else
                {
                    currentField.Append(ch);
                }
            }
        }

        if (currentField.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(currentField.ToString());
            rows.Add(currentRow);
        }

        return rows;
    }
}
