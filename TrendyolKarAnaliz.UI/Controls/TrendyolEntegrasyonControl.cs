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
        _pnlModBandi.Height = 48;
        _pnlModBandi.Padding = new Padding(12, 8, 12, 8);
        _pnlModBandi.BorderStyle = BorderStyles.Simple;
        _pnlModBandi.Appearance.BackColor = UiYardimcisi.RenkKartZemin;
        _pnlModBandi.Appearance.Options.UseBackColor = true;

        _lblModDurum.Dock = DockStyle.Left;
        _lblModDurum.Appearance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _lblModDurum.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _lblModDurum.Appearance.Options.UseFont = true;
        _lblModDurum.Appearance.Options.UseTextOptions = true;
        _lblModDurum.Text = "🟠 DEMO (ÖRNEK VERİ) MODU AKTİF";

        var btnDemoSifirla = new SimpleButton
        {
            Text = "Örnek Verilere Sıfırla / Demo Verisi Üret",
            Dock = DockStyle.Right,
            Width = 265
        };
        btnDemoSifirla.Appearance.BackColor = UiYardimcisi.RenkKoyuGri;
        btnDemoSifirla.Appearance.ForeColor = Color.White;
        btnDemoSifirla.Appearance.Options.UseBackColor = true;
        btnDemoSifirla.Appearance.Options.UseForeColor = true;
        btnDemoSifirla.Click += async (_, _) => await DemoVerisineSifirlaAsync();

        _pnlModBandi.Controls.Add(_lblModDurum);
        _pnlModBandi.Controls.Add(btnDemoSifirla);

        // 2. ANA DİKEY BÖLME (ÜST: API/XML + SENKRON | ALT: HAKEDİŞ DOĞRULAMA RAPORU)
        var splitAna = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            SplitterPosition = 295
        };

        // --- ÜST PANEL: SOL KİMLİK & XML | SAĞ SENKRONİZASYON ---
        var splitUst = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            SplitterPosition = 580
        };

        var grpKimlik = new GroupControl
        {
            Text = "Trendyol Partner API & Tedarikçi XML Ayarları (appsettings.Local.json)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        var tblKimlik = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2
        };
        tblKimlik.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135f));
        tblKimlik.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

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
            Height = 40,
            Padding = new Padding(0, 4, 0, 2),
            WrapContents = false
        };

        var btnBilgiKaydet = new SimpleButton { Text = "Bilgileri Kaydet", Width = 120, Height = 30 };
        btnBilgiKaydet.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnBilgiKaydet.Appearance.ForeColor = Color.White;
        btnBilgiKaydet.Appearance.Options.UseBackColor = true;
        btnBilgiKaydet.Appearance.Options.UseForeColor = true;
        btnBilgiKaydet.Click += (_, _) => KimlikBilgileriniKaydet();

        _btnBaglantiTest = new SimpleButton { Text = "Bağlantıyı Test Et", Width = 140, Height = 30 };
        _btnBaglantiTest.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        _btnBaglantiTest.Appearance.ForeColor = Color.White;
        _btnBaglantiTest.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _btnBaglantiTest.Appearance.Options.UseBackColor = true;
        _btnBaglantiTest.Appearance.Options.UseForeColor = true;
        _btnBaglantiTest.Appearance.Options.UseFont = true;
        _btnBaglantiTest.Click += async (_, _) => await BaglantiTestEtAsync();

        _btnXmlGuncelle = new SimpleButton { Text = "XML'den Stok/Fiyat Güncelle", Width = 190, Height = 30 };
        _btnXmlGuncelle.Appearance.BackColor = UiYardimcisi.RenkYesil;
        _btnXmlGuncelle.Appearance.ForeColor = Color.White;
        _btnXmlGuncelle.Appearance.Options.UseBackColor = true;
        _btnXmlGuncelle.Appearance.Options.UseForeColor = true;
        _btnXmlGuncelle.Click += async (_, _) => await XmlSenkronizeEtAsync();

        kimlikButonBar.Controls.AddRange([btnBilgiKaydet, _btnBaglantiTest, _btnXmlGuncelle]);

        grpKimlik.Controls.Add(tblKimlik);
        grpKimlik.Controls.Add(kimlikButonBar);
        splitUst.Panel1.Controls.Add(grpKimlik);

        // Sağ: Tarih Aralığı & Veri Çekme
        var grpSenkron = new GroupControl
        {
            Text = "Canlı Veri Senkronizasyonu (Ürünler + Siparişler + Hakedişler)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        var tarihBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 76,
            ColumnCount = 4
        };
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60f));
        tarihBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        _dtBaslangic.DateTime = DateTime.Today.AddDays(-30);
        _dtBitis.DateTime = DateTime.Today;

        tarihBar.Controls.Add(new LabelControl { Text = "Başlangıç:" }, 0, 0);
        tarihBar.Controls.Add(_dtBaslangic, 1, 0);
        tarihBar.Controls.Add(new LabelControl { Text = "Bitiş:" }, 2, 0);
        tarihBar.Controls.Add(_dtBitis, 3, 0);

        var hizliGunBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        var btn30 = HizliGunButonu("Son 30 Gün", 30);
        var btn90 = HizliGunButonu("Son 90 Gün", 90);
        var btn180 = HizliGunButonu("Son 180 Gün", 180);

        _btnVeriCek = new SimpleButton { Text = "Trendyol Hesabımdan Verileri Çek", Width = 235, Height = 30 };
        _btnVeriCek.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        _btnVeriCek.Appearance.ForeColor = Color.White;
        _btnVeriCek.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _btnVeriCek.Appearance.Options.UseBackColor = true;
        _btnVeriCek.Appearance.Options.UseForeColor = true;
        _btnVeriCek.Appearance.Options.UseFont = true;
        _btnVeriCek.Click += async (_, _) => await TrendyolVerileriniCekAsync();

        hizliGunBar.Controls.AddRange([btn30, btn90, btn180, _btnVeriCek]);
        tarihBar.Controls.Add(hizliGunBar, 0, 1);
        tarihBar.SetColumnSpan(hizliGunBar, 4);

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
        splitUst.Panel2.Controls.Add(grpSenkron);

        splitAna.Panel1.Controls.Add(splitUst);

        // --- ALT PANEL: HAKEDİŞ DOĞRULAMA RAPORU (VALIDATION) ---
        var grpDogrulama = new GroupControl
        {
            Text = "Hakediş Doğrulama Raporu (Tahmini vs Gerçekleşen Trendyol Hakedişi)",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };

        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 104,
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
            Height = 38,
            Padding = new Padding(2, 4, 2, 2),
            WrapContents = false
        };

        _btnKomisyonUygula = new SimpleButton { Text = "Gerçek Komisyon Oranlarını Ürünlere Uygula", Width = 290, Height = 30 };
        _btnKomisyonUygula.Appearance.BackColor = UiYardimcisi.RenkMor;
        _btnKomisyonUygula.Appearance.ForeColor = Color.White;
        _btnKomisyonUygula.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _btnKomisyonUygula.Appearance.Options.UseBackColor = true;
        _btnKomisyonUygula.Appearance.Options.UseForeColor = true;
        _btnKomisyonUygula.Appearance.Options.UseFont = true;
        _btnKomisyonUygula.Click += async (_, _) => await KomisyonOranlariniUygulaAsync();

        var btnExcel = new SimpleButton { Text = "Doğrulama Raporunu Excel'e Aktar", Width = 225, Height = 30 };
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
        _viewDogrulama.BestFitColumns();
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

    private async Task TrendyolVerileriniCekAsync()
    {
        try
        {
            // Önce formdaki güncel anahtarları yerel dosyaya kaydet
            YerelYapilandirmaServisi.Guncelle(c =>
            {
                c.TrendyolSupplierId = string.IsNullOrWhiteSpace(_txtSupplierId.Text) ? null : _txtSupplierId.Text.Trim();
                c.TrendyolApiKey = string.IsNullOrWhiteSpace(_txtApiKey.Text) ? null : _txtApiKey.Text.Trim();
                c.TrendyolApiSecret = string.IsNullOrWhiteSpace(_txtApiSecret.Text) ? null : _txtApiSecret.Text.Trim();
            });

            Cursor = Cursors.WaitCursor;
            _btnVeriCek.Enabled = false;
            _progressBar.EditValue = 0;
            LogEkle($"Senkronizasyon başlatıldı ({_dtBaslangic.DateTime:dd.MM.yyyy} - {_dtBitis.DateTime:dd.MM.yyyy})...");

            var progress = new Progress<(int Yuzde, string Mesaj)>(p =>
            {
                _progressBar.EditValue = Math.Clamp(p.Yuzde, 0, 100);
                LogEkle(p.Mesaj);
            });

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var sonuc = await kapsam.TrendyolEntegrasyonServisi.VerileriSenkronizeEtAsync(
                _dtBaslangic.DateTime.Date,
                _dtBitis.DateTime.Date,
                progress);

            foreach (var msg in sonuc.Mesajlar)
                LogEkle($"[ÖZET] {msg}");

            await VerileriYenileAsync();
            if (sonuc.KomisyonUyusmazliklari.Count > 0)
            {
                _sonUyusmazliklar = sonuc.KomisyonUyusmazliklari;
                _btnKomisyonUygula.Enabled = true;
            }

            UiYardimcisi.BilgiGoster(string.Join("\n", sonuc.Mesajlar), "Trendyol Senkronizasyonu Tamamlandı");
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

    private SimpleButton HizliGunButonu(string metin, int gun)
    {
        var btn = new SimpleButton { Text = metin, Width = 88, Height = 30 };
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
        lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        lbl.Appearance.Options.UseTextOptions = true;
        table.Controls.Add(lbl, 0, row);
        table.Controls.Add(kontrol, 1, row);
    }
}
