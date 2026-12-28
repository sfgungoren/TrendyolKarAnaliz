using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Business.Services.Campaigns;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Tests;

public class KampanyaMotoruTestleri
{
    private static (KarHesaplamaServisi Kar, SetServisi Set, KampanyaServisi Kampanya) ServisleriOlustur(TestVeritabani db)
    {
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var set = new SetServisi(db.Context, kar, fabrika);
        var kampanya = new KampanyaServisi(db.Context, kar, set);
        return (kar, set, kampanya);
    }

    [Fact]
    public async Task OrtakFinansmanKampanyasi_TrendyolKatkiPayiniNetKaraGeriEkler()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (kar, _, kampanyaServisi) = ServisleriOlustur(db);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-KOZ-001");

        var kayit = new KampanyaKaydi
        {
            KampanyaAdi = "Ortak Finansman %20",
            KampanyaTipi = KampanyaTipi.OrtakFinansman,
            BaslangicTarihi = DateTime.Today,
            BitisTarihi = DateTime.Today.AddDays(5),
            IndirimOrani = 20m,
            TrendyolKatkiOrani = 50m,
            UrunId = urun.Id
        };

        var sonuc = await kampanyaServisi.SimuleEtAsync(kayit);
        var desteksizIndirimli = await kar.HesaplaAsync(urun.Id, satisFiyati: sonuc.SimuleSatisFiyati);

        Assert.Equal(KampanyaTipi.OrtakFinansman, sonuc.KampanyaTipi);
        Assert.True(sonuc.TrendyolDestekTutari > 0m);
        Assert.Equal(Math.Round(desteksizIndirimli.NetKar + sonuc.TrendyolDestekTutari, 2), sonuc.NetKar);
    }

    [Fact]
    public async Task KomisyonIndirimliKampanya_KampanyaKomisyonOraniylaKomisyonuEzer()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (_, _, kampanyaServisi) = ServisleriOlustur(db);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-KOZ-001");

        var kayit = new KampanyaKaydi
        {
            KampanyaAdi = "Komisyon İndirimli %10",
            KampanyaTipi = KampanyaTipi.KomisyonIndirimli,
            BaslangicTarihi = DateTime.Today,
            BitisTarihi = DateTime.Today.AddDays(5),
            IndirimOrani = 10m,
            KampanyaKomisyonOrani = 11.50m,
            UrunId = urun.Id
        };

        var sonuc = await kampanyaServisi.SimuleEtAsync(kayit);

        Assert.NotNull(sonuc.KarKirilimi);
        Assert.Equal(11.50m, sonuc.KarKirilimi!.KullanilanKomisyonOrani);
        Assert.Equal(Math.Round(sonuc.SimuleSatisFiyati * 0.115m, 2, MidpointRounding.AwayFromZero), sonuc.KarKirilimi.KomisyonTutari);
    }

    [Fact]
    public async Task KuponKampanyasi_OrijinalFiyattanHesaplayipSaticiKuponPayiniDuser()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (kar, _, kampanyaServisi) = ServisleriOlustur(db);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-KOZ-001");

        var orijinalKar = await kar.HesaplaAsync(urun.Id);
        var kayit = new KampanyaKaydi
        {
            KampanyaAdi = "%10 Kupon (%80 Satıcı Payı)",
            KampanyaTipi = KampanyaTipi.Kupon,
            BaslangicTarihi = DateTime.Today,
            BitisTarihi = DateTime.Today.AddDays(3),
            IndirimOrani = 10m,
            KuponSaticiPayiOrani = 80m,
            UrunId = urun.Id
        };

        var sonuc = await kampanyaServisi.SimuleEtAsync(kayit);
        var beklenenKupon = Math.Round(Math.Round(urun.SatisFiyati * 0.10m, 2) * 0.80m, 2);

        Assert.Equal(urun.SatisFiyati, sonuc.SimuleSatisFiyati);
        Assert.Equal(beklenenKupon, sonuc.KuponSaticiMaliyeti);
        Assert.Equal(Math.Round(orijinalKar.NetKar - beklenenKupon, 2), sonuc.NetKar);
    }

    [Fact]
    public async Task FlasIndirimKampanyasi_BilincliZararBayraginiVeUyarisiniUretir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (_, _, kampanyaServisi) = ServisleriOlustur(db);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-KOZ-001");

        var kayit = new KampanyaKaydi
        {
            KampanyaAdi = "Gece Flaş %45",
            KampanyaTipi = KampanyaTipi.FlasIndirim,
            BaslangicTarihi = DateTime.Today,
            BitisTarihi = DateTime.Today.AddDays(1),
            IndirimOrani = 45m,
            UrunId = urun.Id
        };

        var sonuc = await kampanyaServisi.SimuleEtAsync(kayit);

        Assert.True(sonuc.BilincliZararMi);
        Assert.True(sonuc.NetKar < 0m);
        Assert.Contains(sonuc.Uyarilar, u => u.Contains("Bilinçli Zarar", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SepetBuyutmeKampanyasi_SetBazliIndirimliKarHesaplar()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (_, setServisi, kampanyaServisi) = ServisleriOlustur(db);

        var kolye = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-001");
        var bileklik = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-002");
        var tarife = await db.Context.KomisyonTarifeleri.FirstAsync(t => t.Kategori == "Aksesuar" && t.AltKategori == "Takı");

        var set = await setServisi.SetOlusturAsync(
            new UrunSeti
            {
                SetAdi = "Takı Kombin Seti",
                KomisyonTarifesiId = tarife.Id,
                SatisFiyati = 310m
            },
            [(kolye.Id, 1), (bileklik.Id, 1)]);

        var kayit = new KampanyaKaydi
        {
            KampanyaAdi = "Sepet Büyütme %5",
            KampanyaTipi = KampanyaTipi.SepetBuyutme,
            BaslangicTarihi = DateTime.Today,
            BitisTarihi = DateTime.Today.AddDays(7),
            IndirimOrani = 5m,
            UrunSetiId = set.Id
        };

        var sonuc = await kampanyaServisi.SimuleEtAsync(kayit);

        Assert.Equal(KampanyaTipi.SepetBuyutme, sonuc.KampanyaTipi);
        Assert.NotNull(sonuc.SetKarKirilimi);
        Assert.Equal(Math.Round(310m * 0.95m, 2), sonuc.SimuleSatisFiyati);
        Assert.Equal(sonuc.SetKarKirilimi!.NetKar, sonuc.NetKar);
    }

    [Fact]
    public async Task CifteIndirimCakismasi_KesisenTarihteUyariUretir_KesismeYoksaUretmez()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var (_, _, kampanyaServisi) = ServisleriOlustur(db);
        var urun = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-KOZ-001");

        var baslangic = DateTime.Today;
        var bitis = DateTime.Today.AddDays(7);

        await kampanyaServisi.EkleAsync(new KampanyaKaydi
        {
            KampanyaAdi = "Mevcut Aktif Kampanya",
            KampanyaTipi = KampanyaTipi.OrtakFinansman,
            BaslangicTarihi = baslangic,
            BitisTarihi = bitis,
            IndirimOrani = 15m,
            TrendyolKatkiOrani = 50m,
            UrunId = urun.Id
        });

        var cakisan = await kampanyaServisi.SimuleEtAsync(new KampanyaKaydi
        {
            KampanyaAdi = "Çakışan Yeni Kampanya",
            KampanyaTipi = KampanyaTipi.KomisyonIndirimli,
            BaslangicTarihi = baslangic.AddDays(3),
            BitisTarihi = bitis.AddDays(5),
            IndirimOrani = 10m,
            KampanyaKomisyonOrani = 12m,
            UrunId = urun.Id
        });

        var cakismayan = await kampanyaServisi.CifteIndirimCakismasiKontrolEtAsync(
            bitis.AddDays(2),
            bitis.AddDays(10),
            urunId: urun.Id);

        Assert.Contains(cakisan.Uyarilar, u => u.Contains("Çifte İndirim Riski"));
        Assert.Empty(cakismayan);
    }
}
