using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Tests;

public class HakedisMutabakatTestleri
{
    [Fact]
    public async Task VadesiGecmisleriGetir_YalnizcaVadesiGecmisMutabikOlmayanTeslimatlariDondurur()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var hakedisServisi = new HakedisServisi(db.Context);

        var vadesiGecmisler = await hakedisServisi.VadesiGecmisleriGetirAsync();

        Assert.Equal(6, vadesiGecmisler.Count);
        Assert.All(vadesiGecmisler, s =>
        {
            Assert.False(s.MutabikMi);
            Assert.Equal(SiparisDurumu.TeslimEdildi, s.Durum);
            Assert.True(s.BeklenenOdemeTarihi < DateTime.Today);
        });
    }

    [Fact]
    public async Task MutabakatIsle_SapmaTutariVeYuzdesiniDogruHesaplayipMutabikIsaretler()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var hakedisServisi = new HakedisServisi(db.Context);

        var vadesiGecmis = (await hakedisServisi.VadesiGecmisleriGetirAsync()).First();
        var gerceklesenTutar = Math.Round(vadesiGecmis.BeklenenHakedisTutari - 10.00m, 2);
        var odemeTarihi = DateTime.Today;

        var sonuc = await hakedisServisi.MutabakatIsleAsync(vadesiGecmis.Id, gerceklesenTutar, odemeTarihi);

        var beklenenYuzde = vadesiGecmis.BeklenenHakedisTutari != 0m
            ? Math.Round((-10.00m / Math.Abs(vadesiGecmis.BeklenenHakedisTutari)) * 100m, 2, MidpointRounding.AwayFromZero)
            : 0m;

        Assert.True(sonuc.MutabikMi);
        Assert.Equal(-10.00m, sonuc.SapmaTutari);
        Assert.Equal(beklenenYuzde, sonuc.SapmaYuzde);
        Assert.Equal(odemeTarihi, sonuc.OdemeTarihi);

        // Mutabakat sonrası vadesi geçmiş sayısı 1 azalmalı, mutabık sayısı 1 artmalı
        var ozet = await hakedisServisi.OzetGetirAsync();
        Assert.Equal(5, ozet.VadesiGecmisSiparisSayisi);
        Assert.Equal(12, ozet.MutabikSiparisSayisi);
    }

    [Fact]
    public async Task OzetGetir_TumSiparisDurumlariVeHakedisToplamlariniDogruHesaplar()
    {
        await using var db = await TestVeritabani.OlusturAsync(demoVerisiYukle: true);
        var hakedisServisi = new HakedisServisi(db.Context);

        var ozet = await hakedisServisi.OzetGetirAsync();

        Assert.Equal(25, ozet.ToplamSiparisSayisi);
        Assert.Equal(11, ozet.MutabikSiparisSayisi);
        Assert.Equal(6, ozet.VadesiGecmisSiparisSayisi);
        Assert.Equal(5, ozet.BekleyenSiparisSayisi);
        Assert.Equal(3, ozet.IadeVeIptalSayisi);
        Assert.True(ozet.ToplamGerceklesenHakedis > 0m);
    }
}
