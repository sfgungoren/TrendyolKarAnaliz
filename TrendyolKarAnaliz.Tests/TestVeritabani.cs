using Microsoft.Data.Sqlite;
using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Seed;

namespace TrendyolKarAnaliz.Tests;

/// <summary>
/// Her test için izole geçici SQLite veritabanı oluşturan ve test bitince temizleyen yardımcı sınıf.
/// </summary>
public sealed class TestVeritabani : IAsyncDisposable
{
    public string DbYolu { get; }
    public AppDbContext Context { get; }

    private TestVeritabani(string dbYolu, AppDbContext context)
    {
        DbYolu = dbYolu;
        Context = context;
    }

    public static async Task<TestVeritabani> OlusturAsync(bool demoVerisiYukle = true)
    {
        var dbYolu = Path.Combine(Path.GetTempPath(), $"trendyol_test_{Guid.NewGuid():N}.db");
        var context = new AppDbContext(dbYolu);
        var seedDir = SeedDataKlasorunuBul();

        await DataSeeder.SeedAsync(context, seedDir, demoVerisiYukle: demoVerisiYukle);
        return new TestVeritabani(dbYolu, context);
    }

    public static string SeedDataKlasorunuBul()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var aday = Path.Combine(current.FullName, "SeedData");
            if (Directory.Exists(aday))
                return aday;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Testler için SeedData klasörü bulunamadı.");
    }

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        SqliteConnection.ClearAllPools();

        foreach (var dosya in new[] { DbYolu, DbYolu + "-wal", DbYolu + "-shm" })
        {
            try
            {
                if (File.Exists(dosya))
                    File.Delete(dosya);
            }
            catch
            {
                // Geçici dosya temizliği best-effort yapılır
            }
        }
    }
}
