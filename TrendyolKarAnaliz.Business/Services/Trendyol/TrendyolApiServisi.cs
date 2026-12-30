using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.DataAccess.Seed;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Trendyol;

/// <summary>
/// Gerçek Trendyol Partner API istemcisi (Basic Auth, SelfIntegration User-Agent,
/// 14 günlük dilimleme, 800ms hız sınırı beklemesi ve HTTP 429 için otomatik bekle-tekrar dene).
/// </summary>
public class TrendyolApiServisi : ITrendyolApiServisi
{
    public const string BaseUrl = "https://apigw.trendyol.com/integration";
    // Trendyol Orders API istek başına en fazla 14 gün (2 hafta), Settlements API en fazla 15 gün kabul eder.
    private const int DilimGunSayisi = 14;
    private const int UrunSayfaBoyutu = 100;
    private const int UrunSayfalamaSiniri = 10_000;
    private static readonly int[] VarsayilanRetrySaniyeleri = [3, 6, 10];
    private static readonly string[] HakedisIslemTipleri = ["Sale", "Return"];

    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(45)
    };

    private readonly HttpClient _httpClient;
    private readonly int _rateLimitBeklemeMs;
    private readonly int[] _retryBeklemeSaniyeleri;

    public TrendyolApiServisi(
        HttpClient? httpClient = null,
        int rateLimitBeklemeMs = 800,
        int[]? retryBeklemeSaniyeleri = null)
    {
        _httpClient = httpClient ?? SharedHttpClient;
        _rateLimitBeklemeMs = Math.Max(0, rateLimitBeklemeMs);
        _retryBeklemeSaniyeleri = retryBeklemeSaniyeleri is { Length: > 0 }
            ? retryBeklemeSaniyeleri
            : VarsayilanRetrySaniyeleri;
    }

    public async Task<(bool Basarili, string Mesaj)> BaglantiTestEtAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken = default)
    {
        KimlikBilgileriniDogrula(supplierId, apiKey, apiSecret);

        var url = $"{OnayliUrunlerUrl(supplierId)}?page=0&size=1";
        using var doc = await GetJsonAsync(url, supplierId, apiKey, apiSecret, null, cancellationToken);

        var toplamUrun = OkuInt(doc.RootElement, "totalElements") ?? 0;
        return (true, $"Trendyol Partner API bağlantısı doğrulandı. Hesapta {toplamUrun:N0} onaylı ürün bulundu.");
    }

    public async Task<List<TrendyolUrunDto>> UrunleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        KimlikBilgileriniDogrula(supplierId, apiKey, apiSecret);

        var sonuc = new List<TrendyolUrunDto>();
        var page = 0;
        var totalPages = 1;
        string? sonrakiSayfaToken = null;

        while (page < totalPages)
        {
            if (page > 0 && _rateLimitBeklemeMs > 0)
                await Task.Delay(_rateLimitBeklemeMs, cancellationToken);

            // Product v2: page x size en fazla 10.000 olabilir; sonrasında nextPageToken ile devam edilir.
            var sayfaParametresi = page * UrunSayfaBoyutu < UrunSayfalamaSiniri
                ? $"page={page}"
                : $"nextPageToken={Uri.EscapeDataString(sonrakiSayfaToken ?? string.Empty)}";
            var url = $"{OnayliUrunlerUrl(supplierId)}?{sayfaParametresi}&size={UrunSayfaBoyutu}";
            progress?.Report($"Trendyol ürünleri çekiliyor (Sayfa {page + 1}/{Math.Max(1, totalPages)})...");

            using var doc = await GetJsonAsync(url, supplierId, apiKey, apiSecret, progress, cancellationToken);
            totalPages = OkuInt(doc.RootElement, "totalPages") ?? 1;
            sonrakiSayfaToken = OkuString(doc.RootElement, "nextPageToken");

            if (!doc.RootElement.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Array ||
                content.GetArrayLength() == 0)
                break;

            foreach (var icerik in content.EnumerateArray())
                sonuc.AddRange(UrunIceriginiCoz(icerik));

            page++;

            if (page * UrunSayfaBoyutu >= UrunSayfalamaSiniri && string.IsNullOrWhiteSpace(sonrakiSayfaToken))
                break;
        }

        var stokluSayisi = sonuc.Count(u => u.StokAdedi > 0);
        var stoksuzSayisi = sonuc.Count - stokluSayisi;
        progress?.Report(
            $"Ürün taraması tamamlandı: {page} sayfa tarandı, {sonuc.Count} onaylı ürün döndü ({stokluSayisi} stoklu, {stoksuzSayisi} stok=0).");

        return sonuc;
    }

    /// <summary>
    /// Product v2 yanıtındaki bir içeriği (content) çözer. Başlık, marka ve kategori içerik düzeyinde;
    /// stok kodu, fiyat, stok ve komisyon ise içeriğin altındaki varyantlarda (variants) bulunur.
    /// </summary>
    private static IEnumerable<TrendyolUrunDto> UrunIceriginiCoz(JsonElement icerik)
    {
        if (!icerik.TryGetProperty("variants", out var varyantlar) || varyantlar.ValueKind != JsonValueKind.Array)
            yield break;

        var baslik = OkuString(icerik, "title");
        var kategori = OkuAltString(icerik, "category", "name") ?? "Genel";
        var marka = OkuAltString(icerik, "brand", "name");

        foreach (var varyant in varyantlar.EnumerateArray())
        {
            // Trendyol stok kodu tanımlanmamış ürünlerde boş metin döndürebilir; bu durumda barkoda geçilir.
            var sku = new[]
            {
                OkuString(varyant, "stockCode"),
                OkuString(varyant, "barcode"),
                OkuString(icerik, "productMainId")
            }.FirstOrDefault(kod => !string.IsNullOrWhiteSpace(kod));

            if (string.IsNullOrWhiteSpace(sku))
                continue;

            var satisFiyati = OkuAltDecimal(varyant, "price", "salePrice")
                              ?? OkuAltDecimal(varyant, "price", "listPrice")
                              ?? 0m;
            if (satisFiyati <= 0)
                continue;

            yield return new TrendyolUrunDto
            {
                Sku = sku.Trim(),
                Baslik = baslik ?? sku.Trim(),
                Kategori = kategori,
                Marka = marka,
                SatisFiyati = satisFiyati,
                StokAdedi = (int)Math.Max(0m, OkuAltDecimal(varyant, "stock", "quantity") ?? 0m),
                KomisyonOrani = OkuDecimal(varyant, "commission"),
                AktifMi = !(OkuBool(varyant, "archived") ?? false)
                          && !(OkuBool(varyant, "locked") ?? false)
                          && !(OkuBool(varyant, "blacklisted") ?? false)
            };
        }
    }

    private static string OnayliUrunlerUrl(string supplierId) =>
        $"{BaseUrl}/product/sellers/{Uri.EscapeDataString(supplierId.Trim())}/products/approved";

    public async Task<List<TrendyolSiparisDto>> SiparisleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        DateTime baslangic,
        DateTime bitis,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        KimlikBilgileriniDogrula(supplierId, apiKey, apiSecret);

        if (bitis < baslangic)
            throw new ArgumentException("Bitiş tarihi başlangıç tarihinden önce olamaz.", nameof(bitis));

        var sonuc = new List<TrendyolSiparisDto>();
        var sid = Uri.EscapeDataString(supplierId.Trim());
        var dilimler = TarihDilimlerineAyir(baslangic, bitis, DilimGunSayisi);
        var istekSayisi = 0;

        progress?.Report(
            $"Siparişler taranıyor ({baslangic:dd.MM.yyyy} - {bitis:dd.MM.yyyy}, {dilimler.Count} pencere × {DilimGunSayisi} gün)...");

        foreach (var (dilimBas, dilimBit) in dilimler)
        {
            var startMs = UnixMs(dilimBas);
            var endMs = UnixMs(dilimBit);
            var page = 0;
            var totalPages = 1;

            while (page < totalPages)
            {
                if (istekSayisi > 0 && _rateLimitBeklemeMs > 0)
                    await Task.Delay(_rateLimitBeklemeMs, cancellationToken);

                var url = $"{BaseUrl}/order/sellers/{sid}/orders?startDate={startMs}&endDate={endMs}&page={page}&size=200";
                progress?.Report($"Siparişler çekiliyor ({dilimBas:dd.MM.yyyy} - {dilimBit:dd.MM.yyyy}, Sayfa {page + 1})...");

                using var doc = await GetJsonAsync(url, supplierId, apiKey, apiSecret, progress, cancellationToken);
                istekSayisi++;
                totalPages = OkuInt(doc.RootElement, "totalPages") ?? 1;

                if (!doc.RootElement.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                    break;

                var sayfaAdedi = 0;
                foreach (var pkg in content.EnumerateArray())
                {
                    sayfaAdedi++;
                    var siparisNo = OkuString(pkg, "orderNumber");
                    if (string.IsNullOrWhiteSpace(siparisNo))
                        continue;

                    var orderDateMs = OkuLong(pkg, "orderDate");
                    var siparisTarihi = orderDateMs.HasValue
                        ? DateTimeOffset.FromUnixTimeMilliseconds(orderDateMs.Value).LocalDateTime
                        : dilimBas;

                    var rawStatus = OkuString(pkg, "shipmentPackageStatus") ?? OkuString(pkg, "status") ?? string.Empty;
                    var durum = SiparisDurumuCoz(rawStatus);
                    var kargoFirmasi = KargoFirmasiNormalize(OkuString(pkg, "cargoProviderName"));
                    var totalPrice = OkuDecimal(pkg, "totalPrice") ?? OkuDecimal(pkg, "grossAmount") ?? 0m;

                    var agreedDeliveryMs = OkuLong(pkg, "agreedDeliveryDate");
                    var originShipMs = OkuLong(pkg, "originShipmentDate");
                    var zamaninda = !(agreedDeliveryMs.HasValue && originShipMs.HasValue && originShipMs.Value > agreedDeliveryMs.Value);

                    if (pkg.TryGetProperty("lines", out var lines) && lines.ValueKind == JsonValueKind.Array && lines.GetArrayLength() > 0)
                    {
                        var satirIdx = 0;
                        foreach (var line in lines.EnumerateArray())
                        {
                            // Product v2 ile uyumlu: boş merchantSku döndüğünde barkoda geçilir
                            var sku = new[]
                            {
                                OkuString(line, "merchantSku"),
                                OkuString(line, "barcode"),
                                OkuString(line, "sku")
                            }.FirstOrDefault(kod => !string.IsNullOrWhiteSpace(kod)) ?? "BILINMEYEN-SKU";
                            var satirFiyat = OkuDecimal(line, "price") ?? OkuDecimal(line, "amount") ?? totalPrice;
                            if (satirFiyat <= 0) satirFiyat = Math.Max(1m, totalPrice);

                            var benzersizSiparisNo = lines.GetArrayLength() == 1
                                ? siparisNo.Trim()
                                : $"{siparisNo.Trim()}-{satirIdx + 1}";

                            sonuc.Add(new TrendyolSiparisDto
                            {
                                SiparisNo = benzersizSiparisNo,
                                UrunSku = sku.Trim(),
                                UrunBaslik = OkuString(line, "productName") ?? sku.Trim(),
                                SatisFiyati = satirFiyat,
                                SiparisTarihi = siparisTarihi,
                                Durum = durum,
                                ZamanindaTeslimMi = zamaninda,
                                KargoFirmasi = kargoFirmasi,
                                Desi = Math.Max(0.5m, OkuDecimal(line, "dimensionalWeight") ?? 1m)
                            });
                            satirIdx++;
                        }
                    }
                    else if (totalPrice > 0)
                    {
                        sonuc.Add(new TrendyolSiparisDto
                        {
                            SiparisNo = siparisNo.Trim(),
                            UrunSku = "TY-GENEL",
                            UrunBaslik = $"Trendyol Sipariş {siparisNo}",
                            SatisFiyati = totalPrice,
                            SiparisTarihi = siparisTarihi,
                            Durum = durum,
                            ZamanindaTeslimMi = zamaninda,
                            KargoFirmasi = kargoFirmasi,
                            Desi = 1m
                        });
                    }
                }

                if (sayfaAdedi == 0)
                    break;

                page++;
            }
        }

        progress?.Report(
            $"Sipariş taraması tamamlandı: {dilimler.Count} pencere ({istekSayisi} istek) tarandı, {sonuc.Count} ham sipariş satırı döndü.");

        if (sonuc.Count == 0 && (bitis.Date - baslangic.Date).TotalDays > 90)
        {
            progress?.Report(
                "[BİLGİ] Trendyol Orders API genellikle yalnızca son 1–3 aylık aktif dönem siparişlerini döndürür; seçili aralıkta hesapta sipariş yoksa 0 kayıt döner.");
        }

        return sonuc;
    }

    /// <summary>
    /// Trendyol settlements uç noktası tekil transactionType gerektirdiğinden,
    /// her 14 günlük pencere için Sale ve Return tiplerini ayrı isteklerle çekip tek listede birleştirir.
    /// </summary>
    public async Task<List<TrendyolHakedisHareketiDto>> HakedisleriCekAsync(
        string supplierId,
        string apiKey,
        string apiSecret,
        DateTime baslangic,
        DateTime bitis,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        KimlikBilgileriniDogrula(supplierId, apiKey, apiSecret);

        if (bitis < baslangic)
            throw new ArgumentException("Bitiş tarihi başlangıç tarihinden önce olamaz.", nameof(bitis));

        var sonuc = new List<TrendyolHakedisHareketiDto>();
        var sid = Uri.EscapeDataString(supplierId.Trim());
        var dilimler = TarihDilimlerineAyir(baslangic, bitis, DilimGunSayisi);
        var istekSayisi = 0;

        progress?.Report(
            $"Hakediş hareketleri (Sale & Return) taranıyor ({baslangic:dd.MM.yyyy} - {bitis:dd.MM.yyyy}, {dilimler.Count} pencere)...");

        foreach (var (dilimBas, dilimBit) in dilimler)
        {
            var startMs = UnixMs(dilimBas);
            var endMs = UnixMs(dilimBit);

            foreach (var islemTipi in HakedisIslemTipleri)
            {
                var page = 0;
                var totalPages = 1;

                while (page < totalPages)
                {
                    if (istekSayisi > 0 && _rateLimitBeklemeMs > 0)
                        await Task.Delay(_rateLimitBeklemeMs, cancellationToken);

                    var url = $"{BaseUrl}/finance/che/sellers/{sid}/settlements" +
                              $"?startDate={startMs}&endDate={endMs}&transactionType={islemTipi}&page={page}&size=500";
                    progress?.Report($"Hakediş ({islemTipi}) çekiliyor ({dilimBas:dd.MM.yyyy} - {dilimBit:dd.MM.yyyy}, Sayfa {page + 1})...");

                    using var doc = await GetJsonAsync(url, supplierId, apiKey, apiSecret, progress, cancellationToken);
                    istekSayisi++;
                    totalPages = OkuInt(doc.RootElement, "totalPages") ?? 1;

                    if (!doc.RootElement.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                        break;

                    var sayfaAdedi = 0;
                    foreach (var item in content.EnumerateArray())
                    {
                        sayfaAdedi++;
                        var siparisNo = OkuString(item, "orderNumber");
                        if (string.IsNullOrWhiteSpace(siparisNo))
                            continue;

                        var txDateMs = OkuLong(item, "transactionDate");
                        var payDateMs = OkuLong(item, "paymentDate");

                        sonuc.Add(new TrendyolHakedisHareketiDto
                        {
                            SiparisNo = siparisNo.Trim(),
                            IslemTipi = OkuString(item, "transactionType") ?? islemTipi,
                            AlacakTutari = OkuDecimal(item, "credit") ?? 0m,
                            BorcTutari = OkuDecimal(item, "debt") ?? 0m,
                            KomisyonOrani = OkuDecimal(item, "commissionRate"),
                            KomisyonTutari = OkuDecimal(item, "commissionAmount"),
                            IslemTarihi = txDateMs.HasValue
                                ? DateTimeOffset.FromUnixTimeMilliseconds(txDateMs.Value).LocalDateTime
                                : dilimBas,
                            OdemeTarihi = payDateMs.HasValue
                                ? DateTimeOffset.FromUnixTimeMilliseconds(payDateMs.Value).LocalDateTime
                                : null
                        });
                    }

                    if (sayfaAdedi == 0)
                        break;

                    page++;
                }
            }
        }

        var saleAdet = sonuc.Count(h => string.Equals(h.IslemTipi, "Sale", StringComparison.OrdinalIgnoreCase));
        var returnAdet = sonuc.Count(h => string.Equals(h.IslemTipi, "Return", StringComparison.OrdinalIgnoreCase));
        progress?.Report(
            $"Hakediş taraması tamamlandı: {dilimler.Count} pencere ({istekSayisi} istek) tarandı, {sonuc.Count} ham hareket (Sale: {saleAdet}, Return: {returnAdet}) döndü.");

        return sonuc;
    }

    private async Task<JsonDocument> GetJsonAsync(
        string url,
        string supplierId,
        string apiKey,
        string apiSecret,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var maxDeneme = _retryBeklemeSaniyeleri.Length;
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey.Trim()}:{apiSecret.Trim()}"));

        for (var deneme = 0; deneme <= maxDeneme; deneme++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
            request.Headers.TryAddWithoutValidation("User-Agent", $"{supplierId.Trim()} - SelfIntegration");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TrendyolApiException("Trendyol Partner API isteği zaman aşımına uğradı. İnternet bağlantınızı kontrol edin.", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new TrendyolApiException($"Trendyol Partner API sunucusuna bağlanılamadı: {ex.Message}", ex);
            }

            using (response)
            {
                var statusCode = (int)response.StatusCode;
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    var mesaj = $"Trendyol API kimlik doğrulama/yetki hatası (HTTP {statusCode}). Supplier ID, API Key ve API Secret bilgilerinizi kontrol edin.";
                    progress?.Report($"[HTTP {statusCode}] {mesaj}");
                    throw new TrendyolApiException(mesaj, statusCode);
                }

                if (response.StatusCode == (HttpStatusCode)429)
                {
                    if (deneme < maxDeneme)
                    {
                        var bekleme = RetryBeklemeSuresiHesapla(response, deneme);
                        progress?.Report(
                            $"HTTP 429 hız sınırı algılandı — {bekleme.TotalSeconds:N0} sn beklenip tekrar denenecek ({deneme + 1}/{maxDeneme})...");
                        if (bekleme > TimeSpan.Zero)
                            await Task.Delay(bekleme, cancellationToken);
                        continue;
                    }

                    throw new TrendyolApiException(
                        $"Trendyol API hız sınırı (HTTP 429 Too Many Requests) {maxDeneme} otomatik tekrar denemesine rağmen aşıldı. Lütfen biraz sonra tekrar deneyin.",
                        statusCode);
                }

                if (response.StatusCode == HttpStatusCode.UpgradeRequired)
                {
                    var tamDetay = string.IsNullOrWhiteSpace(body) ? "Yanıt gövdesi boş." : body.Trim();
                    progress?.Report($"[HTTP 426] Trendyol yanıt gövdesi: {tamDetay}");
                    throw new TrendyolApiException(
                        $"Trendyol bu ürün endpoint sürümünü güncellediği için HTTP 426 döndü; kayıtlı yerel ürünler korundu. Detay: {tamDetay}",
                        statusCode);
                }

                if (!response.IsSuccessStatusCode)
                {
                    var tamGovde = string.IsNullOrWhiteSpace(body) ? (response.ReasonPhrase ?? "Bilinmeyen hata") : body.Trim();
                    progress?.Report($"[HTTP {statusCode}] Trendyol API hatası: {tamGovde}");
                    throw new TrendyolApiException(
                        $"Trendyol API isteği başarısız oldu (HTTP {statusCode}): {tamGovde}",
                        statusCode);
                }

                try
                {
                    return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                }
                catch (JsonException ex)
                {
                    throw new TrendyolApiException("Trendyol API JSON yanıtı ayrıştırılamadı.", ex, statusCode);
                }
            }
        }

        throw new TrendyolApiException("Trendyol API isteği tamamlanamadı.", 429);
    }

    private TimeSpan RetryBeklemeSuresiHesapla(HttpResponseMessage response, int denemeIndeksi)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter is not null)
        {
            if (retryAfter.Delta.HasValue && retryAfter.Delta.Value > TimeSpan.Zero)
                return retryAfter.Delta.Value <= TimeSpan.FromSeconds(60)
                    ? retryAfter.Delta.Value
                    : TimeSpan.FromSeconds(60);

            if (retryAfter.Date.HasValue)
            {
                var fark = retryAfter.Date.Value - DateTimeOffset.UtcNow;
                if (fark > TimeSpan.Zero)
                    return fark <= TimeSpan.FromSeconds(60) ? fark : TimeSpan.FromSeconds(60);
            }
        }

        var saniye = _retryBeklemeSaniyeleri[Math.Min(denemeIndeksi, _retryBeklemeSaniyeleri.Length - 1)];
        return TimeSpan.FromSeconds(Math.Max(0, saniye));
    }

    private static void KimlikBilgileriniDogrula(string supplierId, string apiKey, string apiSecret)
    {
        if (string.IsNullOrWhiteSpace(supplierId) ||
            string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new TrendyolApiException(
                "Trendyol Supplier ID, API Key ve API Secret alanlarının tamamı doldurulmalıdır.");
        }
    }

    private static List<(DateTime Baslangic, DateTime Bitis)> TarihDilimlerineAyir(
        DateTime baslangic,
        DateTime bitis,
        int gunDilimi)
    {
        var dilimler = new List<(DateTime, DateTime)>();
        var cur = baslangic.Date;
        var son = bitis.Date.AddDays(1).AddTicks(-1);

        while (cur <= son)
        {
            var next = cur.AddDays(gunDilimi).AddTicks(-1);
            if (next > son) next = son;
            dilimler.Add((cur, next));
            cur = cur.AddDays(gunDilimi);
        }

        return dilimler;
    }

    private static long UnixMs(DateTime dt) =>
        new DateTimeOffset(dt.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dt, DateTimeKind.Local) : dt)
            .ToUnixTimeMilliseconds();

    private static SiparisDurumu SiparisDurumuCoz(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "delivered" => SiparisDurumu.TeslimEdildi,
        "shipped" or "invoiced" => SiparisDurumu.Kargoda,
        "created" or "picking" or "awaiting" => SiparisDurumu.Hazirlaniyor,
        "returned" or "undelivered" => SiparisDurumu.IadeEdildi,
        "cancelled" or "canceled" => SiparisDurumu.Iptal,
        _ => SiparisDurumu.TeslimEdildi
    };

    private static string KargoFirmasiNormalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "TEX";

        var t = raw.Trim();
        if (t.Contains("Trendyol Express", StringComparison.OrdinalIgnoreCase) || t.Contains("TEX", StringComparison.OrdinalIgnoreCase))
            return "TEX";
        if (t.Contains("Yurtiçi", StringComparison.OrdinalIgnoreCase))
            return "Yurtiçi (YK)";
        if (t.Contains("Aras", StringComparison.OrdinalIgnoreCase))
            return "Aras";
        if (t.Contains("Sürat", StringComparison.OrdinalIgnoreCase))
            return "Sürat";
        if (t.Contains("PTT", StringComparison.OrdinalIgnoreCase))
            return "PTT";
        if (t.Contains("Kolay Gelsin", StringComparison.OrdinalIgnoreCase))
            return "Kolay Gelsin";
        if (t.Contains("DHL", StringComparison.OrdinalIgnoreCase) || t.Contains("MNG", StringComparison.OrdinalIgnoreCase))
            return "DHL eCommerce";
        if (t.Contains("Horoz", StringComparison.OrdinalIgnoreCase))
            return "Horoz";
        if (t.Contains("CEVA", StringComparison.OrdinalIgnoreCase))
            return "CEVA";

        return DataSeeder.NormalizeCarrierName(t);
    }

    private static string? OkuString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? OkuAltString(JsonElement el, string nesne, string prop) =>
        el.TryGetProperty(nesne, out var alt) && alt.ValueKind == JsonValueKind.Object ? OkuString(alt, prop) : null;

    private static decimal? OkuAltDecimal(JsonElement el, string nesne, string prop) =>
        el.TryGetProperty(nesne, out var alt) && alt.ValueKind == JsonValueKind.Object ? OkuDecimal(alt, prop) : null;

    private static int? OkuInt(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)) return i;
        if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static long? OkuLong(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l)) return l;
        if (v.ValueKind == JsonValueKind.String && long.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static decimal? OkuDecimal(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
        if (v.ValueKind == JsonValueKind.String && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var s)) return s;
        return null;
    }

    private static bool? OkuBool(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }
}
