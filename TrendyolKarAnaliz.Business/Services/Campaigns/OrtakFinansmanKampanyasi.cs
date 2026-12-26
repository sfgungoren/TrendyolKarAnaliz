using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Ortak Finansman Kampanyası: İndirimli fiyat üzerinden net kâr hesaplanır,
/// Trendyol'un karşıladığı indirim katkı payı net kâra geri eklenir.
/// </summary>
public class OrtakFinansmanKampanyasi : KampanyaBase
{
    private readonly IKarHesaplamaServisi _karServisi;

    public decimal TrendyolKatkiOrani { get; }
    public override KampanyaTipi KampanyaTipi => KampanyaTipi.OrtakFinansman;

    public OrtakFinansmanKampanyasi(
        IKarHesaplamaServisi karServisi,
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        decimal trendyolKatkiOrani,
        string? notlar = null)
        : base(kampanyaAdi, baslangicTarihi, bitisTarihi, indirimOrani, notlar)
    {
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));

        if (trendyolKatkiOrani < 0 || trendyolKatkiOrani > 100)
            throw new ArgumentException("Trendyol katkı oranı 0 ile 100 arasında olmalıdır.", nameof(trendyolKatkiOrani));

        TrendyolKatkiOrani = trendyolKatkiOrani;
    }

    public override async Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        int hedefId,
        decimal orijinalSatisFiyati,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        var yeniSatisFiyati = IndirimliFiyatHesapla(orijinalSatisFiyati);
        var indirimTutari = orijinalSatisFiyati - yeniSatisFiyati;
        var trendyolDestek = Yuvarla(indirimTutari * (TrendyolKatkiOrani / 100m));

        var kirilim = await _karServisi.HesaplaAsync(
            hedefId,
            satisFiyati: yeniSatisFiyati,
            zamanindaTeslimMi: zamanindaTeslimMi,
            cancellationToken: cancellationToken);

        kirilim.NetKar = Yuvarla(kirilim.NetKar + trendyolDestek);
        kirilim.NetKarMarjiYuzde = Yuvarla((kirilim.NetKar / orijinalSatisFiyati) * 100m);

        var uyarilar = new List<string>(kirilim.Uyarilar);
        if (kirilim.NetKar >= 0)
            uyarilar.RemoveAll(u => u.Contains("zarar edilmektedir", StringComparison.OrdinalIgnoreCase));

        uyarilar.Add($"Ortak Finansman: Trendyol %{TrendyolKatkiOrani:N0} katkı ile {trendyolDestek:N2} TL destek sağlamaktadır.");

        return new KampanyaSimulasyonSonucDto
        {
            KampanyaAdi = KampanyaAdi,
            KampanyaTipi = KampanyaTipi,
            OrijinalSatisFiyati = orijinalSatisFiyati,
            SimuleSatisFiyati = yeniSatisFiyati,
            IndirimOrani = IndirimOrani,
            TrendyolDestekTutari = trendyolDestek,
            NetKar = kirilim.NetKar,
            NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
            KarKirilimi = kirilim,
            Uyarilar = uyarilar
        };
    }
}
