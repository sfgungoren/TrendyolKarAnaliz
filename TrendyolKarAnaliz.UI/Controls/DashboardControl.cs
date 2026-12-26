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
        anaLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112f));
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

        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("TOPLAM CİRO", UiYardimcisi.RenkMavi, out _lblCiro, out _lblCiroAlt), 0, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("TAHMİNİ NET KÂR", UiYardimcisi.RenkYesil, out _lblNetKar, out _lblNetKarAlt), 1, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("BEKLEYEN HAKEDİŞ", UiYardimcisi.RenkTuruncu, out _lblBekleyen, out _lblBekleyenAlt), 2, 0);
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

        _chartEnKarli = new ChartControl { Dock = DockStyle.Fill };
        _chartEnKarli.Titles.Add(new ChartTitle
        {
            Text = "En Kârlı Ürünler (Net Kâr ₺)",
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold)
        });
        _chartEnKarli.Legend.Visibility = DefaultBoolean.False;

        var grpBar = new GroupControl
        {
            Text = "Ürün Bazlı Kârlılık",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 6, 4)
        };
        grpBar.Controls.Add(_chartEnKarli);

        _chartGiderDagilimi = new ChartControl { Dock = DockStyle.Fill };
        _chartGiderDagilimi.Titles.Add(new ChartTitle
        {
            Text = "Sipariş Gider Dağılımı",
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold)
        });

        var grpPie = new GroupControl
        {
            Text = "Gider Kalemleri Oranı",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 6, 4)
        };
        grpPie.Controls.Add(_chartGiderDagilimi);

        grafikPanel.Controls.Add(grpBar, 0, 0);
        grafikPanel.Controls.Add(grpPie, 1, 0);

        // 3. Alt Özet Grid (En Kârlı Ürünler)
        var grpGrid = new GroupControl
        {
            Text = "En Kârlı Ürünler Özeti",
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

        grpGrid.Controls.Add(_gridEnKarli);

        anaLayout.Controls.Add(kpiPanel, 0, 0);
        anaLayout.Controls.Add(grafikPanel, 0, 1);
        anaLayout.Controls.Add(grpGrid, 0, 2);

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

        // Bar Chart: En Kârlı Ürünler
        _chartEnKarli.Series.Clear();
        var barSerisi = new Series("Net Kâr (₺)", ViewType.Bar);
        foreach (var urun in ozet.EnKarliUrunler.Take(6))
        {
            var etiket = urun.TrendyolSku;
            barSerisi.Points.Add(new SeriesPoint(etiket, (double)urun.NetKar));
        }

        if (barSerisi.View is BarSeriesView barView)
        {
            barView.ColorEach = true;
            barView.BarWidth = 0.55;
        }
        barSerisi.LabelsVisibility = DefaultBoolean.True;
        barSerisi.Label.TextPattern = "{V:N1} ₺";
        _chartEnKarli.Series.Add(barSerisi);

        if (_chartEnKarli.Diagram is XYDiagram xy)
        {
            xy.AxisY.Label.TextPattern = "{V:N0} ₺";
            xy.AxisX.Label.Angle = -15;
        }

        // Doughnut Chart: Gider Dağılımı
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

        foreach (var (ad, tutar) in kalemler.Where(k => k.Tutar > 0))
        {
            pieSerisi.Points.Add(new SeriesPoint(ad, (double)tutar));
        }

        pieSerisi.Label.TextPattern = "{A}: {VP:P1}";
        pieSerisi.LegendTextPattern = "{A} ({V:N0} ₺)";
        if (pieSerisi.View is DoughnutSeriesView doughnutView)
        {
            doughnutView.HoleRadiusPercent = 45;
        }

        _chartGiderDagilimi.Series.Add(pieSerisi);
        _chartGiderDagilimi.Legend.Visibility = DefaultBoolean.True;
        _chartGiderDagilimi.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.RightOutside;
        _chartGiderDagilimi.Legend.AlignmentVertical = LegendAlignmentVertical.Center;

        // Alt Grid
        _gridEnKarli.DataSource = ozet.EnKarliUrunler;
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
        _viewEnKarli.BestFitColumns();
    }
}
