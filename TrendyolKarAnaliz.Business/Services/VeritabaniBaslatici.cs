using TrendyolKarAnaliz.DataAccess.Context;
using TrendyolKarAnaliz.DataAccess.Seed;

namespace TrendyolKarAnaliz.Business.Services;

/// <summary>
/// UI katmanının DataAccess katmanına doğrudan erişmeden veritabanını başlatması
/// ve başlangıç verilerini yüklemesi için köprü (facade) servisi.
/// </summary>
public static class VeritabaniBaslatici
{
    public static async Task BaslatVeTohumlaAsync(
        string? databasePath = null,
        string? seedDataDirectory = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = string.IsNullOrWhiteSpace(databasePath)
            ? new AppDbContext()
            : new AppDbContext(databasePath);

        await DataSeeder.SeedAsync(context, seedDataDirectory, cancellationToken);
    }

    public static void BaslatVeTohumla(string? databasePath = null, string? seedDataDirectory = null)
    {
        BaslatVeTohumlaAsync(databasePath, seedDataDirectory).GetAwaiter().GetResult();
    }
}
