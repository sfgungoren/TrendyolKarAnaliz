using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Business.Services.AI;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.Business.Services.Trendyol;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Tests;

public class TrendyolApiVeXmlTestleri
{
    private sealed class MockHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    [Fact]
    public async Task BaglantiTestEt_BasicAuthVeSelfIntegrationUserAgentGonderir()
    {
        string? auth = null;
        string? userAgent = null;
        string? url = null;

        using var http = new HttpClient(new MockHttpHandler(req =>
        {
            auth = req.Headers.Authorization?.ToString();
            userAgent = req.Headers.UserAgent.ToString();
            url = req.RequestUri?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"totalElements":12}""", Encoding.UTF8, "application/json")
            };
        }));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        var (ok, mesaj) = await api.BaglantiTestEtAsync("987654", "apiKey1", "apiSecret1");

        var beklenenBasic = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("apiKey1:apiSecret1"));
        Assert.True(ok);
        Assert.Contains("12", mesaj);
        Assert.Equal(beklenenBasic, auth);
        Assert.Equal("987654 - SelfIntegration", userAgent);
        Assert.StartsWith(TrendyolApiServisi.BaseUrl, url);
    }

    [Fact]
    public async Task SiparisleriCek_OtuzBesGunlukAraligiOnBesGunlukUcDilimeBoler()
    {
        var istekSayisi = 0;
        using var http = new HttpClient(new MockHttpHandler(_ =>
        {
            istekSayisi++;
            const string bos = """{"totalPages":1,"content":[]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(bos, Encoding.UTF8, "application/json")
            };
        }));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        await api.SiparisleriCekAsync("12345", "k", "s", DateTime.Today.AddDays(-34), DateTime.Today);

        Assert.Equal(3, istekSayisi);
    }

    [Fact]
    public async Task HakedisleriCek_SaleVeReturnIcinAyriIstekAtipTekListedeBirlestirir()
    {
        var gorulenUrller = new List<string>();
        using var http = new HttpClient(new MockHttpHandler(req =>
        {
            var u = req.RequestUri!.ToString();
            gorulenUrller.Add(u);

            if (u.Contains("transactionType=Sale"))
            {
                const string saleJson = """{"totalPages":1,"content":[{"orderNumber":"ORD-1","transactionType":"Sale","credit":250.00,"debt":0,"commissionRate":18.0,"transactionDate":1765000000000}]}""";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(saleJson, Encoding.UTF8, "application/json") };
            }
            if (u.Contains("transactionType=Return"))
            {
                const string returnJson = """{"totalPages":1,"content":[{"orderNumber":"ORD-1","transactionType":"Return","credit":0,"debt":25.00,"transactionDate":1765100000000}]}""";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(returnJson, Encoding.UTF8, "application/json") };
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("invalid.transactionType") };
        }));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        var liste = await api.HakedisleriCekAsync("12345", "k", "s", DateTime.Today.AddDays(-5), DateTime.Today);

        Assert.Equal(2, gorulenUrller.Count);
        Assert.Contains(gorulenUrller, u => u.Contains("transactionType=Sale"));
        Assert.Contains(gorulenUrller, u => u.Contains("transactionType=Return"));
        Assert.DoesNotContain(gorulenUrller, u => u.Contains("Sale,Return"));
        Assert.Equal(2, liste.Count);
        Assert.Equal(225.00m, liste.Sum(x => x.NetTutar));
    }

    [Fact]
    public async Task TrendyolApi_Http401YetkiHatasinda_TrendyolApiExceptionFirlatir()
    {
        using var http = new HttpClient(new MockHttpHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        var ex = await Assert.ThrowsAsync<TrendyolApiException>(() => api.BaglantiTestEtAsync("123", "k", "s"));

        Assert.True(ex.YetkiHatasiMi);
        Assert.Equal(401, ex.HttpDurumKodu);
    }

    [Fact]
    public async Task TrendyolApi_Http426UpgradeRequired_AnlasilirTurkceMesajVeTamGovdeDondurur()
    {
        const string uzunJson = """{"errors":[{"key":"api.upgrade.required","message":"Bu endpoint, platform sürüm yükseltmesi nedeniyle yeni versiyona taşınmıştır ve artık desteklenmemektedir."}]}""";
        using var http = new HttpClient(new MockHttpHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.UpgradeRequired)
            {
                Content = new StringContent(uzunJson, Encoding.UTF8, "application/json")
            }));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        var ex = await Assert.ThrowsAsync<TrendyolApiException>(() => api.BaglantiTestEtAsync("123", "k", "s"));

        Assert.Equal(426, ex.HttpDurumKodu);
        Assert.Contains("Trendyol bu ürün endpoint sürümünü güncellediği için HTTP 426 döndü; kayıtlı yerel ürünler korundu.", ex.Message);
        Assert.Contains("artık desteklenmemektedir", ex.Message);
    }

    [Fact]
    public async Task TrendyolApi_Http429OtomatikTekrarDener_UcDenemeSonrasiHataFirlatir()
    {
        // Senaryo A: 2 kez 429, 3. denemede 200 -> başarıyla kurtarır
        var denemeA = 0;
        using var httpA = new HttpClient(new MockHttpHandler(_ =>
        {
            denemeA++;
            if (denemeA <= 2)
            {
                var r = new HttpResponseMessage((HttpStatusCode)429);
                r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMilliseconds(5));
                return r;
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"totalElements":1}""", Encoding.UTF8, "application/json")
            };
        }));

        var apiA = new TrendyolApiServisi(httpA, rateLimitBeklemeMs: 0, retryBeklemeSaniyeleri: [0, 0, 0]);
        var (okA, _) = await apiA.BaglantiTestEtAsync("123", "k", "s");
        Assert.True(okA);
        Assert.Equal(3, denemeA);

        // Senaryo B: Sürekli 429 -> 1 ilk istek + 3 tekrar = 4 toplam deneme sonrası TrendyolApiException
        var denemeB = 0;
        using var httpB = new HttpClient(new MockHttpHandler(_ =>
        {
            denemeB++;
            return new HttpResponseMessage((HttpStatusCode)429);
        }));

        var apiB = new TrendyolApiServisi(httpB, rateLimitBeklemeMs: 0, retryBeklemeSaniyeleri: [0, 0, 0]);
        var exB = await Assert.ThrowsAsync<TrendyolApiException>(() => apiB.BaglantiTestEtAsync("123", "k", "s"));

        Assert.True(exB.RateLimitMi);
        Assert.Equal(4, denemeB);
    }

    [Fact]
    public async Task CanliSenkronizasyon_DemoVerileriTemizler_TarifeTablolariniKorur_HatadaVeriSilmez()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);

        var hataModu = true;
        var canliModKaydedildi = false;

        using var http = new HttpClient(new MockHttpHandler(req =>
        {
            if (hataModu)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);

            var u = req.RequestUri!.ToString();
            if (u.Contains("/product/sellers/"))
            {
                const string p = """
                {"totalElements":2,"totalPages":1,"content":[
                  {"title":"Canlı Ürün 1","category":{"id":1,"name":"Ev"},"brand":{"id":1,"name":"X"},"variants":[{"stockCode":"REAL-01","barcode":"BAR-01","commission":19.5,"stock":{"quantity":10},"price":{"salePrice":320.00},"archived":false}]},
                  {"title":"Canlı Ürün 2","category":{"id":2,"name":"Aksesuar"},"brand":{"id":2,"name":"Y"},"variants":[{"stockCode":"","barcode":"BAR-02","commission":21.0,"stock":{"quantity":0},"price":{"salePrice":180.00},"archived":false}]}
                ]}
                """;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(p, Encoding.UTF8, "application/json") };
            }
            if (u.Contains("/order/sellers/"))
            {
                const string o = """
                {"totalPages":1,"content":[
                  {"orderNumber":"REAL-ORD-1","orderDate":1765000000000,"shipmentPackageStatus":"Delivered","cargoProviderName":"TEX","totalPrice":320.00,"lines":[{"merchantSku":"REAL-01","productName":"Canlı Ürün 1","price":320.00,"dimensionalWeight":2}]},
                  {"orderNumber":"REAL-ORD-2","orderDate":1765000000000,"shipmentPackageStatus":"Delivered","cargoProviderName":"TEX","totalPrice":180.00,"lines":[{"merchantSku":"","barcode":"BAR-02","productName":"Canlı Ürün 2","price":180.00,"dimensionalWeight":1}]}
                ]}
                """;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(o, Encoding.UTF8, "application/json") };
            }
            if (u.Contains("transactionType=Sale"))
            {
                const string s = """{"totalPages":1,"content":[{"orderNumber":"REAL-ORD-1","transactionType":"Sale","credit":215.00,"debt":0,"commissionRate":19.5,"transactionDate":1765100000000}]}""";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(s, Encoding.UTF8, "application/json") };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"totalPages":1,"content":[]}""", Encoding.UTF8, "application/json") };
        }));

        var api = new TrendyolApiServisi(http, rateLimitBeklemeMs: 0);
        var kayitliCanliMod = false;
        var ent = new TrendyolEntegrasyonServisi(
            db.Context,
            api,
            kar,
            setServisi,
            yapilandirmaOkuyucu: () => new YerelYapilandirmaDto
            {
                TrendyolSupplierId = "111",
                TrendyolApiKey = "k",
                TrendyolApiSecret = "s",
                CanliApiModu = kayitliCanliMod
            },
            canliModKaydedici: c => canliModKaydedildi = c);

        // 1) API hatasında mevcut 15 demo ürün ve 25 sipariş SİLİNMEMELİ
        await Assert.ThrowsAsync<TrendyolApiException>(
            () => ent.VerileriSenkronizeEtAsync(DateTime.Today.AddDays(-7), DateTime.Today));
        Assert.Equal(15, await db.Context.Urunler.CountAsync());
        Assert.Equal(25, await db.Context.SiparisHakedisleri.CountAsync());

        // 2) Başarılı canlı senkronizasyonda demo veriler temizlenip yalnızca gerçek veriler kalmalı, tarifeler korunmalı
        hataModu = false;
        var sonuc = await ent.VerileriSenkronizeEtAsync(DateTime.Today.AddDays(-7), DateTime.Today);

        Assert.True(canliModKaydedildi);
        Assert.Equal(2, await db.Context.Urunler.CountAsync());
        Assert.Equal(2, await db.Context.SiparisHakedisleri.CountAsync());
        Assert.Equal(1, sonuc.MutabikEslesen);
        Assert.Equal(464, await db.Context.KomisyonTarifeleri.CountAsync());
        Assert.Equal(4210, await db.Context.KargoTarifeleri.CountAsync());
        Assert.Equal(28, await db.Context.KargoBaremTarifeleri.CountAsync());
        Assert.Equal(1, await db.Context.SaticiAyarlari.CountAsync());

        // Boş merchantSku dönen sipariş, Product v2'deki barkod (BAR-02) ürünüyle yeni ürün açmadan eşleşmeli
        var bar2Urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "BAR-02");
        var ord2 = await db.Context.SiparisHakedisleri.FirstAsync(s => s.TrendyolSiparisNo == "REAL-ORD-2");
        Assert.Equal(bar2Urun.Id, ord2.UrunId);

        var real1 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "REAL-01");
        Assert.Equal(19.5m, real1.OzelKomisyonOrani);
        Assert.Equal(1m, real1.Desi);

        // 3) Product v2 desi döndürmediği için kullanıcının girdiği desi ve maliyet sonraki senkronizasyonda korunmalı
        kayitliCanliMod = true;
        real1.Desi = 4.5m;
        real1.MaliyetFiyati = 111m;
        await db.Context.SaveChangesAsync();
        await ent.VerileriSenkronizeEtAsync(DateTime.Today.AddDays(-7), DateTime.Today);

        var real1Yeni = await db.Context.Urunler.AsNoTracking().FirstAsync(u => u.TrendyolSku == "REAL-01");
        Assert.Equal(4.5m, real1Yeni.Desi);
        Assert.Equal(111m, real1Yeni.MaliyetFiyati);

        // 4) Yalnızca stoklu ürünler filtresi seçiliyse stok=0 onaylı ürün API ürün adımında atlanır
        var stokluSonuc = await ent.VerileriSenkronizeEtAsync(
            DateTime.Today.AddDays(-7), DateTime.Today, sadeceStokluUrunler: true);
        Assert.Contains("stoklu", stokluSonuc.Mesajlar[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UrunleriCek_ProductV2Yaniti_IcerikVeVaryantAlanlariniDogruCozer()
    {
        string? url = null;
        using var http = new HttpClient(new MockHttpHandler(req =>
        {
            url = req.RequestUri!.ToString();
            const string json = """
            {"totalElements":2,"totalPages":1,"nextPageToken":"T","content":[
              {"productMainId":"ANA-1","title":"Havlu","brand":{"id":1,"name":"MarkaX"},"category":{"id":2,"name":"Ev Tekstili"},"variants":[
                {"barcode":"B1","stockCode":"SKU-1","commission":7.83,"stock":{"quantity":12},"price":{"salePrice":222.50,"listPrice":250},"archived":false},
                {"barcode":"B2","stockCode":"","commission":7.83,"stock":{"lastModifiedDate":null},"price":{"salePrice":199,"listPrice":222},"archived":true},
                {"barcode":"B4","price":{"salePrice":50},"blacklisted":true},
                {"barcode":"B3","stockCode":"FIYATSIZ","stock":{"quantity":3},"archived":false}
              ]},
              {"title":"Varyantsız içerik"}
            ]}
            """;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }));

        var liste = await new TrendyolApiServisi(http, rateLimitBeklemeMs: 0).UrunleriCekAsync("12345", "k", "s");

        Assert.Equal($"{TrendyolApiServisi.BaseUrl}/product/sellers/12345/products/approved?page=0&size=100", url);
        Assert.Equal(3, liste.Count);

        Assert.Equal("SKU-1", liste[0].Sku);
        Assert.Equal("Havlu", liste[0].Baslik);
        Assert.Equal("MarkaX", liste[0].Marka);
        Assert.Equal("Ev Tekstili", liste[0].Kategori);
        Assert.Equal(222.50m, liste[0].SatisFiyati);
        Assert.Equal(12, liste[0].StokAdedi);
        Assert.Equal(7.83m, liste[0].KomisyonOrani);
        Assert.True(liste[0].AktifMi);

        // Stok kodu boşsa barkod kullanılır; stok miktarı gelmezse 0 kabul edilir.
        Assert.Equal("B2", liste[1].Sku);
        Assert.Equal(0, liste[1].StokAdedi);
        Assert.False(liste[1].AktifMi);

        // Kara listedeki ürün satılamadığından pasif işaretlenir.
        Assert.Equal("B4", liste[2].Sku);
        Assert.False(liste[2].AktifMi);
    }

    [Fact]
    public async Task UrunleriCek_OnBinKayitSinirindanSonra_NextPageTokenIleDevamEder()
    {
        var urller = new List<string>();
        using var http = new HttpClient(new MockHttpHandler(req =>
        {
            urller.Add(req.RequestUri!.Query);
            var json = $$"""{"totalPages":102,"nextPageToken":"T{{urller.Count}}","content":[{"title":"U","variants":[{"stockCode":"S{{urller.Count}}","price":{"salePrice":10} } ] } ] }""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }));

        var liste = await new TrendyolApiServisi(http, rateLimitBeklemeMs: 0).UrunleriCekAsync("12345", "k", "s");

        Assert.Equal(102, liste.Count);
        Assert.Equal("?page=99&size=100", urller[99]);
        Assert.Equal("?nextPageToken=T100&size=100", urller[100]);
        Assert.Equal("?nextPageToken=T101&size=100", urller[101]);
    }

    [Fact]
    public async Task XmlSenkronizeEt_StokVeMaliyetGunceller_SifirStoktaSetiPasifeCeker()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);
        var ent = new TrendyolEntegrasyonServisi(db.Context, new TrendyolApiServisi(), kar, setServisi);

        var urun1 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-001");
        var urun2 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-002");
        var tarife = await db.Context.KomisyonTarifeleri.FirstAsync(t => t.Kategori == "Aksesuar");
        var set = await setServisi.SetOlusturAsync(
            new UrunSeti { SetAdi = "XML Test Seti", KomisyonTarifesiId = tarife.Id, SatisFiyati = 289.90m },
            [(urun1.Id, 1), (urun2.Id, 1)]);

        var xmlYolu = Path.Combine(Path.GetTempPath(), $"tedarikci_test_{Guid.NewGuid():N}.xml");
        try
        {
            await File.WriteAllTextAsync(xmlYolu, """
                <Products>
                  <Product><SKU>TR-AKS-001</SKU><Stock>0</Stock><Cost>49.90</Cost></Product>
                  <Product><SKU>TR-AKS-002</SKU><Stock>77</Stock><Cost>58.00</Cost></Product>
                </Products>
                """, Encoding.UTF8);

            var sonuc = await ent.XmlSenkronizeEtAsync(xmlYolu);
            var guncelSet = await setServisi.SetGetirAsync(set.Id);
            var guncelUrun1 = await db.Context.Urunler.FirstAsync(u => u.Id == urun1.Id);

            Assert.Equal(2, sonuc.GuncellenenUrunSayisi);
            Assert.Equal(1, sonuc.StokSifirlananUrunSayisi);
            Assert.Equal(1, sonuc.PasifeCekilenSetSayisi);
            Assert.Equal(49.90m, guncelUrun1.MaliyetFiyati);
            Assert.False(guncelSet!.AktifMi);
        }
        finally
        {
            if (File.Exists(xmlYolu)) File.Delete(xmlYolu);
        }
    }

    [Fact]
    public async Task MevcutUrunlereMagazaVerisiUret_YabanciUrunEklemeden_SiparisSetVeKampanyaUretir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);

        // Kullanıcının 5 gerçek ürünü (bazılarının stoğu 0)
        var gercekUrunler = new List<Urun>
        {
            new() { TrendyolSku = "0001", Baslik = "Gerçek Ürün 1", Kategori = "Bebek", MaliyetFiyati = 80m, SatisFiyati = 249.90m, StokAdedi = 0, Desi = 1m },
            new() { TrendyolSku = "0002", Baslik = "Gerçek Ürün 2", Kategori = "Ev", MaliyetFiyati = 120m, SatisFiyati = 349.90m, StokAdedi = 0, Desi = 2m },
            new() { TrendyolSku = "0003", Baslik = "Gerçek Ürün 3", Kategori = "Aksesuar", MaliyetFiyati = 55m, SatisFiyati = 179.90m, StokAdedi = 0, Desi = 1m },
            new() { TrendyolSku = "0004", Baslik = "Gerçek Ürün 4", Kategori = "Giyim", MaliyetFiyati = 140m, SatisFiyati = 399.90m, StokAdedi = 0, Desi = 2m },
            new() { TrendyolSku = "0005", Baslik = "Gerçek Ürün 5", Kategori = "Kozmetik", MaliyetFiyati = 65m, SatisFiyati = 219.90m, StokAdedi = 0, Desi = 1m }
        };
        await db.Context.Urunler.AddRangeAsync(gercekUrunler);
        await db.Context.SaveChangesAsync();

        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);
        var ent = new TrendyolEntegrasyonServisi(db.Context, new TrendyolApiServisi(), kar, setServisi);

        // Sipariş yokken Dashboard gider dağılımı 0 olmalı (katalog tahmini yok)
        var raporServisi = new RaporServisi(db.Context, kar, new HakedisServisi(db.Context));
        var bosDash = await raporServisi.DashboardOzetiGetirAsync();
        Assert.Equal(0m, bosDash.ToplamCiro);
        Assert.Equal(0m, bosDash.GiderDagilimi.ToplamKomisyon);
        Assert.Equal(0m, bosDash.GiderDagilimi.ToplamKargo);

        // Mevcut 5 ürüne sipariş, set ve kampanya üret
        await ent.MevcutUrunlereMagazaVerisiUretAsync();

        var sonUrunler = await db.Context.Urunler.AsNoTracking().ToListAsync();
        Assert.Equal(5, sonUrunler.Count);
        Assert.All(sonUrunler, u => Assert.True(u.StokAdedi > 0));
        Assert.Contains(sonUrunler, u => u.StokAdedi == 4);

        Assert.Equal(25, await db.Context.SiparisHakedisleri.CountAsync());
        Assert.Equal(4, await db.Context.UrunSetleri.CountAsync(s => s.AktifMi));
        Assert.Equal(5, await db.Context.KampanyaKayitlari.CountAsync());

        // Üretilen siparişler sonrası Dashboard artık dolu gerçek sipariş toplamlarını göstermeli
        var doluDash = await raporServisi.DashboardOzetiGetirAsync();
        Assert.True(doluDash.ToplamCiro > 0m);
        Assert.True(doluDash.GiderDagilimi.ToplamKomisyon > 0m);
        Assert.True(doluDash.GiderDagilimi.ToplamKargo > 0m);

        // Satıcı asistanına her ürünün kâr motorundan gelen net kârı ve marjı, en düşük marjdan başlayarak gönderilmeli
        var istem = string.Empty;
        using var http = new HttpClient(new MockHttpHandler(istek =>
        {
            using var govde = JsonDocument.Parse(istek.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            istem = govde.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"candidates":[{"content":{"parts":[{"text":"Tamam"}]}}]}""", Encoding.UTF8, "application/json")
            };
        }));
        var asistan = new GeminiYapayZekaServisi(http, "test-anahtari");
        Assert.Equal("Tamam", await asistan.SaticiAsistaniSorAsync("En düşük marjlı ürünüm hangisi?", doluDash, sonUrunler));

        var urunSatirlari = istem.Split('\n').Select(s => s.Trim()).Where(s => s.StartsWith("- [", StringComparison.Ordinal)).ToList();
        var beklenenSira = new List<(string Sku, decimal NetKar, decimal Marj)>();
        foreach (var u in sonUrunler)
        {
            var kirilim = await kar.HesaplaAsync(u);
            beklenenSira.Add((u.TrendyolSku, kirilim.NetKar, kirilim.NetKarMarjiYuzde));
        }
        beklenenSira = beklenenSira.OrderBy(b => b.Marj).ToList();

        Assert.Equal(beklenenSira.Count, urunSatirlari.Count);
        for (var i = 0; i < beklenenSira.Count; i++)
        {
            Assert.StartsWith($"- [{beklenenSira[i].Sku}]", urunSatirlari[i]);
            Assert.Contains($"Net Kâr: {beklenenSira[i].NetKar:N2} TL | Kâr Marjı: %{beklenenSira[i].Marj:N2}", urunSatirlari[i]);
        }
    }
}
