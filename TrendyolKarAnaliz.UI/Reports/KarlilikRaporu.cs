using System.Drawing.Printing;
using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using TrendyolKarAnaliz.Business.DTOs;

namespace TrendyolKarAnaliz.UI.Reports;

/// <summary>
/// DevExpress XtraReport tabanlı yazdırılabilir ve PDF/Excel'e aktarılabilir Satıcı Kârlılık Raporu.
/// </summary>
public class KarlilikRaporu : XtraReport
{
    public KarlilikRaporu(string sirketAdi, DashboardOzetDto ozet, List<UrunKarOzetDto> urunListesi)
    {
        PaperKind = DXPaperKind.A4;
        Margins = new Margins(40, 40, 40, 40);
        DataSource = urunListesi;

        var sayfaGenisligi = 747f; // A4 (827) - 80 kenar boşluğu

        // 1. Report Header (Şirket Başlığı, Tarih ve KPI Özet Tablosu)
        var reportHeader = new ReportHeaderBand { HeightF = 165f };

        var lblSirket = new XRLabel
        {
            Text = sirketAdi,
            BoundsF = new RectangleF(0, 0, sayfaGenisligi * 0.65f, 28f),
            Font = new DXFont("Segoe UI", 15f, DXFontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        var lblTarih = new XRLabel
        {
            Text = $"Rapor Tarihi: {DateTime.Now:dd.MM.yyyy HH:mm}",
            BoundsF = new RectangleF(sayfaGenisligi * 0.65f, 4f, sayfaGenisligi * 0.35f, 22f),
            Font = new DXFont("Segoe UI", 9.5f),
            ForeColor = Color.FromArgb(100, 116, 139),
            TextAlignment = TextAlignment.MiddleRight
        };

        var lblAltBaslik = new XRLabel
        {
            Text = "Trendyol Satıcı Kârlılık, Gider Dağılımı ve Hakediş Özet Raporu",
            BoundsF = new RectangleF(0, 30f, sayfaGenisligi, 22f),
            Font = new DXFont("Segoe UI", 10.5f, DXFontStyle.Italic),
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        var cizgi = new XRLine
        {
            BoundsF = new RectangleF(0, 56f, sayfaGenisligi, 4f),
            ForeColor = Color.FromArgb(37, 99, 235),
            LineWidth = 2f
        };

        // KPI Özet Tablosu (2 satır x 4 sütun)
        var kpiTablo = new XRTable
        {
            BoundsF = new RectangleF(0, 68f, sayfaGenisligi, 76f),
            Borders = BorderSide.All,
            BorderColor = Color.FromArgb(203, 213, 225)
        };

        var kpiBaslikSatiri = new XRTableRow { HeightF = 28f };
        var kpiDegerSatiri = new XRTableRow { HeightF = 48f };

        var kpiVerileri = new (string Baslik, string Deger, Color Renk)[]
        {
            ("TOPLAM CİRO", $"{ozet.ToplamCiro:N2} ₺", Color.FromArgb(37, 99, 235)),
            ($"TAHMİNİ NET KÂR (%{ozet.OrtalamaKarMarjiYuzde:N1})", $"{ozet.ToplamTahminiNetKar:N2} ₺",
                ozet.ToplamTahminiNetKar >= 0 ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38)),
            ("BEKLEYEN HAKEDİŞ", $"{ozet.BekleyenHakedisTutari:N2} ₺", Color.FromArgb(234, 88, 12)),
            ("VADESİ GEÇMİŞ HAKEDİŞ", $"{ozet.VadesiGecmisHakedisTutari:N2} ₺", Color.FromArgb(220, 38, 38))
        };

        foreach (var (baslik, deger, renk) in kpiVerileri)
        {
            kpiBaslikSatiri.Cells.Add(new XRTableCell
            {
                Text = baslik,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new DXFont("Segoe UI", 8.5f, DXFontStyle.Bold),
                TextAlignment = TextAlignment.MiddleCenter
            });

            kpiDegerSatiri.Cells.Add(new XRTableCell
            {
                Text = deger,
                ForeColor = renk,
                Font = new DXFont("Segoe UI", 12f, DXFontStyle.Bold),
                TextAlignment = TextAlignment.MiddleCenter
            });
        }

        kpiTablo.Rows.Add(kpiBaslikSatiri);
        kpiTablo.Rows.Add(kpiDegerSatiri);

        var lblTabloBaslik = new XRLabel
        {
            Text = $"Ürün Bazlı Kârlılık Analizi ({urunListesi.Count} Aktif Ürün)",
            BoundsF = new RectangleF(0, 148f, sayfaGenisligi, 18f),
            Font = new DXFont("Segoe UI", 10f, DXFontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        reportHeader.Controls.AddRange([lblSirket, lblTarih, lblAltBaslik, cizgi, kpiTablo, lblTabloBaslik]);

        // Sütun genişlikleri (toplam = 747)
        float[] genislikler = [85f, 222f, 110f, 80f, 80f, 65f, 65f, 40f];
        string[] basliklar = ["SKU", "Ürün Başlığı", "Kategori", "Satış (₺)", "Net Kâr (₺)", "Marj %", "Kargo %", "Stok"];

        // 2. Page Header (Tablo Başlık Satırı)
        var pageHeader = new PageHeaderBand { HeightF = 30f };
        var headerTable = new XRTable
        {
            BoundsF = new RectangleF(0, 2f, sayfaGenisligi, 28f),
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            Font = new DXFont("Segoe UI", 8.5f, DXFontStyle.Bold)
        };
        var headerRow = new XRTableRow { HeightF = 28f };
        for (var i = 0; i < basliklar.Length; i++)
        {
            headerRow.Cells.Add(new XRTableCell
            {
                Text = basliklar[i],
                WidthF = genislikler[i],
                Padding = new PaddingInfo(4, 4, 2, 2, 100f),
                TextAlignment = i >= 3 ? TextAlignment.MiddleRight : TextAlignment.MiddleLeft
            });
        }
        headerTable.Rows.Add(headerRow);
        pageHeader.Controls.Add(headerTable);

        // 3. Detail Band (Ürün Satırları)
        var detailBand = new DetailBand { HeightF = 24f };
        var detailTable = new XRTable
        {
            BoundsF = new RectangleF(0, 0, sayfaGenisligi, 24f),
            Borders = BorderSide.Bottom | BorderSide.Left | BorderSide.Right,
            BorderColor = Color.FromArgb(226, 232, 240),
            Font = new DXFont("Segoe UI", 8.5f)
        };
        var detailRow = new XRTableRow { HeightF = 24f };

        var baglantilar = new (string Expression, string? Format, TextAlignment Hiza)[]
        {
            ("[TrendyolSku]", null, TextAlignment.MiddleLeft),
            ("[Baslik]", null, TextAlignment.MiddleLeft),
            ("[Kategori]", null, TextAlignment.MiddleLeft),
            ("[SatisFiyati]", "{0:N2}", TextAlignment.MiddleRight),
            ("[NetKar]", "{0:N2}", TextAlignment.MiddleRight),
            ("[NetKarMarjiYuzde]", "{0:N1}%", TextAlignment.MiddleRight),
            ("[KargoOraniYuzde]", "{0:N1}%", TextAlignment.MiddleRight),
            ("[StokAdedi]", "{0:N0}", TextAlignment.MiddleRight)
        };

        for (var i = 0; i < baglantilar.Length; i++)
        {
            var cell = new XRTableCell
            {
                WidthF = genislikler[i],
                Padding = new PaddingInfo(4, 4, 2, 2, 100f),
                TextAlignment = baglantilar[i].Hiza
            };

            if (!string.IsNullOrEmpty(baglantilar[i].Format))
                cell.TextFormatString = baglantilar[i].Format;

            cell.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", baglantilar[i].Expression));

            // Net Kâr negatifse kırmızı, pozitifse koyu yeşil
            if (baglantilar[i].Expression == "[NetKar]")
            {
                cell.ExpressionBindings.Add(new ExpressionBinding(
                    "BeforePrint",
                    "ForeColor",
                    "Iif([NetKar] < 0, Rgb(220, 38, 38), Rgb(22, 163, 74))"));
                cell.Font = new DXFont("Segoe UI", 8.5f, DXFontStyle.Bold);
            }

            detailRow.Cells.Add(cell);
        }

        detailTable.Rows.Add(detailRow);
        detailBand.Controls.Add(detailTable);

        // 4. Page Footer
        var pageFooter = new PageFooterBand { HeightF = 28f };
        var lblFooterSol = new XRLabel
        {
            Text = "Trendyol Satıcı Kâr Analizi & Kampanya Simülasyon Sistemi",
            BoundsF = new RectangleF(0, 6f, sayfaGenisligi * 0.7f, 20f),
            Font = new DXFont("Segoe UI", 8f),
            ForeColor = Color.FromArgb(148, 163, 184)
        };
        var pageInfo = new XRPageInfo
        {
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "Sayfa {0} / {1}",
            BoundsF = new RectangleF(sayfaGenisligi * 0.7f, 6f, sayfaGenisligi * 0.3f, 20f),
            Font = new DXFont("Segoe UI", 8f),
            ForeColor = Color.FromArgb(100, 116, 139),
            TextAlignment = TextAlignment.MiddleRight
        };
        pageFooter.Controls.AddRange([lblFooterSol, pageInfo]);

        Bands.AddRange([reportHeader, pageHeader, detailBand, pageFooter]);
    }
}
