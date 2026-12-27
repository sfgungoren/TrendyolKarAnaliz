using TrendyolKarAnaliz.Business.Services.AI;
using TrendyolKarAnaliz.Business.Services.Campaigns;
using TrendyolKarAnaliz.Business.Services.Cargo;
using TrendyolKarAnaliz.Business.Services.Trendyol;
using TrendyolKarAnaliz.DataAccess.Context;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// Tek bir DbContext yaşam döngüsü içinde tüm iş mantığı servislerini sunan kapsam sınıfı.
/// WinForms asenkron işlemlerinde DbContext çakışmalarını önler ve UI'ı DataAccess'ten izole eder.
/// </summary>
public sealed class ServisKapsami : IDisposable, IAsyncDisposable
{
    private readonly AppDbContext _context;

    public IKarHesaplamaServisi KarServisi { get; }
    public ISetServisi SetServisi { get; }
    public IUrunServisi UrunServisi { get; }
    public IKampanyaServisi KampanyaServisi { get; }
    public IHakedisServisi HakedisServisi { get; }
    public IRaporServisi RaporServisi { get; }
    public IAyarlarVeTarifeServisi AyarlarServisi { get; }
    public IYapayZekaServisi YapayZekaServisi { get; }
    public ITrendyolApiServisi TrendyolApiServisi { get; }
    public ITrendyolEntegrasyonServisi TrendyolEntegrasyonServisi { get; }

    public ServisKapsami(string? databasePath = null)
    {
        _context = string.IsNullOrWhiteSpace(databasePath)
            ? new AppDbContext()
            : new AppDbContext(databasePath);

        var kargoFabrikasi = new KargoHesaplayiciFabrikasi(_context);
        KarServisi = new KarHesaplamaServisi(_context, kargoFabrikasi);
        SetServisi = new SetServisi(_context, KarServisi, kargoFabrikasi);
        UrunServisi = new UrunServisi(_context, SetServisi);
        KampanyaServisi = new KampanyaServisi(_context, KarServisi, SetServisi);
        HakedisServisi = new HakedisServisi(_context);
        RaporServisi = new RaporServisi(_context, KarServisi, HakedisServisi);
        AyarlarServisi = new AyarlarVeTarifeServisi(_context);
        YapayZekaServisi = new GeminiYapayZekaServisi();
        TrendyolApiServisi = new TrendyolApiServisi();
        TrendyolEntegrasyonServisi = new TrendyolEntegrasyonServisi(_context, TrendyolApiServisi, KarServisi, SetServisi);
    }

    public void Dispose() => _context.Dispose();

    public ValueTask DisposeAsync() => _context.DisposeAsync();
}

/// <summary>
/// İş mantığı servis kapsamı üreticisi (Factory).
/// </summary>
public static class UygulamaServisKonteyneri
{
    public static ServisKapsami KapsamOlustur(string? databasePath = null) =>
        new(databasePath);
}
