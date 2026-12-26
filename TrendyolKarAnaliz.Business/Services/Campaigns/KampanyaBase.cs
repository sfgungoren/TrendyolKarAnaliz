using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// Tüm Trendyol kampanya türleri için ortak soyut temel sınıf (Abstract Class + Polymorphism).
/// </summary>
public abstract class KampanyaBase
{
    public string KampanyaAdi { get; protected set; }
    public abstract KampanyaTipi KampanyaTipi { get; }
    public DateTime BaslangicTarihi { get; protected set; }
    public DateTime BitisTarihi { get; protected set; }
    public decimal IndirimOrani { get; protected set; }
    public string? Notlar { get; protected set; }

    protected KampanyaBase(
        string kampanyaAdi,
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        decimal indirimOrani,
        string? notlar = null)
    {
        if (string.IsNullOrWhiteSpace(kampanyaAdi))
            throw new ArgumentException("Kampanya adı boş olamaz.", nameof(kampanyaAdi));

        if (bitisTarihi < baslangicTarihi)
            throw new ArgumentException("Bitiş tarihi başlangıç tarihinden önce olamaz.", nameof(bitisTarihi));

        if (indirimOrani < 0 || indirimOrani > 100)
            throw new ArgumentException("İndirim oranı 0 ile 100 arasında olmalıdır.", nameof(indirimOrani));

        KampanyaAdi = kampanyaAdi.Trim();
        BaslangicTarihi = baslangicTarihi;
        BitisTarihi = bitisTarihi;
        IndirimOrani = indirimOrani;
        Notlar = notlar;
    }

    /// <summary>
    /// Her somut kampanya sınıfının kendi kâr/indirim formülünü uyguladığı çok biçimli simülasyon metodu.
    /// </summary>
    public abstract Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        int hedefId,
        decimal orijinalSatisFiyati,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default);

    protected decimal IndirimliFiyatHesapla(decimal orijinalSatisFiyati)
    {
        if (orijinalSatisFiyati <= 0)
            throw new GecersizFiyatException(orijinalSatisFiyati);

        var yeniFiyat = Math.Round(orijinalSatisFiyati * (1m - IndirimOrani / 100m), 2, MidpointRounding.AwayFromZero);
        if (yeniFiyat <= 0)
            throw new GecersizFiyatException(yeniFiyat, "İndirim sonrası satış fiyatı sıfırdan büyük olmalıdır.");

        return yeniFiyat;
    }

    protected static decimal Yuvarla(decimal deger) =>
        Math.Round(deger, 2, MidpointRounding.AwayFromZero);
}
