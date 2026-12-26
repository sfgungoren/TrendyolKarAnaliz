namespace TrendyolKarAnaliz.UI;

/// <summary>
/// Uygulama ana penceresi (Faz 1 temel iskelet; DevExpress arayüz ekranları sonraki fazlarda eklenecektir).
/// </summary>
public class MainForm : Form
{
    public MainForm()
    {
        Text = "Trendyol Satıcı Kâr Analizi ve Kampanya Simülasyonu";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1024, 680);

        var infoLabel = new Label
        {
            Text = "Trendyol Kâr Analizi — Faz 1 Çekirdek Mimari Hazır.\nVeritabanı ve başlangıç verileri başarıyla yüklendi.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 12F, FontStyle.Regular)
        };

        Controls.Add(infoLabel);
    }
}
