using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Kupon Kampanyası: Komisyon, kargo ve stopaj orijinal satış fiyatı üzerinden hesaplanır;
/// kuponun satıcıya düşen payı ekstra gider olarak net kârdan düşülür.
/// </summary>
public class KuponKampanyasi : KampanyaBase
{
    private readonly IKarHesaplamaServisi _karServisi;

    public decimal KuponSaticiPayiOrani { get; }
    public override KampanyaTipi KampanyaTipi => KampanyaTipi.Kupon;

    public KuponKampanyasi(
        IKarHesaplamaServisi karServisi,
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        decimal? kuponSaticiPayiOrani = null,
        string? notlar = null)
        : base(kampanyaAdi, baslangicTarihi, bitisTarihi, indirimOrani, notlar)
    {
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));

        var saticiPayi = kuponSaticiPayiOrani ?? 100m;
        if (saticiPayi < 0 || saticiPayi > 100)
            throw new ArgumentException("Kupon satıcı payı oranı 0 ile 100 arasında olmalıdır.", nameof(kuponSaticiPayiOrani));

        KuponSaticiPayiOrani = saticiPayi;
    }

    public override async Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        int hedefId,
        decimal orijinalSatisFiyati,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        if (orijinalSatisFiyati <= 0)
            throw new GecersizFiyatException(orijinalSatisFiyati);

        // Kuponda fatura ve komisyon orijinal satış fiyatı üzerinden kesilir
        var kirilim = await _karServisi.HesaplaAsync(
            hedefId,
            satisFiyati: orijinalSatisFiyati,
            zamanindaTeslimMi: zamanindaTeslimMi,
            cancellationToken: cancellationToken);

        var toplamKuponTutari = Yuvarla(orijinalSatisFiyati * (IndirimOrani / 100m));
        var kuponSaticiMaliyeti = Yuvarla(toplamKuponTutari * (KuponSaticiPayiOrani / 100m));

        kirilim.NetKar = Yuvarla(kirilim.NetKar - kuponSaticiMaliyeti);
        kirilim.NetKarMarjiYuzde = Yuvarla((kirilim.NetKar / orijinalSatisFiyati) * 100m);

        var uyarilar = new List<string>(kirilim.Uyarilar)
        {
            $"Kupon maliyeti satıcı payı: {kuponSaticiMaliyeti:N2} TL (Toplam kupon: {toplamKuponTutari:N2} TL, Satıcı payı: %{KuponSaticiPayiOrani:N0})."
        };

        if (kirilim.NetKar < 0 && !uyarilar.Any(u => u.Contains("zarar", StringComparison.OrdinalIgnoreCase)))
            uyarilar.Add($"Kupon kesintisi sonrası ürün başına {Math.Abs(kirilim.NetKar):N2} TL zarar oluşmaktadır.");

        return new KampanyaSimulasyonSonucDto
        {
            KampanyaAdi = KampanyaAdi,
            KampanyaTipi = KampanyaTipi,
            OrijinalSatisFiyati = orijinalSatisFiyati,
            SimuleSatisFiyati = orijinalSatisFiyati,
            IndirimOrani = IndirimOrani,
            KuponSaticiMaliyeti = kuponSaticiMaliyeti,
            NetKar = kirilim.NetKar,
            NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
            KarKirilimi = kirilim,
            Uyarilar = uyarilar
        };
    }
}
