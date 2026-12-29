using System.Globalization;
using DevExpress.UserSkins;
using DevExpress.XtraEditors;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Türkçe para birimi, tarih ve sayı biçimlendirmesi
        var trCulture = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = trCulture;
        CultureInfo.DefaultThreadCurrentUICulture = trCulture;
        Thread.CurrentThread.CurrentCulture = trCulture;
        Thread.CurrentThread.CurrentUICulture = trCulture;

        ApplicationConfiguration.Initialize();
        TurkceYerellestirme.Etkinlestir();

        // Modern Koyu SaaS Teması (Office 2019 Black) + Trendyol Turuncusu (#FF6000) aksan rengi
        BonusSkins.Register();
        WindowsFormsSettings.LoadApplicationSettings();
        WindowsFormsSettings.DefaultLookAndFeel.SetSkinStyle("Office 2019 Black");
        WindowsFormsSettings.SetAccentColor(UiYardimcisi.RenkTrendyolTuruncu);
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.5F);
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            XtraMessageBox.Show(
                $"Beklenmeyen bir hata oluştu:\n{e.Exception.Message}",
                "Uygulama Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        };

        try
        {
            // SQLite veritabanı kurulumu ve CSV başlangıç verilerinin idempotent yüklenmesi
            VeritabaniBaslatici.BaslatVeTohumla();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"Veritabanı başlatılırken hata oluştu:\n{ex.Message}",
                "Başlangıç Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Application.Run(new MainForm());
    }
}
