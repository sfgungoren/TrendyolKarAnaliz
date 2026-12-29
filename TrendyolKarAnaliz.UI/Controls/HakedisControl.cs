using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;
using TrendyolKarAnaliz.UI.Forms;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Sipariş ve Hakediş Mutabakatı (Ledger) ekranı — KPI kartları, filtre, koşullu renklendirme ve manuel mutabakat.
/// </summary>
public class HakedisControl : XtraUserControl, IVeriYenilenebilir
{
    private sealed class SiparisSatirModel
    {
        public int Id { get; set; }
        public string SiparisNo { get; set; } = string.Empty;
        public string Urun { get; set; } = string.Empty;
        public DateTime SiparisTarihi { get; set; }
        public SiparisDurumu Durum { get; set; }
        public string KargoFirmasi { get; set; } = string.Empty;
        public decimal SatisFiyati { get; set; }
        public decimal TahminiNetKar { get; set; }
        public DateTime BeklenenOdemeTarihi { get; set; }
        public decimal BeklenenHakedis { get; set; }
        public decimal? GerceklesenHakedis { get; set; }
        public decimal? SapmaTutari => GerceklesenHakedis.HasValue ? Math.Round(GerceklesenHakedis.Value - BeklenenHakedis, 2) : null;
        public DateTime? OdemeTarihi { get; set; }
        public bool MutabikMi { get; set; }
        public bool VadesiGecmisMi => !MutabikMi && Durum == SiparisDurumu.TeslimEdildi && BeklenenOdemeTarihi < DateTime.Today;
    }

    private readonly LabelControl _lblToplamBeklenen;
    private readonly LabelControl _lblToplamAlt;
    private readonly LabelControl _lblBekleyen;
    private readonly LabelControl _lblBekleyenAlt;
    private readonly LabelControl _lblGecmis;
    private readonly LabelControl _lblGecmisAlt;
    private readonly LabelControl _lblMutabik;
    private readonly LabelControl _lblMutabikAlt;

    private readonly ComboBoxEdit _cmbFiltre = new();
    private readonly GridControl _gridHakedis;
    private readonly GridView _viewHakedis;

    private List<SiparisHakedis> _gosterilenKayitlar = [];

    public HakedisControl()
    {
        Padding = new Padding(6);

        // Üst KPI Kartları (Dashboard ile aynı ferahlıkta)
        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 122,
            ColumnCount = 4,
            RowCount = 1
        };
        for (var i = 0; i < 4; i++)
            kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("TOPLAM BEKLENEN HAKEDİŞ", UiYardimcisi.RenkTrendyolTuruncu, out _lblToplamBeklenen, out _lblToplamAlt), 0, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("VADESİ GELMEMİŞ BEKLEYEN", UiYardimcisi.RenkMavi, out _lblBekleyen, out _lblBekleyenAlt), 1, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("VADESİ GEÇMİŞ (RİSKLİ)", UiYardimcisi.RenkKirmizi, out _lblGecmis, out _lblGecmisAlt), 2, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("MUTABIK TAHSİLAT", UiYardimcisi.RenkYesil, out _lblMutabik, out _lblMutabikAlt), 3, 0);

        // Grid + Koşullu Renklendirme (RowStyle)
        _gridHakedis = new GridControl { Dock = DockStyle.Fill };
        _viewHakedis = new GridView(_gridHakedis);
        _gridHakedis.MainView = _viewHakedis;
        UiYardimcisi.GridViewTemelAyarla(_viewHakedis, findPanel: true, showGroupPanel: true);

        // Filtre ve Aksiyon Çubuğu
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            Padding = new Padding(4, 8, 4, 4),
            WrapContents = false
        };

        var lblFiltre = new LabelControl { Text = "Durum Filtresi:", Padding = new Padding(4, 6, 4, 0) };
        _cmbFiltre.Width = 190;
        _cmbFiltre.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbFiltre.Properties.Items.AddRange(["Tümü", "Bekleyen", "Vadesi Geçmiş", "Mutabık"]);
        _cmbFiltre.SelectedIndex = 0;
        _cmbFiltre.SelectedIndexChanged += async (_, _) => await VerileriYenileAsync();

        var btnMutabakat = new SimpleButton { Text = "Ödeme Mutabakatı İşle", Width = 175, Height = 30 };
        btnMutabakat.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnMutabakat.Appearance.ForeColor = Color.White;
        btnMutabakat.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        btnMutabakat.Appearance.Options.UseBackColor = true;
        btnMutabakat.Appearance.Options.UseForeColor = true;
        btnMutabakat.Appearance.Options.UseFont = true;
        btnMutabakat.Click += async (_, _) => await MutabakatAcAsync();

        var btnExcel = new SimpleButton { Text = "Excel'e Aktar", Width = 120, Height = 30 };
        btnExcel.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnExcel.Appearance.ForeColor = Color.White;
        btnExcel.Appearance.Options.UseBackColor = true;
        btnExcel.Appearance.Options.UseForeColor = true;
        btnExcel.Click += (_, _) => UiYardimcisi.ExcelOlarakDisaAktar(_gridHakedis, "Trendyol_Hakedis_Mutabakat");

        toolbar.Controls.AddRange([lblFiltre, _cmbFiltre, btnMutabakat, btnExcel]);

        _viewHakedis.RowStyle += (_, e) =>
        {
            if (_viewHakedis.GetRow(e.RowHandle) is not SiparisSatirModel satir)
                return;

            if (satir.VadesiGecmisMi)
            {
                e.Appearance.BackColor = UiYardimcisi.RenkKirmiziZemin;
                e.Appearance.ForeColor = UiYardimcisi.RenkKirmiziMetin;
            }
            else if (satir.MutabikMi)
            {
                e.Appearance.BackColor = UiYardimcisi.RenkYesilZemin;
                e.Appearance.ForeColor = UiYardimcisi.RenkYesilMetin;
            }
            else if (satir.Durum is SiparisDurumu.IadeEdildi or SiparisDurumu.Iptal)
            {
                e.Appearance.BackColor = UiYardimcisi.RenkGriZemin;
                e.Appearance.ForeColor = UiYardimcisi.RenkMetinIkincil;
            }
        };
        _viewHakedis.DoubleClick += async (_, _) => await MutabakatAcAsync();

        Controls.Add(_gridHakedis);
        Controls.Add(toolbar);
        Controls.Add(kpiPanel);
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var ozet = await kapsam.HakedisServisi.OzetGetirAsync();

        _lblToplamBeklenen.Text = $"{ozet.ToplamBeklenenHakedis:N2} ₺";
        _lblToplamAlt.Text = $"Toplam {ozet.ToplamSiparisSayisi} sipariş ({ozet.IadeVeIptalSayisi} iade/iptal)";

        _lblBekleyen.Text = $"{ozet.BekleyenHakedisTutari:N2} ₺";
        _lblBekleyenAlt.Text = $"{ozet.BekleyenSiparisSayisi} sipariş vadesini bekliyor";

        _lblGecmis.Text = $"{ozet.VadesiGecmisHakedisTutari:N2} ₺";
        _lblGecmisAlt.Text = $"{ozet.VadesiGecmisSiparisSayisi} gecikmiş teslimat ödemesi";

        _lblMutabik.Text = $"{ozet.ToplamGerceklesenHakedis:N2} ₺";
        _lblMutabikAlt.Text = $"{ozet.MutabikSiparisSayisi} mutabık | Sapma: {ozet.ToplamSapmaTutari:+0.00;-0.00;0.00} ₺ (%{ozet.SapmaYuzde:N2})";

        _gosterilenKayitlar = _cmbFiltre.Text switch
        {
            "Bekleyen" => await kapsam.HakedisServisi.BekleyenleriGetirAsync(),
            "Vadesi Geçmiş" => await kapsam.HakedisServisi.VadesiGecmisleriGetirAsync(),
            "Mutabık" => await kapsam.HakedisServisi.MutabikOlanlariGetirAsync(),
            _ => await kapsam.HakedisServisi.TumSiparisleriGetirAsync()
        };

        var satirlar = _gosterilenKayitlar.Select(s => new SiparisSatirModel
        {
            Id = s.Id,
            SiparisNo = s.TrendyolSiparisNo,
            Urun = s.Urun is not null ? $"{s.Urun.TrendyolSku} - {s.Urun.Baslik}" : $"Ürün #{s.UrunId}",
            SiparisTarihi = s.SiparisTarihi,
            Durum = s.Durum,
            KargoFirmasi = s.KargoFirmasi,
            SatisFiyati = s.SatisFiyati,
            TahminiNetKar = s.TahminiNetKar,
            BeklenenOdemeTarihi = s.BeklenenOdemeTarihi,
            BeklenenHakedis = s.BeklenenHakedisTutari,
            GerceklesenHakedis = s.GerceklesenHakedisTutari,
            OdemeTarihi = s.OdemeTarihi,
            MutabikMi = s.MutabikMi
        }).ToList();

        _gridHakedis.DataSource = satirlar;
        _viewHakedis.PopulateColumns();

        if (_viewHakedis.Columns[nameof(SiparisSatirModel.Id)] is { } cId) cId.Visible = false;
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.VadesiGecmisMi)] is { } cVg) cVg.Visible = false;
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.SiparisNo)] is { } c1) c1.Caption = "Sipariş No";
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.Urun)] is { } c2) c2.Caption = "Ürün";
        UiYardimcisi.TarihSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.SiparisTarihi), "Sipariş Tarihi");
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.Durum)] is { } c3) c3.Caption = "Durum";
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.KargoFirmasi)] is { } c4) c4.Caption = "Kargo";
        UiYardimcisi.ParaSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.SatisFiyati), "Satış (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.TahminiNetKar), "Tahmini Kâr (₺)");
        UiYardimcisi.TarihSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.BeklenenOdemeTarihi), "Vade Tarihi");
        UiYardimcisi.ParaSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.BeklenenHakedis), "Beklenen (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.GerceklesenHakedis), "Gerçekleşen (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.SapmaTutari), "Sapma (₺)");
        UiYardimcisi.TarihSutunuFormatla(_viewHakedis, nameof(SiparisSatirModel.OdemeTarihi), "Ödeme Tarihi");
        if (_viewHakedis.Columns[nameof(SiparisSatirModel.MutabikMi)] is { } c5) c5.Caption = "Mutabık";
        UiYardimcisi.SutunlariSigdir(_viewHakedis);
    }

    private async Task MutabakatAcAsync()
    {
        if (_viewHakedis.GetFocusedRow() is not SiparisSatirModel satir)
        {
            UiYardimcisi.UyariGoster("Lütfen mutabakat işlemek için bir sipariş seçin.");
            return;
        }

        var kayit = _gosterilenKayitlar.FirstOrDefault(s => s.Id == satir.Id);
        if (kayit is null) return;

        using var form = new MutabakatForm(kayit);
        if (form.ShowDialog(this) == DialogResult.OK && form.Sonuc is { } s)
        {
            UiYardimcisi.BilgiGoster(
                $"Mutabakat kaydedildi!\nSipariş: {s.TrendyolSiparisNo}\nBeklenen: {s.BeklenenHakedisTutari:N2} ₺\n" +
                $"Gerçekleşen: {s.GerceklesenHakedisTutari:N2} ₺\nSapma: {s.SapmaTutari:+0.00;-0.00;0.00} ₺ ({s.SapmaYuzde:+0.00;-0.00;0.00}%)",
                "Mutabakat Tamamlandı");
            await VerileriYenileAsync();
        }
    }
}
