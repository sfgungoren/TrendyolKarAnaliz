using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Tests;

public class EntityKapsullemeTestleri
{
    [Theory]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Urun_NegatifMaliyetFiyatinda_ArgumentExceptionFirlatir(decimal gecersizMaliyet)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.MaliyetFiyati = gecersizMaliyet);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void Urun_SifirVeyaNegatifSatisFiyatinda_ArgumentExceptionFirlatir(decimal gecersizSatis)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.SatisFiyati = gecersizSatis);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-25)]
    public void Urun_NegatifStokAdedinde_ArgumentExceptionFirlatir(int gecersizStok)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.StokAdedi = gecersizStok);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2.5)]
    public void Urun_SifirVeyaNegatifDeside_ArgumentExceptionFirlatir(decimal gecersizDesi)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.Desi = gecersizDesi);
    }

    [Theory]
    [InlineData(-0.5)]
    [InlineData(100.01)]
    [InlineData(150)]
    public void Urun_GecersizOzelKomisyonOraninda_ArgumentExceptionFirlatir(decimal gecersizOran)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.OzelKomisyonOrani = gecersizOran);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Urun_BosSkuBaslikVeyaKategoride_ArgumentExceptionFirlatir(string bosDeger)
    {
        var urun = new Urun();
        Assert.Throws<ArgumentException>(() => urun.TrendyolSku = bosDeger);
        Assert.Throws<ArgumentException>(() => urun.Baslik = bosDeger);
        Assert.Throws<ArgumentException>(() => urun.Kategori = bosDeger);
    }

    [Fact]
    public void DigerEntityler_GecersizParametrelerde_ArgumentExceptionFirlatir()
    {
        Assert.Throws<ArgumentException>(() => new KargoBaremTarifesi { TutarAraligi = "500-999" });
        Assert.Throws<ArgumentException>(() => new KargoBaremTarifesi { TeslimatPerformansi = "gecikmeli" });
        Assert.Throws<ArgumentException>(() => new SetUrunu { Adet = 0 });
        Assert.Throws<ArgumentException>(() => new KomisyonTarifesi { BazKomisyonOrani = 120m });
        Assert.Throws<ArgumentException>(() => new KampanyaKaydi
        {
            BaslangicTarihi = DateTime.Today.AddDays(5),
            BitisTarihi = DateTime.Today
        });
    }
}
