using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Tests;

public class KarVeKargoMotoruTestleri
{
    [Fact]
    public async Task BaremKargo_ZamanindaVeGecTeslim_YurticiNormalizasyonuIleDogruHesaplar()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);

        // 0-199.99 TL, 2 desi, "Yurtiçi" -> "Yurtiçi (YK)" barem
        var strateji1 = fabrika.Olustur("Yurtiçi", 2m, 149.90m);
        Assert.IsType<BaremKargoHesaplayici>(strateji1);

        var (zamanindaFiyat, yontem1) = await strateji1.HesaplaAsync("Yurtiçi", 2m, 149.90m, zamanindaTeslimMi: true);
        var (gecFiyat, yontem2) = await strateji1.HesaplaAsync("Yurtiçi", 2m, 149.90m, zamanindaTeslimMi: false);

        Assert.Equal("Barem", yontem1);
        Assert.Equal("Barem", yontem2);
        Assert.Equal(83.33m, zamanindaFiyat);
        Assert.Equal(114.16m, gecFiyat);
        Assert.True(gecFiyat > zamanindaFiyat);

        // 200-349.99 TL aralığı zamanında vs geç teslim
        var (aralik2Zamaninda, _) = await strateji1.HesaplaAsync("TEX", 3m, 250m, zamanindaTeslimMi: true);
        var (aralik2Gec, _) = await strateji1.HesaplaAsync("TEX", 3m, 250m, zamanindaTeslimMi: false);
        Assert.Equal(65.83m, aralik2Zamaninda);
        Assert.Equal(74.16m, aralik2Gec);
    }

    [Fact]
    public async Task NormalDesiKargo_350TlUstuVeHaricFirmalarIcinDogruTarifeyiGetirir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);

        // 350 TL ve üzeri -> Normal Desi
        var stratejiUst = fabrika.Olustur("TEX", 3.5m, 389.00m); // 3.5 -> 4 desi
        Assert.IsType<NormalDesiKargoHesaplayici>(stratejiUst);
        var (tex4Desi, yontemTex) = await stratejiUst.HesaplaAsync("TEX", 3.5m, 389.00m, true);
        Assert.Equal("Normal Desi", yontemTex);
        Assert.Equal(101.46m, tex4Desi);

        // Horoz 350 TL altı olsa dahi barem haricidir -> Normal Desi
        var stratejiHoroz = fabrika.Olustur("Horoz", 2m, 149.90m);
        Assert.IsType<NormalDesiKargoHesaplayici>(stratejiHoroz);
        var (horozFiyat, yontemHoroz) = await stratejiHoroz.HesaplaAsync("Horoz", 2m, 149.90m, true);
        Assert.Equal("Normal Desi", yontemHoroz);
        Assert.Equal(613.19m, horozFiyat);
    }

    [Fact]
    public async Task NormalDesiKargo_BilinmeyenFirmaIcin_KargoTarifeBulunamadiExceptionFirlatir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);
        var normal = new NormalDesiKargoHesaplayici(db.Context);

        await Assert.ThrowsAsync<KargoTarifeBulunamadiException>(
            () => normal.HesaplaAsync("BilinmeyenKargoAS", 2m, 400m, true));
    }

    [Fact]
    public async Task KarMotoru_10KalemliNetKarFormulu_BirebirDogruHesaplar()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var karServisi = new KarHesaplamaServisi(db.Context);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-EV-004");

        var sonuc = await karServisi.HesaplaAsync(
            urun,
            satisFiyati: 389.00m,
            zamanindaTeslimMi: true,
            kargoFirmasi: "TEX",
            desi: 3.5m,
            reklamGideri: 10.00m);

        // Stopaj = (389 / 1.20) * 0.01 = 3.24 TL
        Assert.Equal(3.24m, sonuc.StopajTutari);
        Assert.Equal("Normal Desi", sonuc.KargoYontemi);
        Assert.Equal(101.46m, sonuc.KargoKdvHaric);
        Assert.Equal(20.29m, sonuc.KargoKdv);
        Assert.Equal(121.75m, sonuc.KargoToplam);
        Assert.Equal(10.00m, sonuc.ReklamGideri);

        var beklenenNetKar = Math.Round(
            sonuc.SatisFiyati
            - sonuc.MaliyetFiyati
            - sonuc.KomisyonTutari
            - sonuc.KargoToplam
            - sonuc.PlatformUcreti
            - sonuc.StopajTutari
            - sonuc.KdvMahsuplasma
            - sonuc.ReklamGideri
            - sonuc.IadeRiski, 2, MidpointRounding.AwayFromZero);

        Assert.Equal(beklenenNetKar, sonuc.NetKar);
    }

    [Fact]
    public async Task KomisyonHiyerarsisi_OzelOranVeMarkaOverride_KategoridenOnceliklidir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);
        var karServisi = new KarHesaplamaServisi(db.Context);

        var urun = new Urun
        {
            TrendyolSku = "TEST-MARKA-01",
            Baslik = "Mehmet Efendi Türk Kahvesi 500g",
            Kategori = "Süpermarket",
            AltKategori = "Gıda & İçecek",
            UrunGrubu = "Türk Kahvesi",
            Marka = "Mehmet Efendi",
            MaliyetFiyati = 120m,
            SatisFiyati = 250m,
            StokAdedi = 30,
            Desi = 1m
        };

        // Marka eşleşmesi -> %5.50
        var markaKirilimi = await karServisi.HesaplaAsync(urun);
        Assert.Equal(5.50m, markaKirilimi.KullanilanKomisyonOrani);

        // Ürün üzerinde OzelKomisyonOrani varsa markayı da ezer -> %9.75
        urun.OzelKomisyonOrani = 9.75m;
        var ozelKirilimi = await karServisi.HesaplaAsync(urun);
        Assert.Equal(9.75m, ozelKirilimi.KullanilanKomisyonOrani);
    }

    [Fact]
    public async Task Komisyon_KismiKategoriEslesmesiVeEslesmeyenVarsayilanYuzde18FallbackCalisir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);
        var karServisi = new KarHesaplamaServisi(db.Context);

        // Trendyol yaprak kategori adı -> kısmi eşleşme (%0 dönmez)
        var kismiUrun = new Urun
        {
            TrendyolSku = "TEST-KISMI-01",
            Baslik = "Bebek Bakım Seti",
            Kategori = "Bebek Bakım Seti",
            MaliyetFiyati = 100m,
            SatisFiyati = 300m,
            StokAdedi = 10,
            Desi = 1m
        };
        var kismiSonuc = await karServisi.HesaplaAsync(kismiUrun);
        Assert.True(kismiSonuc.KullanilanKomisyonOrani > 0m);
        Assert.DoesNotContain(kismiSonuc.Uyarilar, u => u.Contains("varsayılan %18"));

        // Hiç eşleşmeyen kategori -> %18 varsayılan komisyon + uyarı
        var bilinmeyenUrun = new Urun
        {
            TrendyolSku = "TEST-BILINMEYEN-01",
            Baslik = "Özel Tasarım Ürün",
            Kategori = "TamamenBilinmeyenKategoriXYZ",
            MaliyetFiyati = 100m,
            SatisFiyati = 300m,
            StokAdedi = 10,
            Desi = 1m
        };
        var fallbackSonuc = await karServisi.HesaplaAsync(bilinmeyenUrun);
        Assert.Equal(18.00m, fallbackSonuc.KullanilanKomisyonOrani);
        Assert.Contains(fallbackSonuc.Uyarilar, u => u.Contains("varsayılan %18"));
    }

    [Fact]
    public async Task KarMotoru_GecersizSatisFiyatinda_GecersizFiyatExceptionFirlatir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var karServisi = new KarHesaplamaServisi(db.Context);
        var urun = await db.Context.Urunler.FirstAsync();

        await Assert.ThrowsAsync<GecersizFiyatException>(
            () => karServisi.HesaplaAsync(urun.Id, satisFiyati: 0m));
    }
}
