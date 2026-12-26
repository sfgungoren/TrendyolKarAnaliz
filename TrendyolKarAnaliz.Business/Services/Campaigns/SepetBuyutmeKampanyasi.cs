using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Sepet Büyütme Kampanyası: Ürün seti (bundle) bazlı indirimli tek-kargo net kâr simülasyonu yapar.
/// </summary>
public class SepetBuyutmeKampanyasi : KampanyaBase
{
    private readonly ISetServisi _setServisi;

    public override KampanyaTipi KampanyaTipi => KampanyaTipi.SepetBuyutme;

    public SepetBuyutmeKampanyasi(
        ISetServisi setServisi,
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        string? notlar = null)
        : base(kampanyaAdi, baslangicTarihi, bitisTarihi, indirimOrani, notlar)
    {
        _setServisi = setServisi ?? throw new ArgumentNullException(nameof(setServisi));
    }

    public override async Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        int hedefId,
        decimal orijinalSatisFiyati,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        var yeniSatisFiyati = IndirimliFiyatHesapla(orijinalSatisFiyati);

        var setKirilimi = await _setServisi.SetKariHesaplaAsync(
            hedefId,
            ozelSatisFiyati: yeniSatisFiyati,
            zamanindaTeslimMi: zamanindaTeslimMi,
            cancellationToken: cancellationToken);

        var uyarilar = new List<string>(setKirilimi.Uyarilar);
        if (setKirilimi.KargoTasarrufu > 0)
            uyarilar.Add($"Tek kargo avantajı ile sepet başına {setKirilimi.KargoTasarrufu:N2} TL kargo tasarrufu sağlanmaktadır.");

        return new KampanyaSimulasyonSonucDto
        {
            KampanyaAdi = KampanyaAdi,
            KampanyaTipi = KampanyaTipi,
            OrijinalSatisFiyati = orijinalSatisFiyati,
            SimuleSatisFiyati = yeniSatisFiyati,
            IndirimOrani = IndirimOrani,
            NetKar = setKirilimi.NetKar,
            NetKarMarjiYuzde = setKirilimi.NetKarMarjiYuzde,
            SetKarKirilimi = setKirilimi,
            Uyarilar = uyarilar
        };
    }
}
