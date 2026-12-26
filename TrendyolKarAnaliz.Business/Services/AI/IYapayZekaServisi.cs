using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Business.Services.AI;

/// <summary>
/// Yapay zeka destekli kâr analizi, tek kargo set önerisi ve satıcı asistanı arayüzü.
/// </summary>
public interface IYapayZekaServisi
{
    /// <summary>
    /// Ürünün net kâr, kargo oranı ve katalogdaki diğer ürünlerle tek kargo set önerisini
    /// Türkçe ve somut rakamlarla üretir.
    /// </summary>
    Task<string> UrunKarVeSetAnaliziYapAsync(
        Urun urun,
        KarKirilimiDto karKirilimi,
        IEnumerable<Urun> katalog,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Doğal dille finansal soru-cevap ve SEO uyumlu Trendyol ürün başlığı/açıklaması üretir.
    /// </summary>
    Task<string> SaticiAsistaniSorAsync(
        string kullaniciSorusu,
        DashboardOzetDto ozet,
        IEnumerable<Urun> urunler,
        CancellationToken cancellationToken = default);
}
