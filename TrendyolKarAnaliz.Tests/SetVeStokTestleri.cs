using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Tests;

public class SetVeStokTestleri
{
    [Fact]
    public async Task SetKariHesapla_TekKargoAvantajiIleKargoTasarrufuSaglar()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);

        var urun1 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-001");
        var urun2 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-AKS-002");
        var tarife = await db.Context.KomisyonTarifeleri.FirstAsync(t => t.Kategori == "Aksesuar" && t.AltKategori == "Takı");

        var set = await setServisi.SetOlusturAsync(
            new UrunSeti
            {
                SetAdi = "Çelik Kolye + Bileklik Seti",
                KategoriEtiketi = "Takı",
                KomisyonTarifesiId = tarife.Id,
                SatisFiyati = 289.90m
            },
            [(urun1.Id, 1), (urun2.Id, 1)]);

        var kirilim = await setServisi.SetKariHesaplaAsync(set.Id);

        Assert.Equal(2, kirilim.Kalemler.Count);
        Assert.True(kirilim.TekilSatisToplamKargo > kirilim.ToplamKargoTutari);
        Assert.True(kirilim.KargoTasarrufu > 0m);
        Assert.Equal(Math.Round(kirilim.TekilSatisToplamKargo - kirilim.ToplamKargoTutari, 2), kirilim.KargoTasarrufu);
    }

    [Fact]
    public async Task SetOnerileri_BesUrunluFarkliKategoriliMagazada_CaprazSatisOnerisiUretir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: false);

        // 5 farklı kategoride gerçek mağaza simülasyonu (ortak alt kategori/etiket yok)
        var besUrun = new List<Urun>
        {
            new() { TrendyolSku = "M-01", Baslik = "Bebek Pamuklu Çorap", Kategori = "Bebek", MaliyetFiyati = 45m, SatisFiyati = 129.90m, StokAdedi = 20, Desi = 1m },
            new() { TrendyolSku = "M-02", Baslik = "Masaüstü Kalemlik", Kategori = "Ofis", MaliyetFiyati = 60m, SatisFiyati = 159.90m, StokAdedi = 15, Desi = 1m },
            new() { TrendyolSku = "M-03", Baslik = "Kamp Termos Bardak", Kategori = "Outdoor", MaliyetFiyati = 110m, SatisFiyati = 249.90m, StokAdedi = 12, Desi = 2m },
            new() { TrendyolSku = "M-04", Baslik = "Araç Telefon Tutucu", Kategori = "Oto", MaliyetFiyati = 55m, SatisFiyati = 149.90m, StokAdedi = 30, Desi = 1m },
            new() { TrendyolSku = "M-05", Baslik = "Bambu Sunum Tabağı", Kategori = "Mutfak", MaliyetFiyati = 95m, SatisFiyati = 279.90m, StokAdedi = 18, Desi = 2m }
        };
        await db.Context.Urunler.AddRangeAsync(besUrun);
        await db.Context.SaveChangesAsync();

        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);

        var oneriler = await setServisi.SetOnerileriGetirAsync(0.25m);

        Assert.InRange(oneriler.Count, 3, 15);
        Assert.Contains(oneriler, o => o.Kaynak == "Çapraz Satış / Kargo Paylaşımı");
        Assert.All(oneriler, o => Assert.True(o.OnerilenUrunIdleri.Count >= 2));
    }

    [Fact]
    public async Task StokSifiraDusuruldugunde_BagliAktifSetOtomatikPasifeCekilir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var kar = new KarHesaplamaServisi(db.Context, fabrika);
        var setServisi = new SetServisi(db.Context, kar, fabrika);
        var urunServisi = new UrunServisi(db.Context, setServisi);

        var urun1 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-EV-001");
        var urun2 = await db.Context.Urunler.FirstAsync(u => u.TrendyolSku == "TR-EV-002");
        var tarife = await db.Context.KomisyonTarifeleri.FirstAsync(t => t.Kategori == "Ev");

        var set = await setServisi.SetOlusturAsync(
            new UrunSeti
            {
                SetAdi = "Mutfak Temizlik Seti",
                KomisyonTarifesiId = tarife.Id,
                SatisFiyati = 219.90m
            },
            [(urun1.Id, 1), (urun2.Id, 1)]);

        Assert.True(set.AktifMi);

        var pasifSayisi = await urunServisi.StokGuncelleAsync(urun1.Id, 0);
        var guncelSet = await setServisi.SetGetirAsync(set.Id);

        Assert.Equal(1, pasifSayisi);
        Assert.NotNull(guncelSet);
        Assert.False(guncelSet!.AktifMi);
    }

    [Fact]
    public async Task StokDus_YetersizStokta_YetersizStokExceptionFirlatir()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var fabrika = new KargoHesaplayiciFabrikasi(db.Context);
        var setServisi = new SetServisi(db.Context, new KarHesaplamaServisi(db.Context, fabrika), fabrika);
        var urunServisi = new UrunServisi(db.Context, setServisi);

        var urun = await db.Context.Urunler.FirstAsync();

        await Assert.ThrowsAsync<YetersizStokException>(
            () => urunServisi.StokDusAsync(urun.Id, urun.StokAdedi + 1));
    }
}
