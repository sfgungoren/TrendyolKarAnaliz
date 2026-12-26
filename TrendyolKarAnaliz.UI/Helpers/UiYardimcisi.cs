using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace TrendyolKarAnaliz.UI.Helpers;

/// <summary>
/// Tüm modül kullanıcı kontrollerinin ortak veri yenileme sözleşmesi.
/// </summary>
public interface IVeriYenilenebilir
{
    Task VerileriYenileAsync();
}

/// <summary>
/// DevExpress bileşenleri için ortak tema, KPI kartı, GridView ve dışa aktarım yardımcıları.
/// </summary>
public static class UiYardimcisi
{
    public static readonly Color RenkMavi = Color.FromArgb(37, 99, 235);
    public static readonly Color RenkYesil = Color.FromArgb(22, 163, 74);
    public static readonly Color RenkTuruncu = Color.FromArgb(234, 88, 12);
    public static readonly Color RenkKirmizi = Color.FromArgb(220, 38, 38);
    public static readonly Color RenkMor = Color.FromArgb(124, 58, 237);
    public static readonly Color RenkKoyuGri = Color.FromArgb(51, 65, 85);

    public static PanelControl KpiKartOlustur(
        string baslik,
        Color vurguRengi,
        out LabelControl degerLabel,
        out LabelControl altLabel)
    {
        var kart = new PanelControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(6),
            Padding = new Padding(12, 10, 12, 8),
            BorderStyle = BorderStyles.Simple,
            Appearance = { BackColor = Color.White, Options = { UseBackColor = true } }
        };

        var serit = new Panel
        {
            Dock = DockStyle.Left,
            Width = 5,
            BackColor = vurguRengi
        };

        var icerik = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 0, 0, 0),
            BackColor = Color.Transparent
        };

        var lblBaslik = new LabelControl
        {
            Text = baslik,
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Appearance =
            {
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Options = { UseFont = true, UseForeColor = true }
            }
        };

        degerLabel = new LabelControl
        {
            Text = "0,00 ₺",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Padding = new Padding(0, 6, 0, 2),
            Appearance =
            {
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = vurguRengi,
                Options = { UseFont = true, UseForeColor = true }
            }
        };

        altLabel = new LabelControl
        {
            Text = string.Empty,
            Dock = DockStyle.Bottom,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Appearance =
            {
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139),
                Options = { UseFont = true, UseForeColor = true }
            }
        };

        icerik.Controls.Add(altLabel);
        icerik.Controls.Add(degerLabel);
        icerik.Controls.Add(lblBaslik);

        kart.Controls.Add(icerik);
        kart.Controls.Add(serit);
        return kart;
    }

    public static void GridViewTemelAyarla(GridView view, bool findPanel = true, bool showGroupPanel = false)
    {
        view.OptionsBehavior.Editable = false;
        view.OptionsBehavior.ReadOnly = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsView.ShowGroupPanel = showGroupPanel;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsFind.AlwaysVisible = findPanel;
        view.OptionsFind.FindNullPrompt = "Ara...";
        view.RowHeight = 28;
        view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        view.Appearance.HeaderPanel.Options.UseFont = true;
    }

    public static void ParaSutunuFormatla(GridView view, string fieldName, string caption)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Caption = caption;
        col.DisplayFormat.FormatType = FormatType.Numeric;
        col.DisplayFormat.FormatString = "N2";
        col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
    }

    public static void YuzdeSutunuFormatla(GridView view, string fieldName, string caption)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Caption = caption;
        col.DisplayFormat.FormatType = FormatType.Numeric;
        col.DisplayFormat.FormatString = "0.00'%'";
        col.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
    }

    public static void TarihSutunuFormatla(GridView view, string fieldName, string caption)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Caption = caption;
        col.DisplayFormat.FormatType = FormatType.DateTime;
        col.DisplayFormat.FormatString = "dd.MM.yyyy";
    }

    public static void ExcelOlarakDisaAktar(GridControl grid, string varsayilanDosyaAdi)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Excel Dosyası Olarak Kaydet",
            Filter = "Excel Dosyası (*.xlsx)|*.xlsx",
            FileName = $"{varsayilanDosyaAdi}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        try
        {
            grid.ExportToXlsx(dialog.FileName);
            BilgiGoster($"Excel dosyası başarıyla oluşturuldu:\n{dialog.FileName}", "Dışa Aktarım Tamamlandı");
        }
        catch (Exception ex)
        {
            HataGoster($"Excel dışa aktarım hatası:\n{ex.Message}");
        }
    }

    public static void PdfOlarakDisaAktar(GridControl grid, string varsayilanDosyaAdi)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "PDF Dosyası Olarak Kaydet",
            Filter = "PDF Dosyası (*.pdf)|*.pdf",
            FileName = $"{varsayilanDosyaAdi}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        try
        {
            grid.ExportToPdf(dialog.FileName);
            BilgiGoster($"PDF dosyası başarıyla oluşturuldu:\n{dialog.FileName}", "Dışa Aktarım Tamamlandı");
        }
        catch (Exception ex)
        {
            HataGoster($"PDF dışa aktarım hatası:\n{ex.Message}");
        }
    }

    public static void HataGoster(string mesaj, string baslik = "Hata") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public static void UyariGoster(string mesaj, string baslik = "Uyarı") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public static void BilgiGoster(string mesaj, string baslik = "Bilgi") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public static bool OnayAl(string mesaj, string baslik = "Onay") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
