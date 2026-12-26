using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Repositories;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.Services.Campaigns;

/// <summary>
/// 5 kampanya tipini çok biçimli olarak yöneten, CRUD ve çifte indirim çakışma kontrolü yapan servis arayüzü.
/// </summary>
public interface IKampanyaServisi
{
    KampanyaBase KampanyaNesnesiOlustur(KampanyaKaydi kayit);

    Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        KampanyaKaydi kayit,
        decimal? orijinalSatisFiyati = null,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default);

    Task<List<string>> CifteIndirimCakismasiKontrolEtAsync(
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        int? urunId = null,
        int? urunSetiId = null,
        int? haricKampanyaId = null,
        CancellationToken cancellationToken = default);

    Task<List<KampanyaKaydi>> TumunuGetirAsync(CancellationToken cancellationToken = default);
    Task<KampanyaKaydi?> IdIleGetirAsync(int id, CancellationToken cancellationToken = default);
    Task<KampanyaKaydi> EkleAsync(KampanyaKaydi kayit, bool otomatikSimuleEt = true, CancellationToken cancellationToken = default);
    Task<KampanyaKaydi> GuncelleAsync(KampanyaKaydi kayit, bool otomatikSimuleEt = true, CancellationToken cancellationToken = default);
    Task SilAsync(int id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kampanya simülasyonu, çifte indirim çakışma kontrolü ve veritabanı CRUD servisi.
/// </summary>
public class KampanyaServisi : IKampanyaServisi
{
    private readonly AppDbContext _context;
    private readonly IRepository<KampanyaKaydi> _repository;
    private readonly IKarHesaplamaServisi _karServisi;
    private readonly ISetServisi _setServisi;

    public KampanyaServisi(
        AppDbContext context,
        IKarHesaplamaServisi karServisi,
        ISetServisi setServisi,
        IRepository<KampanyaKaydi>? repository = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _karServisi = karServisi ?? throw new ArgumentNullException(nameof(karServisi));
        _setServisi = setServisi ?? throw new ArgumentNullException(nameof(setServisi));
        _repository = repository ?? new GenericRepository<KampanyaKaydi>(context);
    }

    /// <summary>
    /// KampanyaKaydi verisine göre ilgili somut KampanyaBase alt sınıfını üretir (Polymorphic Factory).
    /// </summary>
    public KampanyaBase KampanyaNesnesiOlustur(KampanyaKaydi kayit)
    {
        ArgumentNullException.ThrowIfNull(kayit);

        return kayit.KampanyaTipi switch
        {
            KampanyaTipi.OrtakFinansman => new OrtakFinansmanKampanyasi(
                _karServisi,
                kayit.KampanyaAdi,
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.IndirimOrani,
                kayit.TrendyolKatkiOrani ?? 0m,
                kayit.Notlar),

            KampanyaTipi.KomisyonIndirimli => new KomisyonIndirimliKampanya(
                _karServisi,
                kayit.KampanyaAdi,
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.IndirimOrani,
                kayit.KampanyaKomisyonOrani,
                kayit.Notlar),

            KampanyaTipi.Kupon => new KuponKampanyasi(
                _karServisi,
                kayit.KampanyaAdi,
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.IndirimOrani,
                kayit.KuponSaticiPayiOrani,
                kayit.Notlar),

            KampanyaTipi.FlasIndirim => new FlasIndirimKampanyasi(
                _karServisi,
                kayit.KampanyaAdi,
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.IndirimOrani,
                kayit.Notlar),

            KampanyaTipi.SepetBuyutme => new SepetBuyutmeKampanyasi(
                _setServisi,
                kayit.KampanyaAdi,
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.IndirimOrani,
                kayit.Notlar),

            _ => throw new NotSupportedException($"Desteklenmeyen kampanya tipi: {kayit.KampanyaTipi}")
        };
    }

    public async Task<KampanyaSimulasyonSonucDto> SimuleEtAsync(
        KampanyaKaydi kayit,
        decimal? orijinalSatisFiyati = null,
        bool zamanindaTeslimMi = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kayit);

        var (hedefId, efektifOrijinalFiyat) = await HedefVeFiyatCozAsync(kayit, orijinalSatisFiyati, cancellationToken);

        // Çok biçimli çağrı: KampanyaBase referansı üzerinden somut alt sınıfın SimuleEtAsync metodu çalışır
        KampanyaBase kampanya = KampanyaNesnesiOlustur(kayit);
        var sonuc = await kampanya.SimuleEtAsync(hedefId, efektifOrijinalFiyat, zamanindaTeslimMi, cancellationToken);

        // Aynı ürün/set için tarih çakışması (çifte indirim riski) kontrolü
        var cakisUyarilari = await CifteIndirimCakismasiKontrolEtAsync(
            kayit.BaslangicTarihi,
            kayit.BitisTarihi,
            kayit.UrunId,
            kayit.UrunSetiId,
            kayit.Id > 0 ? kayit.Id : null,
            cancellationToken);

        sonuc.Uyarilar.AddRange(cakisUyarilari);
        return sonuc;
    }

    /// <summary>
    /// Aynı ürün veya setin verilen tarih aralığında başka bir aktif kampanyayla çakışıp çakışmadığını kontrol eder.
    /// (Existing.BaslangicTarihi &lt;= bitisTarihi AND Existing.BitisTarihi &gt;= baslangicTarihi)
    /// </summary>
    public async Task<List<string>> CifteIndirimCakismasiKontrolEtAsync(
        DateTime baslangicTarihi,
        DateTime bitisTarihi,
        int? urunId = null,
        int? urunSetiId = null,
        int? haricKampanyaId = null,
        CancellationToken cancellationToken = default)
    {
        var uyarilar = new List<string>();

        if (urunId.HasValue)
        {
            var cakisanUrunKampanyalari = await _context.KampanyaKayitlari
                .AsNoTracking()
                .Where(k =>
                    k.AktifMi &&
                    k.UrunId == urunId.Value &&
                    (!haricKampanyaId.HasValue || k.Id != haricKampanyaId.Value) &&
                    k.BaslangicTarihi <= bitisTarihi &&
                    k.BitisTarihi >= baslangicTarihi)
                .Select(k => new { k.KampanyaAdi, k.BaslangicTarihi, k.BitisTarihi })
                .ToListAsync(cancellationToken);

            foreach (var c in cakisanUrunKampanyalari)
            {
                uyarilar.Add(
                    $"Çifte İndirim Riski: Bu ürün halihazırda '{c.KampanyaAdi}' ({c.BaslangicTarihi:dd.MM.yyyy} - {c.BitisTarihi:dd.MM.yyyy}) kampanyasına dahil (tarih çakışması).");
            }
        }

        if (urunSetiId.HasValue)
        {
            var cakisanSetKampanyalari = await _context.KampanyaKayitlari
                .AsNoTracking()
                .Where(k =>
                    k.AktifMi &&
                    k.UrunSetiId == urunSetiId.Value &&
                    (!haricKampanyaId.HasValue || k.Id != haricKampanyaId.Value) &&
                    k.BaslangicTarihi <= bitisTarihi &&
                    k.BitisTarihi >= baslangicTarihi)
                .Select(k => new { k.KampanyaAdi, k.BaslangicTarihi, k.BitisTarihi })
                .ToListAsync(cancellationToken);

            foreach (var c in cakisanSetKampanyalari)
            {
                uyarilar.Add(
                    $"Çifte İndirim Riski: Bu set halihazırda '{c.KampanyaAdi}' ({c.BaslangicTarihi:dd.MM.yyyy} - {c.BitisTarihi:dd.MM.yyyy}) kampanyasına dahil (tarih çakışması).");
            }
        }

        return uyarilar;
    }

    public async Task<List<KampanyaKaydi>> TumunuGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.KampanyaKayitlari
            .AsNoTracking()
            .Include(k => k.Urun)
            .Include(k => k.UrunSeti)
            .OrderByDescending(k => k.BaslangicTarihi)
            .ToListAsync(cancellationToken);
    }

    public async Task<KampanyaKaydi?> IdIleGetirAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.KampanyaKayitlari
            .Include(k => k.Urun)
            .Include(k => k.UrunSeti)
            .FirstOrDefaultAsync(k => k.Id == id, cancellationToken);
    }

    public async Task<KampanyaKaydi> EkleAsync(
        KampanyaKaydi kayit,
        bool otomatikSimuleEt = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kayit);

        if (otomatikSimuleEt && (kayit.UrunId.HasValue || kayit.UrunSetiId.HasValue))
        {
            var simulasyon = await SimuleEtAsync(kayit, cancellationToken: cancellationToken);
            kayit.SimuleNetKar = simulasyon.NetKar;
        }

        await _repository.AddAsync(kayit, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return kayit;
    }

    public async Task<KampanyaKaydi> GuncelleAsync(
        KampanyaKaydi kayit,
        bool otomatikSimuleEt = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kayit);

        if (otomatikSimuleEt && (kayit.UrunId.HasValue || kayit.UrunSetiId.HasValue))
        {
            var simulasyon = await SimuleEtAsync(kayit, cancellationToken: cancellationToken);
            kayit.SimuleNetKar = simulasyon.NetKar;
        }

        await _repository.UpdateAsync(kayit, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return kayit;
    }

    public async Task SilAsync(int id, CancellationToken cancellationToken = default)
    {
        var kayit = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={id} olan kampanya kaydı bulunamadı.");

        await _repository.DeleteAsync(kayit, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
    }

    private async Task<(int HedefId, decimal OrijinalFiyat)> HedefVeFiyatCozAsync(
        KampanyaKaydi kayit,
        decimal? orijinalSatisFiyati,
        CancellationToken cancellationToken)
    {
        if (kayit.KampanyaTipi == KampanyaTipi.SepetBuyutme)
        {
            if (!kayit.UrunSetiId.HasValue)
                throw new ArgumentException("Sepet Büyütme kampanyası için bir ürün seti (UrunSetiId) seçilmelidir.");

            var set = await _context.UrunSetleri
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == kayit.UrunSetiId.Value, cancellationToken)
                ?? throw new KeyNotFoundException($"ID={kayit.UrunSetiId.Value} olan ürün seti bulunamadı.");

            return (set.Id, orijinalSatisFiyati ?? set.SatisFiyati);
        }

        if (!kayit.UrunId.HasValue)
            throw new ArgumentException($"{kayit.KampanyaTipi} kampanyası için bir ürün (UrunId) seçilmelidir.");

        var urun = await _context.Urunler
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == kayit.UrunId.Value, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={kayit.UrunId.Value} olan ürün bulunamadı.");

        return (urun.Id, orijinalSatisFiyati ?? urun.SatisFiyati);
    }
}
