using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Gerçek Trendyol Partner API bağlantısı, tedarikçi XML senkronizasyonu ve Hakediş Doğrulama Raporu ekranı.
/// </summary>
public class TrendyolEntegrasyonControl : XtraUserControl, IVeriYenilenebilir
{
    private readonly Action? _modDegistiCallback;

    // Mod bandı
    private readonly PanelControl _pnlModBandi = new();
    private readonly LabelControl _lblModDurum = new();

    // API & XML Girişleri
    private readonly TextEdit _txtSupplierId = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _txtApiKey = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _txtApiSecret = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _txtXmlUrl = new() { Dock = DockStyle.Fill };

    // Senkronizasyon & İlerleme
    private readonly DateEdit _dtBaslangic = new() { Dock = DockStyle.Fill };
    private readonly DateEdit _dtBitis = new() { Dock = DockStyle.Fill };
    private readonly CheckEdit _chkSadeceStokluUrunler = new()
    {
        Text = "Yalnızca stokta (Stok > 0) olan onaylı ürünleri çek",
        Checked = false,
        AutoSize = true
    };
    private readonly ProgressBarControl _progressBar = new() { Dock = DockStyle.Top, Height = 22 };
    private readonly MemoEdit _memoLog = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnVeriCek;
    private readonly SimpleButton _btnBaglantiTest;
    private readonly SimpleButton _btnXmlGuncelle;
    private readonly SimpleButton _btnKomisyonUygula;

    // Hakediş Doğrulama KPI & Grid
    private readonly LabelControl _lblOrtSapma;
    private readonly LabelControl _lblOrtSapmaAlt;
    private readonly LabelControl _lblKarsilastirilan;
    private readonly LabelControl _lblKarsilastirilanAlt;
    private readonly LabelControl _lblIadeZarari;
    private readonly LabelControl _lblIadeZarariAlt;
    private readonly LabelControl _lblKomUyusmazlik;
    private readonly LabelControl _lblKomUyusmazlikAlt;

    private readonly GridControl _gridDogrulama;
    private readonly GridView _viewDogrulama;

    private List<KomisyonUyusmazlikDto> _sonUyusmazliklar = [];

    public TrendyolEntegrasyonControl(Action? modDegistiCallback = null)
    {
        _modDegistiCallback = modDegistiCallback;
        Padding = new Padding(6);

        // 1. ÜST MOD GÖSTERGE BANDI
        _pnlModBandi.Dock = DockStyle.Top;
        _pnlModBandi.Height = 54;
        _pnlModBandi.Padding = new Padding(12, 8, 12, 8);
        _pnlModBandi.BorderStyle = BorderStyles.Simple;
        _pnlModBandi.Appearance.BackColor = UiYardimcisi.RenkKartZemin;
        _pnlModBandi.Appearance.Options.UseBackColor = true;

        _lblModDurum.Dock = DockStyle.Fill;
        _lblModDurum.AutoSizeMode = LabelAutoSizeMode.None;
        _lblModDurum.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _lblModDurum.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _lblModDurum.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        _lblModDurum.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _lblModDurum.Appearance.Options.UseFont = true;
        _lblModDurum.Appearance.Options.UseTextOptions = true;
        _lblModDurum.Text = "🟠 DEMO (ÖRNEK VERİ) MODU AKTİF";

        var modButonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        var btnMevcutUrunVeri = new SimpleButton
        {
            Text = "Mevcut Ürünlerime Sipariş & Set Verisi Üret",
            Width = 310,
            Height = 34,
            Margin = new Padding(0, 0, 8, 0)
        };
        btnMevcutUrunVeri.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnMevcutUrunVeri.Appearance.ForeColor = Color.White;
        btnMevcutUrunVeri.Appearance.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
        btnMevcutUrunVeri.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        btnMevcutUrunVeri.Appearance.Options.UseBackColor = true;
        btnMevcutUrunVeri.Appearance.Options.UseForeColor = true;
        btnMevcutUrunVeri.Appearance.Options.UseFont = true;
        btnMevcutUrunVeri.Appearance.Options.UseTextOptions = true;
        btnMevcutUrunVeri.Click += async (_, _) => await MevcutUrunlereVeriUretAsync();

        var btnDemoSifirla = new SimpleButton
        {
            Text = "Demo Verisine Sıfırla",
            Width = 165,
            Height = 34,
            Margin = new Padding(0)
        };
        btnDemoSifirla.Appearance.BackColor = UiYardimcisi.RenkKoyuGri;
        btnDemoSifirla.Appearance.ForeColor = Color.White;
        btnDemoSifirla.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        btnDemoSifirla.Appearance.Options.UseBackColor = true;
        btnDemoSifirla.Appearance.Options.UseForeColor = true;
        btnDemoSifirla.Appearance.Options.UseTextOptions = true;
        btnDemoSifirla.Click += async (_, _) => await DemoVerisineSifirlaAsync();

        modButonBar.Controls.AddRange([btnMevcutUrunVeri, btnDemoSifirla]);

        _pnlModBandi.Controls.Add(_lblModDurum);
        _pnlModBandi.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10 });
        _pnlModBandi.Controls.Add(modButonBar);

        // 2. ANA DİKEY BÖLME (ÜST: API/XML + SENKRON | ALT: HAKEDİŞ DOĞRULAMA RAPORU)
        var splitAna = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            SplitterPosition = 365
        };

        // --- ÜST PANEL: 50% / 50% ORANTILI YERLEŞİM (Kırpılmayı tamamen önler) ---
        var ustGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0)
        };
        ustGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        ustGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        ustGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Sol: API & XML Ayarları
        var grpKimlik = new GroupControl
        {
            Text = "Trendyol Partner API & Tedarikçi XML Ayarları (appsettings.Local.json)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 4, 0),
            Padding = new Padding(10)
        };
        UiYardimcisi.GrupBaslikAyarla(grpKimlik);

        var tblKimlik = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5
        };
        tblKimlik.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145f));
        tblKimlik.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        tblKimlik.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        tblKimlik.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        tblKimlik.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        tblKimlik.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        tblKimlik.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        foreach (var txt in new[] { _txtSupplierId, _txtApiKey, _txtApiSecret, _txtXmlUrl })
        {
            txt.Dock = DockStyle.None;
            txt.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            txt.Margin = new Padding(0, 4, 0, 4);
        }

        _txtSupplierId.Properties.NullValuePrompt = "Trendyol Satıcı (Supplier) ID";
        _txtApiKey.Properties.UseSystemPasswordChar = true;
        _txtApiKey.Properties.NullValuePrompt = "Trendyol API Key";
        _txtApiSecret.Properties.UseSystemPasswordChar = true;
        _txtApiSecret.Properties.NullValuePrompt = "Trendyol API Secret";
        _txtXmlUrl.Properties.NullValuePrompt = "https://tedarikci.com/urunler.xml veya yerel XML dosya yolu";

        SatirEkle(tblKimlik, 0, "Supplier ID:", _txtSupplierId);
        SatirEkle(tblKimlik, 1, "API Key:", _txtApiKey);
        SatirEkle(tblKimlik, 2, "API Secret:", _txtApiSecret);
        SatirEkle(tblKimlik, 3, "Tedarikçi XML URL:", _txtXmlUrl);

        var kimlikButonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            MinimumSize = new Size(0, 44),
            Padding = new Padding(0, 6, 0, 2),
            WrapContents = true
        };

        var btnBilgiKaydet = new SimpleButton { Text = "Bilgileri Kaydet", Width = 135, Height = 32, Margin = new Padding(0, 2, 6, 2) };
        btnBilgiKaydet.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnBilgiKaydet.Appearance.ForeColor = Color.White;
        btnBilgiKaydet.Appearance.Options.UseBackColor = true;
        btnBilgiKaydet.Appearance.Options.UseForeColor = true;
        btnBilgiKaydet.Click += (_, _) => KimlikBilgileriniKaydet();

        _btnBaglantiTest = new SimpleButton { Text = "Bağlantıyı Test Et", Width = 155, Height = 32, Margin = new Padding(0, 2, 6, 2) };
        _btnBaglantiTest.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        _btnBaglantiTest.Appearance.ForeColor = Color.White;
        _btnBaglantiTest.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _btnBaglantiTest.Appearance.Options.UseBackColor = true;
        _btnBaglantiTest.Appearance.Options.UseForeColor = true;
        _btnBaglantiTest.Appearance.Options.UseFont = true;
        _btnBaglantiTest.Click += async (_, _) => await BaglantiTestEtAsync();

        _btnXmlGuncelle = new SimpleButton { Text = "XML'den Stok/Fiyat Güncelle", Width = 225, Height = 32, Margin = new Padding(0, 2, 0, 2) };
        _btnXmlGuncelle.Appearance.BackColor = UiYardimcisi.RenkYesil;
        _btnXmlGuncelle.Appearance.ForeColor = Color.White;
        _btnXmlGuncelle.Appearance.Options.UseBackColor = true;
        _btnXmlGuncelle.Appearance.Options.UseForeColor = true;
        _btnXmlGuncelle.Click += async (_, _) => await XmlSenkronizeEtAsync();

        kimlikButonBar.Controls.AddRange([btnBilgiKaydet, _btnBaglantiTest, _btnXmlGuncelle]);

        grpKimlik.Controls.Add(tblKimlik);
        grpKimlik.Controls.Add(kimlikButonBar);

        // Sağ: Tarih Aralığı & Veri Çekme
        var grpSenkron = new GroupControl
        {
            Text = "Canlı Veri Senkronizasyonu (Ürünler + Siparişler + Hakedişler)",
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 0, 0, 0),
            Padding = new Padding(10)
        };
        UiYardimcisi.GrupBaslikAyarla(grpSenkron);

        var tarihBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 142,
            ColumnCount = 4,
            RowCount = 4
        };
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        tarihBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
        tarihBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
        tarihBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
        tarihBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40f));

        _dtBaslangic.DateTime = DateTime.Today.AddDays(-30);
        _dtBitis.DateTime = DateTime.Today;

        tarihBar.Controls.Add(new LabelControl { Text = "Başlangıç:" }, 0, 0);
        tarihBar.Controls.Add(_dtBaslangic, 1, 0);
        tarihBar.Controls.Add(new LabelControl { Text = "Bitiş:" }, 2, 0);
        tarihBar.Controls.Add(_dtBitis, 3, 0);

        var hizliGunBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 2)
        };
        var btn30 = HizliGunButonu("Son 30 Gün", 30, 110);
        var btn90 = HizliGunButonu("Son 90 Gün", 90, 110);
        var btn180 = HizliGunButonu("Son 180 Gün", 180, 118);
        hizliGunBar.Controls.AddRange([btn30, btn90, btn180]);

        tarihBar.Controls.Add(hizliGunBar, 0, 1);
        tarihBar.SetColumnSpan(hizliGunBar, 4);

        _chkSadeceStokluUrunler.Dock = DockStyle.Fill;
        _chkSadeceStokluUrunler.Properties.AutoWidth = false;
        _chkSadeceStokluUrunler.Properties.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _chkSadeceStokluUrunler.Properties.Appearance.Options.UseTextOptions = true;
        tarihBar.Controls.Add(_chkSadeceStokluUrunler, 0, 2);
        tarihBar.SetColumnSpan(_chkSadeceStokluUrunler, 4);

        _btnVeriCek = new SimpleButton
        {
            Text = "Trendyol Hesabımdan Verileri Çek (Canlı Mod)",
            Dock = DockStyle.Fill,
            Height = 34,
            Margin = new Padding(0, 2, 0, 4)
        };
        _btnVeriCek.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        _btnVeriCek.Appearance.ForeColor = Color.White;
        _btnVeriCek.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _btnVeriCek.Appearance.Options.UseBackColor = true;
        _btnVeriCek.Appearance.Options.UseForeColor = true;
        _btnVeriCek.Appearance.Options.UseFont = true;
        _btnVeriCek.Click += async (_, _) => await TrendyolVerileriniCekAsync();

        tarihBar.Controls.Add(_btnVeriCek, 0, 3);
        tarihBar.SetColumnSpan(_btnVeriCek, 4);

        _progressBar.Properties.ShowTitle = true;
        _progressBar.Properties.PercentView = true;
        _progressBar.Properties.Minimum = 0;
        _progressBar.Properties.Maximum = 100;

        _memoLog.Properties.ReadOnly = true;
        _memoLog.Properties.ScrollBars = ScrollBars.Vertical;
        _memoLog.Font = new Font("Consolas", 8.8F);
        _memoLog.Properties.NullValuePrompt = "Senkronizasyon ve XML işlem günlükleri burada görüntülenecektir...";

        grpSenkron.Controls.Add(_memoLog);
        grpSenkron.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 5 });
        grpSenkron.Controls.Add(_progressBar);
        grpSenkron.Controls.Add(tarihBar);

        ustGrid.Controls.Add(grpKimlik, 0, 0);
        ustGrid.Controls.Add(grpSenkron, 1, 0);
        splitAna.Panel1.Controls.Add(ustGrid);

        // --- ALT PANEL: HAKEDİŞ DOĞRULAMA RAPORU (VALIDATION) ---
        var grpDogrulama = new GroupControl
        {
            Text = "Hakediş Doğrulama Raporu (Tahmini vs Gerçekleşen Trendyol Hakedişi)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        UiYardimcisi.GrupBaslikAyarla(grpDogrulama);

        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 118,
            ColumnCount = 4,
            RowCount = 1
        };
        for (var i = 0; i < 4; i++)
            kpiPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("ORTALAMA SAPMA (%)", UiYardimcisi.RenkTrendyolTuruncu, out _lblOrtSapma, out _lblOrtSapmaAlt), 0, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("KARŞILAŞTIRILAN SİPARİŞ", UiYardimcisi.RenkMavi, out _lblKarsilastirilan, out _lblKarsilastirilanAlt), 1, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("İADE ZARARI (₺)", UiYardimcisi.RenkKirmizi, out _lblIadeZarari, out _lblIadeZarariAlt), 2, 0);
        kpiPanel.Controls.Add(UiYardimcisi.KpiKartOlustur("KOMİSYON UYUŞMAZLIĞI", UiYardimcisi.RenkMor, out _lblKomUyusmazlik, out _lblKomUyusmazlikAlt), 3, 0);

        var dogrulamaBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            MinimumSize = new Size(0, 42),
            Padding = new Padding(2, 5, 2, 4),
            WrapContents = true
        };

        _btnKomisyonUygula = new SimpleButton
        {
            Text = "Gerçek Komisyon Oranlarını Ürünlere Uygula",
            Width = 355,
            Height = 32,
            Margin = new Padding(0, 2, 8, 2)
        };
        _btnKomisyonUygula.Appearance.BackColor = UiYardimcisi.RenkMor;
        _btnKomisyonUygula.Appearance.ForeColor = Color.White;
        _btnKomisyonUygula.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _btnKomisyonUygula.Appearance.Options.UseBackColor = true;
        _btnKomisyonUygula.Appearance.Options.UseForeColor = true;
        _btnKomisyonUygula.Appearance.Options.UseFont = true;
        _btnKomisyonUygula.Click += async (_, _) => await KomisyonOranlariniUygulaAsync();

        var btnExcel = new SimpleButton
        {
            Text = "Doğrulama Raporunu Excel'e Aktar",
            Width = 265,
            Height = 32,
            Margin = new Padding(0, 2, 0, 2)
        };
        btnExcel.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnExcel.Appearance.ForeColor = Color.White;
        btnExcel.Appearance.Options.UseBackColor = true;
        btnExcel.Appearance.Options.UseForeColor = true;

        _gridDogrulama = new GridControl { Dock = DockStyle.Fill };
        _viewDogrulama = new GridView(_gridDogrulama);
        _gridDogrulama.MainView = _viewDogrulama;
        UiYardimcisi.GridViewTemelAyarla(_viewDogrulama, findPanel: true);
        _viewDogrulama.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(HakedisDogrulamaSatirDto.SapmaTutari) && e.CellValue is decimal sapma)
            {
                e.Appearance.ForeColor = sapma < 0 ? UiYardimcisi.RenkKirmiziMetin : UiYardimcisi.RenkYesilMetin;
                e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
            }
        };

        btnExcel.Click += (_, _) => UiYardimcisi.ExcelOlarakDisaAktar(_gridDogrulama, "Hakedis_Dogrulama_Raporu");

        dogrulamaBar.Controls.AddRange([_btnKomisyonUygula, btnExcel]);

        grpDogrulama.Controls.Add(_gridDogrulama);
        grpDogrulama.Controls.Add(dogrulamaBar);
        grpDogrulama.Controls.Add(kpiPanel);
        splitAna.Panel2.Controls.Add(grpDogrulama);

        Controls.Add(splitAna);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        Controls.Add(_pnlModBandi);
    }

    public async Task VerileriYenileAsync()
    {
        var cfg = YerelYapilandirmaServisi.Yukle();
        _txtSupplierId.Text = cfg.TrendyolSupplierId ?? string.Empty;
        _txtApiKey.Text = cfg.TrendyolApiKey ?? string.Empty;
        _txtApiSecret.Text = cfg.TrendyolApiSecret ?? string.Empty;
        _txtXmlUrl.Text = cfg.TedarikciXmlUrl ?? string.Empty;

        ModBandiniGuncelle(cfg);

        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var rapor = await kapsam.TrendyolEntegrasyonServisi.HakedisDogrulamaRaporuGetirAsync();
        _sonUyusmazliklar = rapor.KomisyonUyusmazliklari;

        _lblOrtSapma.Text = $"%{rapor.OrtalamaSapmaYuzde:N2}";
        _lblOrtSapmaAlt.Text = $"Toplam Net Sapma: {rapor.ToplamSapmaTutari:+0.00;-0.00;0.00} ₺";

        _lblKarsilastirilan.Text = $"{rapor.KarsilastirilanSiparisSayisi:N0}";
        _lblKarsilastirilanAlt.Text = "Mutabık eşleşen sipariş adedi";

        _lblIadeZarari.Text = $"{rapor.IadeZarariTutari:N2} ₺";
        _lblIadeZarariAlt.Text = "İade kargo + operasyon kaybı";

        _lblKomUyusmazlik.Text = $"{rapor.KomisyonUyusmazlikSayisi:N0} Ürün";
        _lblKomUyusmazlikAlt.Text = rapor.KomisyonUyusmazlikSayisi > 0
            ? "Tek tıkla ürünlere uygulanabilir"
            : "Tüm komisyon oranları tutarlı";

        _btnKomisyonUygula.Enabled = rapor.KomisyonUyusmazlikSayisi > 0;

        _gridDogrulama.DataSource = rapor.Satirlar;
        _viewDogrulama.PopulateColumns();
        if (_viewDogrulama.Columns[nameof(HakedisDogrulamaSatirDto.SiparisId)] is { } cId) cId.Visible = false;
        if (_viewDogrulama.Columns[nameof(HakedisDogrulamaSatirDto.TrendyolSiparisNo)] is { } c1) c1.Caption = "Sipariş No";
        if (_viewDogrulama.Columns[nameof(HakedisDogrulamaSatirDto.UrunSku)] is { } c2) c2.Caption = "SKU";
        if (_viewDogrulama.Columns[nameof(HakedisDogrulamaSatirDto.UrunBaslik)] is { } c3) c3.Caption = "Ürün";
        UiYardimcisi.TarihSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.SiparisTarihi), "Sipariş Tarihi");
        if (_viewDogrulama.Columns[nameof(HakedisDogrulamaSatirDto.Durum)] is { } c4) c4.Caption = "Durum";
        UiYardimcisi.ParaSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.SatisFiyati), "Satış (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.BeklenenHakedis), "Tahmini Hakediş (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.GerceklesenHakedis), "Gerçekleşen (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.SapmaTutari), "Sapma (₺)");
        UiYardimcisi.YuzdeSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.SapmaYuzde), "Sapma %");
        UiYardimcisi.TarihSutunuFormatla(_viewDogrulama, nameof(HakedisDogrulamaSatirDto.OdemeTarihi), "Ödeme Tarihi");
        UiYardimcisi.SutunlariSigdir(_viewDogrulama);
    }

    private void ModBandiniGuncelle(YerelYapilandirmaDto cfg)
    {
        if (cfg.CanliApiModu && YerelYapilandirmaServisi.TrendyolKimlikBilgileriTamMi(cfg))
        {
            _lblModDurum.Text = $"🟢 CANLI TRENDYOL HESABI MODU AKTİF (Supplier ID: {cfg.TrendyolSupplierId})";
            _lblModDurum.Appearance.ForeColor = UiYardimcisi.RenkYesilMetin;
            _pnlModBandi.Appearance.BackColor = UiYardimcisi.RenkYesilZemin;
        }
        else
        {
            _lblModDurum.Text = "🟠 DEMO (ÖRNEK VERİ) MODU AKTİF — Canlı hesap bilgilerinizi girip senkronize edebilirsiniz";
            _lblModDurum.Appearance.ForeColor = UiYardimcisi.RenkTuruncuMetin;
            _pnlModBandi.Appearance.BackColor = UiYardimcisi.RenkTuruncuZemin;
        }
        _lblModDurum.Appearance.Options.UseForeColor = true;
        _pnlModBandi.Appearance.Options.UseBackColor = true;
        _modDegistiCallback?.Invoke();
    }

    private void KimlikBilgileriniKaydet()
    {
        try
        {
            var yol = YerelYapilandirmaServisi.Guncelle(c =>
            {
                c.TrendyolSupplierId = string.IsNullOrWhiteSpace(_txtSupplierId.Text) ? null : _txtSupplierId.Text.Trim();
                c.TrendyolApiKey = string.IsNullOrWhiteSpace(_txtApiKey.Text) ? null : _txtApiKey.Text.Trim();
                c.TrendyolApiSecret = string.IsNullOrWhiteSpace(_txtApiSecret.Text) ? null : _txtApiSecret.Text.Trim();
                c.TedarikciXmlUrl = string.IsNullOrWhiteSpace(_txtXmlUrl.Text) ? null : _txtXmlUrl.Text.Trim();
            });

            LogEkle($"Yerel yapılandırma kaydedildi: {yol}");
            UiYardimcisi.BilgiGoster(
                $"Trendyol API ve XML bilgileri yalnızca yerel appsettings.Local.json dosyasına kaydedildi:\n{yol}",
                "Bilgiler Kaydedildi");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Bilgiler kaydedilemedi:\n{ex.Message}");
        }
    }

    private async Task BaglantiTestEtAsync()
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            _btnBaglantiTest.Enabled = false;
            LogEkle("Trendyol Partner API bağlantısı test ediliyor...");

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var (_, mesaj) = await kapsam.TrendyolEntegrasyonServisi.BaglantiTestEtAsync(
                _txtSupplierId.Text,
                _txtApiKey.Text,
                _txtApiSecret.Text);

            LogEkle($"[BAŞARILI] {mesaj}");
            UiYardimcisi.BilgiGoster(mesaj, "Bağlantı Başarılı");
        }
        catch (TrendyolApiException ex)
        {
            LogEkle($"[API HATASI] {ex.Message}");
            UiYardimcisi.UyariGoster(ex.Message, "Trendyol API Hatası");
        }
        catch (Exception ex)
        {
            LogEkle($"[HATA] {ex.Message}");
            UiYardimcisi.HataGoster($"Bağlantı testi başarısız:\n{ex.Message}");
        }
        finally
        {
            _btnBaglantiTest.Enabled = true;
            Cursor = Cursors.Default;
        }
    }

    private sealed class KronolojikUiIlerleme(Control kontrol, Action<(int Yuzde, string Mesaj)> guncelle)
        : IProgress<(int Yuzde, string Mesaj)>
    {
        public void Report((int Yuzde, string Mesaj) value)
        {
            if (kontrol.IsDisposed)
                return;

            if (kontrol.InvokeRequired)
                kontrol.Invoke(() => guncelle(value));
            else
                guncelle(value);
        }
    }

    private async Task TrendyolVerileriniCekAsync()
    {
        try
        {
            YerelYapilandirmaServisi.Guncelle(c =>
            {
                c.TrendyolSupplierId = string.IsNullOrWhiteSpace(_txtSupplierId.Text) ? null : _txtSupplierId.Text.Trim();
                c.TrendyolApiKey = string.IsNullOrWhiteSpace(_txtApiKey.Text) ? null : _txtApiKey.Text.Trim();
                c.TrendyolApiSecret = string.IsNullOrWhiteSpace(_txtApiSecret.Text) ? null : _txtApiSecret.Text.Trim();
            });

            Cursor = Cursors.WaitCursor;
            _btnVeriCek.Enabled = false;
            _progressBar.EditValue = 0;
            LogEkle($"Canlı senkronizasyon başlatıldı ({_dtBaslangic.DateTime:dd.MM.yyyy} - {_dtBitis.DateTime:dd.MM.yyyy})...");

            // Senkron UI ilerleme adaptörü: tüm adım satırları gerçek zamanında ve [ÖZET]'ten önce kronolojik sırayla eklenir.
            var progress = new KronolojikUiIlerleme(this, p =>
            {
                _progressBar.EditValue = Math.Clamp(p.Yuzde, 0, 100);
                LogEkle(p.Mesaj);
                _progressBar.Update();
                _memoLog.Update();
            });

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var sonuc = await kapsam.TrendyolEntegrasyonServisi.VerileriSenkronizeEtAsync(
                _dtBaslangic.DateTime.Date,
                _dtBitis.DateTime.Date,
                sadeceStokluUrunler: _chkSadeceStokluUrunler.Checked,
                progress);

            foreach (var msg in sonuc.Mesajlar)
                LogEkle($"[ÖZET] {msg}");

            _progressBar.EditValue = 100;
            LogEkle("Tamamlandı.");

            await VerileriYenileAsync();
            if (sonuc.KomisyonUyusmazliklari.Count > 0)
            {
                _sonUyusmazliklar = sonuc.KomisyonUyusmazliklari;
                _btnKomisyonUygula.Enabled = true;
            }

            UiYardimcisi.BilgiGoster(string.Join("\n\n", sonuc.Mesajlar), "Trendyol Senkronizasyonu Tamamlandı");
        }
        catch (TrendyolApiException ex)
        {
            LogEkle($"[API HATASI] {ex.Message}");
            UiYardimcisi.UyariGoster(ex.Message, "Trendyol API Hatası");
        }
        catch (Exception ex)
        {
            LogEkle($"[HATA] {ex.Message}");
            UiYardimcisi.HataGoster($"Veri çekme işlemi sırasında hata oluştu:\n{ex.Message}");
        }
        finally
        {
            _btnVeriCek.Enabled = true;
            Cursor = Cursors.Default;
        }
    }

    private async Task XmlSenkronizeEtAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtXmlUrl.Text))
        {
            UiYardimcisi.UyariGoster("Lütfen geçerli bir Tedarikçi XML URL adresi veya yerel dosya yolu girin.");
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _btnXmlGuncelle.Enabled = false;
            LogEkle($"Tedarikçi XML senkronize ediliyor: {_txtXmlUrl.Text}");

            YerelYapilandirmaServisi.Guncelle(c => c.TedarikciXmlUrl = _txtXmlUrl.Text.Trim());

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var sonuc = await kapsam.TrendyolEntegrasyonServisi.XmlSenkronizeEtAsync(_txtXmlUrl.Text);

            foreach (var msg in sonuc.Mesajlar)
                LogEkle($"[XML] {msg}");

            await VerileriYenileAsync();
            UiYardimcisi.BilgiGoster(string.Join("\n", sonuc.Mesajlar), "XML Senkronizasyonu Tamamlandı");
        }
        catch (Exception ex)
        {
            LogEkle($"[XML HATA] {ex.Message}");
            UiYardimcisi.HataGoster($"XML senkronizasyonu başarısız:\n{ex.Message}");
        }
        finally
        {
            _btnXmlGuncelle.Enabled = true;
            Cursor = Cursors.Default;
        }
    }

    private async Task KomisyonOranlariniUygulaAsync()
    {
        if (_sonUyusmazliklar.Count == 0)
        {
            UiYardimcisi.BilgiGoster("Uygulanacak komisyon uyuşmazlığı bulunmuyor.");
            return;
        }

        var onizleme = string.Join("\n", _sonUyusmazliklar.Take(6).Select(u =>
            $"• {u.TrendyolSku}: %{u.SistemKomisyonOrani:N2} → %{u.GercekTrendyolKomisyonOrani:N2}"));

        if (!UiYardimcisi.OnayAl(
                $"Aşağıdaki {_sonUyusmazliklar.Count} ürünün Özel Komisyon Oranı güncellenecek:\n\n{onizleme}\n\nDevam edilsin mi?",
                "Gerçek Komisyon Oranlarını Uygula"))
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var adet = await kapsam.TrendyolEntegrasyonServisi.GercekKomisyonOranlariniUygulaAsync(_sonUyusmazliklar);
            LogEkle($"{adet} ürünün Özel Komisyon Oranı gerçek Trendyol verileriyle güncellendi.");
            UiYardimcisi.BilgiGoster($"{adet} ürünün komisyon oranı başarıyla güncellendi.");
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Komisyon oranları uygulanamadı:\n{ex.Message}");
        }
    }

    private async Task MevcutUrunlereVeriUretAsync()
    {
        if (!UiYardimcisi.OnayAl(
                "Yalnızca veritabanındaki mevcut kendi ürünleriniz kullanılarak (hiçbir yeni ürün eklenmeden veya mevcut ürünler silinmeden):\n" +
                "• 0 stoklu ürünler aktif stoklara güncellenecek\n" +
                "• 25 gerçekçi sipariş & hakediş kaydı\n" +
                "• 4 aktif tek-kargo ürün seti\n" +
                "• 5 farklı tipte kampanya kaydı oluşturulacak.\n\nCanlı API modu korunacaktır. Devam edilsin mi?",
                "Mevcut Ürünlere Mağaza Verisi Üret"))
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var ozetMesaj = await kapsam.TrendyolEntegrasyonServisi.MevcutUrunlereMagazaVerisiUretAsync();
            LogEkle(ozetMesaj.Replace("\n", " | "));
            await VerileriYenileAsync();
            UiYardimcisi.BilgiGoster(ozetMesaj, "Mağaza Verileri Hazır");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Veri üretilirken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task DemoVerisineSifirlaAsync()
    {
        if (!UiYardimcisi.OnayAl(
                "Mevcut ürün, sipariş, set ve kampanya kayıtları temizlenip 15 örnek ürün + 25 sipariş demo verisine dönülecek.\nDevam etmek istiyor musunuz?",
                "Demo Verilerine Sıfırla"))
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            await kapsam.TrendyolEntegrasyonServisi.DemoVerilerineSifirlaAsync();
            LogEkle("Veritabanı 15 örnek ürün ve 25 sipariş/hakediş demo verisine sıfırlandı.");
            await VerileriYenileAsync();
            UiYardimcisi.BilgiGoster("Demo verileri başarıyla yeniden oluşturuldu.", "Demo Modu Hazır");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Demo verilerine sıfırlanamadı:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private SimpleButton HizliGunButonu(string metin, int gun, int genislik)
    {
        var btn = new SimpleButton { Text = metin, Width = genislik, Height = 30, Margin = new Padding(0, 2, 6, 2) };
        btn.Click += (_, _) =>
        {
            _dtBitis.DateTime = DateTime.Today;
            _dtBaslangic.DateTime = DateTime.Today.AddDays(-gun);
        };
        return btn;
    }

    private void LogEkle(string mesaj)
    {
        var satir = $"[{DateTime.Now:HH:mm:ss}] {mesaj}";
        _memoLog.Text = string.IsNullOrEmpty(_memoLog.Text)
            ? satir
            : $"{_memoLog.Text}{Environment.NewLine}{satir}";
        _memoLog.SelectionStart = _memoLog.Text.Length;
        _memoLog.ScrollToCaret();
    }

    private static void SatirEkle(TableLayoutPanel table, int row, string etiket, Control kontrol)
    {
        var lbl = new LabelControl { Text = etiket, Dock = DockStyle.Fill };
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        lbl.Appearance.Options.UseTextOptions = true;
        table.Controls.Add(lbl, 0, row);
        table.Controls.Add(kontrol, 1, row);
    }
}
