using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Komisyon İndirimli Kampanya: İndirimli fiyat üzerinden hesaplanan komisyon tutarı,
/// kampanyaya özel indirimli komisyon oranı ile ezilerek fark kâra yansıtılır.
/// </summary>
public class KomisyonIndirimliKampanya : KampanyaBase
{
    private readonly IKarHesaplamaServisi _karServisi;

    public decimal? KampanyaKomisyonOrani { get; }
    public override KampanyaTipi KampanyaTipi => KampanyaTipi.KomisyonIndirimli;

    public KomisyonIndirimliKampanya(
        IKarHesaplamaServisi karServisi,
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        decimal? kampanyaKomisyonOrani,
        string? notlar = null)
        : base(kampanyaAdi, baslangicTarihi, bitisTarihi, indirimOrani, notlar)
    {
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));

        if (kampanyaKomisyonOrani.HasValue && (kampanyaKomisyonOrani.Value < 0 || kampanyaKomisyonOrani.Value > 100))
            throw new ArgumentException("Kampanya komisyon oranı 0 ile 100 arasında olmalıdır.", nameof(kampanyaKomisyonOrani));

        KampanyaKomisyonOrani = kampanyaKomisyonOrani;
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

        var uyarilar = new List<string>(kirilim.Uyarilar);

        if (KampanyaKomisyonOrani.HasValue)
        {
            var eskiKomisyonOrani = kirilim.KullanilanKomisyonOrani;
            var yeniKomisyonTutari = Yuvarla(yeniSatisFiyati * (KampanyaKomisyonOrani.Value / 100m));
            var komisyonFarki = kirilim.KomisyonTutari - yeniKomisyonTutari;

            kirilim.KullanilanKomisyonOrani = KampanyaKomisyonOrani.Value;
            kirilim.KomisyonTutari = yeniKomisyonTutari;
            kirilim.NetKar = Yuvarla(kirilim.NetKar + komisyonFarki);
            kirilim.NetKarMarjiYuzde = Yuvarla((kirilim.NetKar / orijinalSatisFiyati) * 100m);

            if (kirilim.NetKar >= 0)
                uyarilar.RemoveAll(u => u.Contains("zarar edilmektedir", StringComparison.OrdinalIgnoreCase));

            uyarilar.Add($"Komisyon indirimi uygulandı: %{eskiKomisyonOrani:N2} → %{KampanyaKomisyonOrani.Value:N2} (Kazanç: {komisyonFarki:N2} TL).");
        }
        else
        {
            kirilim.NetKarMarjiYuzde = Yuvarla((kirilim.NetKar / orijinalSatisFiyati) * 100m);
        }

        return new KampanyaSimulasyonSonucDto
        {
            KampanyaAdi = KampanyaAdi,
            KampanyaTipi = KampanyaTipi,
            OrijinalSatisFiyati = orijinalSatisFiyati,
            SimuleSatisFiyati = yeniSatisFiyati,
            IndirimOrani = IndirimOrani,
            NetKar = kirilim.NetKar,
            NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
            KarKirilimi = kirilim,
            Uyarilar = uyarilar
        };
    }
}
