using TrendyolKarAnaliz.Business.DTOs;

namespace TrendyolKarAnaliz.Business.Services.Trendyol;

/// <summary>
/// Trendyol Partner Integration REST API istemci arayüzü.
/// </summary>
public interface ITrendyolApiServisi
{
    Task<(bool Basarili, string Mesaj)> BaglantiTestEtAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken = default);

    Task<List<TrendyolUrunDto>> UrunleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    Task<List<TrendyolSiparisDto>> SiparisleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        DateTime baslangic,
        DateTime bitis,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    Task<List<TrendyolHakedisHareketiDto>> HakedisleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        DateTime baslangic,
        DateTime bitis,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
}
