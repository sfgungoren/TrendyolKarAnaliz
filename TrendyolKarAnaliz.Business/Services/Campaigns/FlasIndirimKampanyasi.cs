using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Flaş İndirim Kampanyası: Yüksek indirimli trafik/görünürlük kampanyası olup
/// bilinçli zarar (loss-leader) bayrağı ve kârlılık uyarısı üretir.
/// </summary>
public class FlasIndirimKampanyasi : KampanyaBase
{
    private readonly IKarHesaplamaServisi _karServisi;

    public override KampanyaTipi KampanyaTipi => KampanyaTipi.FlasIndirim;

    public FlasIndirimKampanyasi(
        IKarHesaplamaServisi karServisi,
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        string? notlar = null)
        : base(kampanyaAdi, baslangicTarihi, bitisTarihi, indirimOrani, notlar)
    {
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
    }

    public override async Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        int hedefId,
        decimal orijinalSatisFiyati,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        var yeniSatisFiyati = IndirimliFiyatHesapla(orijinalSatisFiyati);

        var kirilim = await _karServisi.HesaplaAsync(
            hedefId,
            satisFiyati: yeniSatisFiyati,
            zamanindaTeslimMi: zamanindaTeslimMi,
            cancellationToken: cancellationToken);

        kirilim.NetKarMarjiYuzde = Yuvarla((kirilim.NetKar / orijinalSatisFiyati) * 100m);

        var uyarilar = new List<string>(kirilim.Uyarilar)
        {
            kirilim.NetKar < 0
                ? $"Flaş İndirim (Bilinçli Zarar / Loss-Leader): Trafik çekme amaçlı bu kampanyada satış başına {Math.Abs(kirilim.NetKar):N2} TL zarar öngörülmektedir."
                : "Flaş İndirim (Loss-Leader Modu): Kampanya kısa süreli görünürlük/trafik odaklıdır; stok limiti belirlemeniz önerilir."
        };

        return new KampanyaSimulasyonSonucDto
        {
            KampanyaAdi = KampanyaAdi,
            KampanyaTipi = KampanyaTipi,
            OrijinalSatisFiyati = orijinalSatisFiyati,
            SimuleSatisFiyati = yeniSatisFiyati,
            IndirimOrani = IndirimOrani,
            BilincliZararMi = true,
            NetKar = kirilim.NetKar,
            NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
            KarKirilimi = kirilim,
            Uyarilar = uyarilar
        };
    }
}
