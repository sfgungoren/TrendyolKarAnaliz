using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Dashboard ekranı: 4 KPI kartı, En Kârlı Ürünler Bar Chart, Gider Dağılımı Doughnut Chart ve özet Grid.
/// </summary>
public class DashboardControl : XtraUserControl, IVeriYenilenebilir
{
    private readonly LabelControl _lblCiro;
    private readonly LabelControl _lblCiroAlt;
    private readonly LabelControl _lblNetKar;
    private readonly LabelControl _lblNetKarAlt;
    private readonly LabelControl _lblBekleyen;
    private readonly LabelControl _lblBekleyenAlt;
    private readonly LabelControl _lblGecmis;
    private readonly LabelControl _lblGecmisAlt;

    private readonly ChartControl _chartEnKarli;
    private readonly ChartControl _chartGiderDagilimi;
    private readonly GroupControl _grpPie;
    private readonly GroupControl _grpGrid;
    private readonly LabelControl _lblSiparisYok;
    private readonly GridControl _gridEnKarli;
    private readonly GridView _viewEnKarli;

    public DashboardControl()
    {
        Padding = new Padding(6);

        // Ana 3 satırlı yerleşim: KPI Kartları (112px), Grafikler (52%), Özet Grid (48%)
        var anaLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        anaLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        anaLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 122f));
        anaLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
        anaLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));

        // 1. Üst KPI Kartları
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0)
        };
        for (var i = 0; i < 4; i++)
            kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("TOPLAM CİRO", UiYardimcisi.RenkTrendyolTuruncu, out _lblCiro, out _lblCiroAlt), 0, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("TAHMİNİ NET KÂR", UiYardimcisi.RenkYesil, out _lblNetKar, out _lblNetKarAlt), 1, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("BEKLEYEN HAKEDİŞ", UiYardimcisi.RenkMavi, out _lblBekleyen, out _lblBekleyenAlt), 2, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("VADESİ GEÇMİŞ HAKEDİŞ", UiYardimcisi.RenkKirmizi, out _lblGecmis, out _lblGecmisAlt), 3, 0);

        // 2. Grafikler (Sol: Bar Chart, Sağ: Doughnut Chart)
        var grafikPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 4)
        };
        grafikPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        grafikPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        grafikPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _chartEnKarli = new ChartControl
        {
            Dock = DockStyle.Fill,
            BackColor = UiYardimcisi.RenkZeminKoyu
        };
        _chartEnKarli.BorderOptions.Visibility = DefaultBoolean.False;
        _chartEnKarli.Titles.Add(new ChartTitle
        {
            Text = "En Kârlı Ürünler (Net Kâr ₺)",
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            TextColor = UiYardimcisi.RenkMetinAna
        });
        _chartEnKarli.Legend.Visibility = DefaultBoolean.False;
        _chartEnKarli.CustomDrawSeriesPoint += (_, e) =>
        {
            if (e.SeriesPoint.Values.Length > 0)
            {
                e.SeriesDrawOptions.Color = e.SeriesPoint.Values[0] < 0
                    ? UiYardimcisi.RenkKirmizi
                    : UiYardimcisi.RenkYesil;
            }
        };
        KoyuPaletUygula(_chartEnKarli);

        var grpBar = new GroupControl
        {
            Text = "Ürün Bazlı Kârlılık",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 6, 4)
        };
        grpBar.Controls.Add(_chartEnKarli);

        _chartGiderDagilimi = new ChartControl
        {
            Dock = DockStyle.Fill,
            BackColor = UiYardimcisi.RenkZeminKoyu
        };
        _chartGiderDagilimi.BorderOptions.Visibility = DefaultBoolean.False;
        _chartGiderDagilimi.Titles.Add(new ChartTitle
        {
            Text = "Sipariş Gider Dağılımı",
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            TextColor = UiYardimcisi.RenkMetinAna
        });
        KoyuPaletUygula(_chartGiderDagilimi);

        _grpPie = new GroupControl
        {
            Text = "Gider Kalemleri Oranı",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 6, 4)
        };
        _lblSiparisYok = new LabelControl
        {
            Text = "Sipariş kaydı bulunmuyor.",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Visible = false,
            Appearance =
            {
                BackColor = UiYardimcisi.RenkZeminKoyu,
                ForeColor = UiYardimcisi.RenkMetinIkincil,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Italic),
                TextOptions =
                {
                    HAlignment = HorzAlignment.Center,
                    VAlignment = VertAlignment.Center,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseBackColor = true, UseForeColor = true, UseFont = true, UseTextOptions = true }
            }
        };
        _grpPie.Controls.Add(_lblSiparisYok);
        _grpPie.Controls.Add(_chartGiderDagilimi);

        grafikPanel.Controls.Add(grpBar, 0, 0);
        grafikPanel.Controls.Add(_grpPie, 1, 0);

        // 3. Alt Özet Grid (Tüm Aktif Ürünler)
        _grpGrid = new GroupControl
        {
            Text = "Tüm Aktif Ürünler Kârlılık Özeti",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 6, 4)
        };

        _gridEnKarli = new GridControl { Dock = DockStyle.Fill };
        _viewEnKarli = new GridView(_gridEnKarli);
        _gridEnKarli.MainView = _viewEnKarli;
        UiYardimcisi.GridViewTemelAyarla(_viewEnKarli, findPanel: false);
        _viewEnKarli.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(UrunKarOzetDto.NetKar) && e.CellValue is decimal netKar)
            {
                e.Appearance.ForeColor = netKar >= 0 ? UiYardimcisi.RenkYesil : UiYardimcisi.RenkKirmizi;
                e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
            }
        };

        _grpGrid.Controls.Add(_gridEnKarli);

        anaLayout.Controls.Add(kpiPanel, 0, 0);
        anaLayout.Controls.Add(grafikPanel, 0, 1);
        anaLayout.Controls.Add(_grpGrid, 0, 2);

        Controls.Add(anaLayout);
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var ozet = await kapsam.RaporServisi.DashboardOzetiGetirAsync(enKarliLimit: 8);

        // KPI Kartları
        _lblCiro.Text = $"{ozet.ToplamCiro:N2} ₺";
        _lblCiroAlt.Text = $"{ozet.ToplamSiparisSayisi} sipariş | {ozet.AktifUrunSayisi} aktif ürün";

        _lblNetKar.Text = $"{ozet.ToplamTahminiNetKar:N2} ₺";
        _lblNetKar.Appearance.ForeColor = ozet.ToplamTahminiNetKar >= 0 ? UiYardimcisi.RenkYesil : UiYardimcisi.RenkKirmizi;
        _lblNetKarAlt.Text = $"Ortalama Marj: %{ozet.OrtalamaKarMarjiYuzde:N2} | Aktif Set: {ozet.AktifSetSayisi}";

        _lblBekleyen.Text = $"{ozet.BekleyenHakedisTutari:N2} ₺";
        _lblBekleyenAlt.Text = $"Mutabık Tahsilat: {ozet.MutabikHakedisTutari:N2} ₺";

        _lblGecmis.Text = $"{ozet.VadesiGecmisHakedisTutari:N2} ₺";
        _lblGecmisAlt.Text = ozet.VadesiGecmisHakedisTutari > 0
            ? "Takip ve mutabakat bekliyor"
            : "Vadesi geçmiş ödeme bulunmuyor";

        // Bar Chart: En Kârlı + En Zararlı Ürünler (dengeli seçim, uzun SKU etiketleri taşmaz)
        var tumAktifUrunler = ozet.UrunKarOzetleri
            .OrderByDescending(u => u.NetKar)
            .ToList();

        var grafikUrunleri = DengeliGrafikUrunleriSec(tumAktifUrunler, toplamLimit: 8);
        var zararliVar = grafikUrunleri.Any(u => u.NetKar < 0);
        _chartEnKarli.Titles[0].Text = zararliVar
            ? "En Kârlı ve En Zararlı Ürünler (Net Kâr ₺)"
            : "En Kârlı Ürünler (Net Kâr ₺)";

        _chartEnKarli.Series.Clear();
        var barSerisi = new Series("Net Kâr (₺)", ViewType.Bar);
        var kullanilanEtiketler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var urun in grafikUrunleri)
        {
            var etiket = KisaBenzersizSkuEtiketi(urun.TrendyolSku, kullanilanEtiketler);
            var nokta = new SeriesPoint(etiket, (double)urun.NetKar)
            {
                Tag = urun.TrendyolSku
            };
            barSerisi.Points.Add(nokta);
        }

        if (barSerisi.View is BarSeriesView barView)
        {
            barView.ColorEach = false;
            barView.BarWidth = 0.55;
        }
        barSerisi.LabelsVisibility = DefaultBoolean.True;
        barSerisi.Label.TextPattern = "{V:N1} ₺";
        barSerisi.Label.TextColor = UiYardimcisi.RenkMetinAna;
        barSerisi.Label.BackColor = Color.Transparent;
        barSerisi.Label.Border.Visibility = DefaultBoolean.False;
        barSerisi.ToolTipPointPattern = "{A}: {V:N2} ₺";
        _chartEnKarli.Series.Add(barSerisi);

        if (_chartEnKarli.Diagram is XYDiagram xy)
        {
            xy.DefaultPane.BackColor = UiYardimcisi.RenkZeminKoyu;
            xy.DefaultPane.BorderVisible = false;
            xy.AxisY.Label.TextPattern = "{V:N0} ₺";
            xy.AxisY.Label.TextColor = UiYardimcisi.RenkMetinIkincil;
            xy.AxisY.GridLines.Color = Color.FromArgb(52, 57, 68);
            xy.AxisX.Label.Angle = -20;
            xy.AxisX.Label.MaxLineCount = 1;
            xy.AxisX.Label.ResolveOverlappingOptions.AllowHide = false;
            xy.AxisX.Label.ResolveOverlappingOptions.AllowRotate = true;
            xy.AxisX.Label.ResolveOverlappingOptions.AllowStagger = true;
            xy.AxisX.Label.TextColor = UiYardimcisi.RenkMetinAna;
        }

        // Doughnut Chart: Yalnızca gerçek SiparisHakedisleri gider dağılımı
        _chartGiderDagilimi.Titles[0].Text = "Sipariş Gider Dağılımı";
        _grpPie.Text = "Gider Kalemleri Oranı";
        _chartGiderDagilimi.Series.Clear();
        var pieSerisi = new Series("Giderler", ViewType.Doughnut);
        var g = ozet.GiderDagilimi;
        var kalemler = new (string Ad, decimal Tutar)[]
        {
            ("Ürün Maliyeti", g.ToplamMaliyet),
            ("Komisyon", g.ToplamKomisyon),
            ("Kargo (KDV Dahil)", g.ToplamKargo),
            ("Platform Bedeli", g.ToplamPlatformUcreti),
            ("Stopaj (%1)", g.ToplamStopaj),
            ("KDV Mahsuplaşma", g.ToplamKdvMahsuplasma),
            ("İade Riski", g.ToplamIadeRiski)
        };

        var doluKalemler = kalemler.Where(k => k.Tutar > 0).ToList();
        if (doluKalemler.Count == 0)
        {
            _chartGiderDagilimi.Visible = false;
            _lblSiparisYok.Visible = true;
            _lblSiparisYok.BringToFront();
        }
        else
        {
            _lblSiparisYok.Visible = false;
            _chartGiderDagilimi.Visible = true;
            foreach (var (ad, tutar) in doluKalemler)
            {
                pieSerisi.Points.Add(new SeriesPoint(ad, (double)tutar));
            }
        }

        pieSerisi.Label.TextPattern = "{VP:P1}";
        pieSerisi.Label.TextColor = UiYardimcisi.RenkMetinAna;
        pieSerisi.Label.BackColor = Color.FromArgb(45, 49, 58);
        pieSerisi.LegendTextPattern = "{A} ({V:N0} ₺)";
        if (pieSerisi.View is DoughnutSeriesView doughnutView)
        {
            doughnutView.HoleRadiusPercent = 48;
            doughnutView.Border.Color = UiYardimcisi.RenkZeminKoyu;
            doughnutView.Border.Visibility = DefaultBoolean.True;
        }

        _chartGiderDagilimi.Series.Add(pieSerisi);
        _chartGiderDagilimi.Legend.Visibility = DefaultBoolean.True;
        _chartGiderDagilimi.Legend.BackColor = UiYardimcisi.RenkZeminKoyu;
        _chartGiderDagilimi.Legend.TextColor = UiYardimcisi.RenkMetinAna;
        _chartGiderDagilimi.Legend.Border.Visibility = DefaultBoolean.False;
        _chartGiderDagilimi.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.RightOutside;
        _chartGiderDagilimi.Legend.AlignmentVertical = LegendAlignmentVertical.Center;

        // Alt Grid: Tüm aktif ürünler (dikey kaydırma ile eksiksiz görüntülenir)
        _grpGrid.Text = $"Tüm Aktif Ürünler Kârlılık Özeti ({tumAktifUrunler.Count} Ürün)";
        _gridEnKarli.DataSource = tumAktifUrunler;
        _viewEnKarli.PopulateColumns();
        if (_viewEnKarli.Columns[nameof(UrunKarOzetDto.UrunId)] is { } idCol)
            idCol.Visible = false;
        if (_viewEnKarli.Columns[nameof(UrunKarOzetDto.TrendyolSku)] is { } skuCol)
            skuCol.Caption = "SKU";
        if (_viewEnKarli.Columns[nameof(UrunKarOzetDto.Baslik)] is { } baslikCol)
            baslikCol.Caption = "Ürün Başlığı";
        if (_viewEnKarli.Columns[nameof(UrunKarOzetDto.Kategori)] is { } katCol)
            katCol.Caption = "Kategori";
        UiYardimcisi.ParaSutunuFormatla(_viewEnKarli, nameof(UrunKarOzetDto.SatisFiyati), "Satış Fiyatı (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewEnKarli, nameof(UrunKarOzetDto.NetKar), "Net Kâr (₺)");
        UiYardimcisi.YuzdeSutunuFormatla(_viewEnKarli, nameof(UrunKarOzetDto.NetKarMarjiYuzde), "Kâr Marjı");
        UiYardimcisi.YuzdeSutunuFormatla(_viewEnKarli, nameof(UrunKarOzetDto.KargoOraniYuzde), "Kargo Oranı");
        if (_viewEnKarli.Columns[nameof(UrunKarOzetDto.StokAdedi)] is { } stokCol)
            stokCol.Caption = "Stok";
        UiYardimcisi.SutunlariSigdir(_viewEnKarli);
    }

    private static List<UrunKarOzetDto> DengeliGrafikUrunleriSec(List<UrunKarOzetDto> siraliUrunler, int toplamLimit)
    {
        if (siraliUrunler.Count <= toplamLimit)
            return siraliUrunler;

        var pozitifler = siraliUrunler.Where(u => u.NetKar >= 0).ToList();
        var negatifler = siraliUrunler.Where(u => u.NetKar < 0).OrderBy(u => u.NetKar).ToList();

        var secilen = new List<UrunKarOzetDto>(toplamLimit);
        var yarim = toplamLimit / 2;

        secilen.AddRange(pozitifler.Take(yarim));
        secilen.AddRange(negatifler.Take(yarim));

        if (secilen.Count < toplamLimit)
        {
            var secilenIdler = secilen.Select(u => u.UrunId).ToHashSet();
            foreach (var u in siraliUrunler)
            {
                if (secilen.Count >= toplamLimit)
                    break;
                if (secilenIdler.Add(u.UrunId))
                    secilen.Add(u);
            }
        }

        return secilen.OrderByDescending(u => u.NetKar).ToList();
    }

    private static string KisaBenzersizSkuEtiketi(string? sku, HashSet<string> kullanilan)
    {
        var ham = string.IsNullOrWhiteSpace(sku) ? "-" : sku.Trim();
        var kisa = ham.Length <= 12 ? ham : $"{ham[..11]}…";
        var aday = kisa;
        var sayac = 2;
        while (!kullanilan.Add(aday))
        {
            var sonek = $" ({sayac++})";
            var kokUzunluk = Math.Max(1, 12 - sonek.Length);
            aday = $"{ham[..Math.Min(ham.Length, kokUzunluk)]}{sonek}";
        }
        return aday;
    }

    private static void KoyuPaletUygula(ChartControl chart)
    {
        var palet = new Palette("TrendyolDarkSaaS",
        [
            new PaletteEntry(UiYardimcisi.RenkTrendyolTuruncu, UiYardimcisi.RenkTrendyolTuruncu),
            new PaletteEntry(UiYardimcisi.RenkYesil, UiYardimcisi.RenkYesil),
            new PaletteEntry(UiYardimcisi.RenkMavi, UiYardimcisi.RenkMavi),
            new PaletteEntry(UiYardimcisi.RenkTuruncu, UiYardimcisi.RenkTuruncu),
            new PaletteEntry(UiYardimcisi.RenkMor, UiYardimcisi.RenkMor),
            new PaletteEntry(UiYardimcisi.RenkKirmizi, UiYardimcisi.RenkKirmizi),
            new PaletteEntry(Color.FromArgb(6, 182, 212), Color.FromArgb(6, 182, 212))
        ]);
        chart.PaletteRepository.Add("TrendyolDarkSaaS", palet);
        chart.PaletteName = "TrendyolDarkSaaS";
    }
}
