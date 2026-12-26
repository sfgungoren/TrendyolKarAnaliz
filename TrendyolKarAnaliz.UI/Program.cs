using TrendyolKarAnaliz.Business.Services;

namespace TrendyolKarAnaliz.UI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Veritabanı kurulumu ve CSV başlangıç verilerinin idempotent yüklenmesi
        VeritabaniBaslatici.BaslatVeTohumla();

        Application.Run(new MainForm());
    }
}
