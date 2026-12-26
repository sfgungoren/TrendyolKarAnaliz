using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Repositories;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Ürün kataloğu CRUD, filtreleme ve set-senkronlu stok yönetimi servis arayüzü.
/// </summary>
public interface IUrunServisi
{
    Task<List<Urun>> TumunuGetirAsync(CancellationToken cancellationToken = default);
    Task<Urun?> IdIleGetirAsync(int id, CancellationToken cancellationToken = default);
    Task<Urun?> SkuIleGetirAsync(string trendyolSku, CancellationToken cancellationToken = default);

    Task<List<Urun>> AraVeFiltreleAsync(
        string? aramaMetni = null,
        string? kategori = null,
        bool? sadeceAktif = null,
        bool? sadeceDusukStok = null,
        int dusukStokEsigi = 20,
        CancellationToken cancellationToken = default);

    Task<Urun> EkleAsync(Urun urun, CancellationToken cancellationToken = default);
    Task<Urun> GuncelleAsync(Urun urun, CancellationToken cancellationToken = default);
    Task SilAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ürün stoğunu günceller; stok 0'a düştüyse bağlı setleri otomatik pasife çeker
    /// ve pasife çekilen set sayısını döner.
    /// </summary>
    Task<int> StokGuncelleAsync(int urunId, int yeniStokAdedi, CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirtilen adette stok düşer; yetersiz stokta <see cref="YetersizStokException"/> fırlatır.
    /// </summary>
    Task<int> StokDusAsync(int urunId, int dusulecekAdet, CancellationToken cancellationToken = default);
}

/// <summary>
/// Ürün yönetimi ve stok-set senkronizasyonu iş mantığı servisi.
/// </summary>
public class UrunServisi : IUrunServisi
{
    private readonly AppDbContext _context;
    private readonly IRepository<Urun> _repository;
    private readonly ISetServisi _setServisi;

    public UrunServisi(
        AppDbContext context,
        ISetServisi setServisi,
        IRepository<Urun>? repository = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _setServisi = setServisi ?? throw new ArgumentNullException(nameof(setServisi));
        _repository = repository ?? new GenericRepository<Urun>(context);
    }

    public async Task<List<Urun>> TumunuGetirAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Urunler
            .AsNoTracking()
            .OrderBy(u => u.TrendyolSku)
            .ToListAsync(cancellationToken);
    }

    public async Task<Urun?> IdIleGetirAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _repository.GetByIdAsync(id, cancellationToken);
    }

    public async Task<Urun?> SkuIleGetirAsync(string trendyolSku, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(trendyolSku))
            return null;

        var sku = trendyolSku.Trim();
        return await _context.Urunler
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.TrendyolSku == sku, cancellationToken);
    }

    public async Task<List<Urun>> AraVeFiltreleAsync(
        string? aramaMetni = null,
        string? kategori = null,
        bool? sadeceAktif = null,
        bool? sadeceDusukStok = null,
        int dusukStokEsigi = 20,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Urunler.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(kategori))
        {
            var kat = kategori.Trim();
            query = query.Where(u => u.Kategori == kat);
        }

        if (sadeceAktif.HasValue)
            query = query.Where(u => u.AktifMi == sadeceAktif.Value);

        if (sadeceDusukStok == true)
            query = query.Where(u => u.StokAdedi <= dusukStokEsigi);

        var sonuc = await query.OrderBy(u => u.TrendyolSku).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(aramaMetni))
        {
            var aranan = aramaMetni.Trim();
            sonuc = sonuc
                .Where(u =>
                    u.Baslik.Contains(aranan, StringComparison.OrdinalIgnoreCase) ||
                    u.TrendyolSku.Contains(aranan, StringComparison.OrdinalIgnoreCase) ||
                    (u.Marka is not null && u.Marka.Contains(aranan, StringComparison.OrdinalIgnoreCase)) ||
                    (u.Etiketler is not null && u.Etiketler.Contains(aranan, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        return sonuc;
    }

    public async Task<Urun> EkleAsync(Urun urun, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urun);

        var skuVarMi = await _context.Urunler
            .AnyAsync(u => u.TrendyolSku == urun.TrendyolSku, cancellationToken);

        if (skuVarMi)
            throw new InvalidOperationException($"'{urun.TrendyolSku}' SKU koduna sahip bir ürün zaten mevcut.");

        await _repository.AddAsync(urun, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return urun;
    }

    public async Task<Urun> GuncelleAsync(Urun urun, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(urun);

        await _repository.UpdateAsync(urun, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        if (urun.StokAdedi <= 0)
            await _setServisi.StokKontrolVeSetPasifleAsync(urun.Id, cancellationToken);

        return urun;
    }

    public async Task SilAsync(int id, CancellationToken cancellationToken = default)
    {
        var urun = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"ID={id} olan ürün bulunamadı.");

        await _repository.DeleteAsync(urun, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> StokGuncelleAsync(
        int urunId,
        int yeniStokAdedi,
        CancellationToken cancellationToken = default)
    {
        var urun = await _context.Urunler.FindAsync([urunId], cancellationToken)
            ?? throw new KeyNotFoundException($"ID={urunId} olan ürün bulunamadı.");

        urun.StokAdedi = yeniStokAdedi;
        await _context.SaveChangesAsync(cancellationToken);

        if (urun.StokAdedi <= 0)
            return await _setServisi.StokKontrolVeSetPasifleAsync(urunId, cancellationToken);

        return 0;
    }

    public async Task<int> StokDusAsync(
        int urunId,
        int dusulecekAdet,
        CancellationToken cancellationToken = default)
    {
        if (dusulecekAdet <= 0)
            throw new ArgumentException("Düşülecek stok adedi sıfırdan büyük olmalıdır.", nameof(dusulecekAdet));

        var urun = await _context.Urunler.FindAsync([urunId], cancellationToken)
            ?? throw new KeyNotFoundException($"ID={urunId} olan ürün bulunamadı.");

        if (urun.StokAdedi < dusulecekAdet)
            throw new YetersizStokException(urun.Id, urun.Baslik, urun.StokAdedi, dusulecekAdet);

        urun.StokAdedi -= dusulecekAdet;
        await _context.SaveChangesAsync(cancellationToken);

        if (urun.StokAdedi == 0)
            return await _setServisi.StokKontrolVeSetPasifleAsync(urunId, cancellationToken);

        return 0;
    }
}
