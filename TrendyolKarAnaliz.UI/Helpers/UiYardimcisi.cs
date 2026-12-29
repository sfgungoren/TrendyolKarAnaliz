using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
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
/// Koyu SaaS teması (#FF6000 Trendyol Turuncusu aksanlı) için KPI kartı, GridView ve dışa aktarım yardımcıları.
/// </summary>
public static class UiYardimcisi
{
    // Ana SaaS Aksan Renkleri
    public static readonly Color RenkTrendyolTuruncu = Color.FromArgb(255, 96, 0);   // #FF6000
    public static readonly Color RenkMavi = Color.FromArgb(59, 130, 246);            // #3B82F6
    public static readonly Color RenkYesil = Color.FromArgb(16, 185, 129);           // #10B981
    public static readonly Color RenkTuruncu = Color.FromArgb(245, 158, 11);         // #F59E0B
    public static readonly Color RenkKirmizi = Color.FromArgb(239, 68, 68);          // #EF4444
    public static readonly Color RenkMor = Color.FromArgb(139, 92, 246);             // #8B5CF6
    public static readonly Color RenkKoyuGri = Color.FromArgb(71, 85, 105);

    // Koyu Tema Yüzey & Metin Renkleri
    public static readonly Color RenkKartZemin = Color.FromArgb(37, 40, 48);         // #252830
    public static readonly Color RenkZeminKoyu = Color.FromArgb(28, 30, 36);         // #1C1E24
    public static readonly Color RenkMetinAna = Color.FromArgb(241, 245, 249);
    public static readonly Color RenkMetinIkincil = Color.FromArgb(156, 163, 175);

    // Koyu Tema Koşullu Durum Yüzeyleri (yüksek kontrastlı)
    public static readonly Color RenkYesilZemin = Color.FromArgb(20, 56, 38);
    public static readonly Color RenkYesilMetin = Color.FromArgb(110, 231, 183);
    public static readonly Color RenkKirmiziZemin = Color.FromArgb(69, 22, 26);
    public static readonly Color RenkKirmiziMetin = Color.FromArgb(252, 165, 165);
    public static readonly Color RenkTuruncuZemin = Color.FromArgb(67, 36, 14);
    public static readonly Color RenkTuruncuMetin = Color.FromArgb(253, 186, 116);
    public static readonly Color RenkGriZemin = Color.FromArgb(45, 49, 58);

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
            Padding = new Padding(0),
            BorderStyle = BorderStyles.Simple,
            Appearance =
            {
                BackColor = RenkKartZemin,
                BorderColor = Color.FromArgb(55, 60, 72),
                Options = { UseBackColor = true, UseBorderColor = true }
            }
        };

        // Üst renkli aksan şeridi (SaaS modern kart görünümü)
        var ustSerit = new Panel
        {
            Dock = DockStyle.Top,
            Height = 4,
            BackColor = vurguRengi
        };

        var icerik = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12, 8, 12, 6),
            BackColor = Color.Transparent
        };
        icerik.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
        icerik.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var lblBaslik = new LabelControl
        {
            Text = baslik,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance =
            {
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = RenkMetinIkincil,
                TextOptions =
                {
                    VAlignment = VertAlignment.Center,
                    Trimming = Trimming.EllipsisCharacter,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };

        degerLabel = new LabelControl
        {
            Text = "0,00 ₺",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance =
            {
                Font = new Font("Segoe UI", 16.5F, FontStyle.Bold),
                ForeColor = vurguRengi,
                TextOptions =
                {
                    VAlignment = VertAlignment.Center,
                    Trimming = Trimming.EllipsisCharacter,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };

        altLabel = new LabelControl
        {
            Text = string.Empty,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance =
            {
                Font = new Font("Segoe UI", 8.3F, FontStyle.Regular),
                ForeColor = RenkMetinIkincil,
                TextOptions =
                {
                    VAlignment = VertAlignment.Center,
                    Trimming = Trimming.EllipsisCharacter,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };

        icerik.Controls.Add(lblBaslik, 0, 0);
        icerik.Controls.Add(degerLabel, 0, 1);
        icerik.Controls.Add(altLabel, 0, 2);

        kart.Controls.Add(icerik);
        kart.Controls.Add(ustSerit);
        return kart;
    }

    public static void GridViewTemelAyarla(
        GridView view,
        bool findPanel = true,
        bool showGroupPanel = false,
        bool duzenlenebilir = false)
    {
        view.OptionsBehavior.Editable = duzenlenebilir;
        view.OptionsBehavior.ReadOnly = !duzenlenebilir;
        view.OptionsSelection.EnableAppearanceFocusedCell = duzenlenebilir;
        view.OptionsView.ShowGroupPanel = showGroupPanel;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsFind.AlwaysVisible = findPanel;
        view.OptionsFind.FindNullPrompt = "Tabloda ara...";
        view.RowHeight = 30;
        view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        view.Appearance.HeaderPanel.Options.UseFont = true;
    }

    /// <summary>
    /// Sütunları başlıkları okunacak kadar geniş tutar. Tablo ekrana sığıyorsa boşluğu doldurur,
    /// sığmıyorsa sütunları ezmek yerine yatay kaydırma çubuğu gösterir.
    /// </summary>
    public static void SutunlariSigdir(GridView view)
    {
        if (view.GridControl is not { } grid) return;
        grid.SizeChanged -= GridBoyutuDegisti;
        grid.SizeChanged += GridBoyutuDegisti;
        SutunGenislikleriniAyarla(view);
    }

    private static void GridBoyutuDegisti(object? sender, EventArgs e)
    {
        if (sender is GridControl { MainView: GridView view })
            SutunGenislikleriniAyarla(view);
    }

    private static void SutunGenislikleriniAyarla(GridView view)
    {
        const int enFazlaMetinGenisligi = 240;
        const int enAzMetinGenisligi = 130;
        const int kisaSutunSiniri = 150; // sipariş no gibi kısa alanlar hiç daraltılmaz
        const int kenarPayi = 48; // satır göstergesi + dikey kaydırma çubuğu

        view.BeginUpdate();
        try
        {
            view.OptionsView.ColumnAutoWidth = false;
            view.BestFitColumns();

            var sutunlar = view.VisibleColumns.Cast<GridColumn>().ToList();
            foreach (var sutun in sutunlar.Where(s => s.Width > enFazlaMetinGenisligi))
                sutun.Width = enFazlaMetinGenisligi;

            // Sığmıyorsa önce yalnızca uzun metin sütunları daraltılır; tutar, oran ve tarihler korunur
            var kullanilabilir = view.GridControl.Width - kenarPayi;
            var fazlalik = sutunlar.Sum(s => s.Width) - kullanilabilir;
            var daralabilir = sutunlar
                .Where(s => s.Width > kisaSutunSiniri && s.DisplayFormat.FormatType == FormatType.None)
                .ToList();
            var toplamPay = daralabilir.Sum(s => s.Width - enAzMetinGenisligi);
            if (fazlalik > 0 && toplamPay > 0)
            {
                var oran = Math.Min(1.0, (double)fazlalik / toplamPay);
                foreach (var sutun in daralabilir)
                    sutun.Width -= (int)Math.Ceiling((sutun.Width - enAzMetinGenisligi) * oran);
            }

            view.OptionsView.ColumnAutoWidth = sutunlar.Sum(s => s.Width) <= kullanilabilir;
        }
        finally
        {
            view.EndUpdate();
        }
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

    public static void GrupBaslikAyarla(GroupControl grup)
    {
        grup.AppearanceCaption.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        grup.AppearanceCaption.Options.UseTextOptions = true;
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
