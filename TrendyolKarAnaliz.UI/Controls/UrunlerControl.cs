using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Forms;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Ürün kataloğu CRUD, Excel/PDF dışa aktarım, Canlı 10 Kalem Kâr Simülatörü ve Gemini AI Analizi ekranı.
/// </summary>
public class UrunlerControl : XtraUserControl, IVeriYenilenebilir
{
    private readonly GridControl _gridUrunler;
    private readonly GridView _viewUrunler;

    // Canlı Simülatör Girişleri
    private readonly LabelControl _lblSeciliUrun;
    private readonly SpinEdit _spnSatisFiyati = new();
    private readonly ComboBoxEdit _cmbKargoFirmasi = new();
    private readonly SpinEdit _spnDesi = new();
    private readonly SpinEdit _spnReklam = new();
    private readonly CheckEdit _chkZamaninda = new() { Text = "Zamanında Teslim (Barem Avantajı)", Checked = true };

    // 10 Kalemli Kırılım Etiketleri
    private readonly LabelControl _lblMaliyet = new();
    private readonly LabelControl _lblKomisyon = new();
    private readonly LabelControl _lblKargo = new();
    private readonly LabelControl _lblPlatform = new();
    private readonly LabelControl _lblStopaj = new();
    private readonly LabelControl _lblKdvMahs = new();
    private readonly LabelControl _lblIade = new();
    private readonly LabelControl _lblReklam = new();
    private readonly PanelControl _pnlNetKar = new();
    private readonly LabelControl _lblNetKarDeger = new();
    private readonly LabelControl _lblUyarilar = new();

    // Gemini AI Analizi
    private readonly SimpleButton _btnAiAnaliz;
    private readonly MemoEdit _memoAiSonuc;

    private List<Urun> _urunler = [];
    private KarKirilimiDto? _sonKirilim;
    private bool _simulasyonGuncelleniyor;

    public UrunlerControl()
    {
        Padding = new Padding(4);

        var splitAna = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            SplitterPosition = 700,
            PanelVisibility = SplitPanelVisibility.Both
        };

        _gridUrunler = new GridControl { Dock = DockStyle.Fill };
        _viewUrunler = new GridView(_gridUrunler);
        _gridUrunler.MainView = _viewUrunler;
        UiYardimcisi.GridViewTemelAyarla(_viewUrunler, findPanel: true, showGroupPanel: true);
        _viewUrunler.FocusedRowChanged += async (_, _) => await SeciliUrunDegistiAsync();
        _viewUrunler.DoubleClick += async (_, _) => await SeciliUrunDuzenleAsync();

        // --- SOL PANEL: Toolbar + Ürünler Grid ---
        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(4, 6, 4, 4),
            WrapContents = false,
            AutoScroll = true
        };

        var btnEkle = ButonOlustur("Yeni Ürün", UiYardimcisi.RenkTrendyolTuruncu, async () => await YeniUrunAsync());
        var btnDuzenle = ButonOlustur("Düzenle", UiYardimcisi.RenkKoyuGri, async () => await SeciliUrunDuzenleAsync());
        var btnSil = ButonOlustur("Sil", UiYardimcisi.RenkKirmizi, async () => await SeciliUrunSilAsync());
        var btnStok = ButonOlustur("Stok Güncelle", UiYardimcisi.RenkTuruncu, async () => await StokGuncelleAsync());
        var btnExcel = ButonOlustur("Excel'e Aktar", UiYardimcisi.RenkYesil, () => UiYardimcisi.ExcelOlarakDisaAktar(_gridUrunler, "Trendyol_Urunler"));
        var btnPdf = ButonOlustur("PDF'e Aktar", UiYardimcisi.RenkMor, () => UiYardimcisi.PdfOlarakDisaAktar(_gridUrunler, "Trendyol_Urunler"));

        toolbar.Controls.AddRange([btnEkle, btnDuzenle, btnSil, btnStok, btnExcel, btnPdf]);

        splitAna.Panel1.Controls.Add(_gridUrunler);
        splitAna.Panel1.Controls.Add(toolbar);

        // --- SAĞ PANEL: Canlı Kâr Simülatörü + Gemini AI Analizi ---
        var splitSag = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            SplitterPosition = 430
        };

        // Üst: Canlı Kâr Simülatörü
        var grpSim = new GroupControl
        {
            Text = "Canlı 10 Kalemli Kâr Simülatörü",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        var simScroll = new XtraScrollableControl { Dock = DockStyle.Fill };
        var simTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(4)
        };
        simTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
        simTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));

        _lblSeciliUrun = new LabelControl
        {
            Text = "Listeden bir ürün seçin...",
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Dock = DockStyle.Fill,
            Appearance =
            {
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = UiYardimcisi.RenkTrendyolTuruncu,
                Options = { UseFont = true, UseForeColor = true }
            }
        };
        simTable.Controls.Add(_lblSeciliUrun, 0, 0);
        simTable.SetColumnSpan(_lblSeciliUrun, 2);

        SpinHazirla(_spnSatisFiyati, 1m, 1_000_000m, 2);
        SpinHazirla(_spnDesi, 0.1m, 500m, 2);
        SpinHazirla(_spnReklam, 0m, 100_000m, 2);
        _cmbKargoFirmasi.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbKargoFirmasi.Dock = DockStyle.Fill;

        SatirEkle(simTable, 1, "Satış Fiyatı (₺):", _spnSatisFiyati);
        SatirEkle(simTable, 2, "Kargo Firması:", _cmbKargoFirmasi);
        SatirEkle(simTable, 3, "Desi:", _spnDesi);
        SatirEkle(simTable, 4, "Reklam Gideri (₺):", _spnReklam);

        simTable.Controls.Add(_chkZamaninda, 0, 5);
        simTable.SetColumnSpan(_chkZamaninda, 2);

        // Net Kâr Vurgu Banner
        _pnlNetKar.Dock = DockStyle.Fill;
        _pnlNetKar.Height = 46;
        _pnlNetKar.BorderStyle = BorderStyles.Simple;
        _pnlNetKar.Appearance.BackColor = UiYardimcisi.RenkKartZemin;
        _pnlNetKar.Appearance.Options.UseBackColor = true;
        _lblNetKarDeger.Dock = DockStyle.Fill;
        _lblNetKarDeger.AutoSizeMode = LabelAutoSizeMode.None;
        _lblNetKarDeger.Appearance.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _lblNetKarDeger.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        _lblNetKarDeger.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _lblNetKarDeger.Appearance.Options.UseFont = true;
        _lblNetKarDeger.Appearance.Options.UseTextOptions = true;
        _lblNetKarDeger.Text = "NET KÂR: —";
        _pnlNetKar.Controls.Add(_lblNetKarDeger);
        simTable.Controls.Add(_pnlNetKar, 0, 6);
        simTable.SetColumnSpan(_pnlNetKar, 2);

        BilgiSatiriEkle(simTable, 7, "Ürün Maliyeti (KDV Dahil):", _lblMaliyet);
        BilgiSatiriEkle(simTable, 8, "Komisyon:", _lblKomisyon);
        BilgiSatiriEkle(simTable, 9, "Kargo (KDV Dahil):", _lblKargo);
        BilgiSatiriEkle(simTable, 10, "Platform Hizmet Bedeli:", _lblPlatform);
        BilgiSatiriEkle(simTable, 11, "Stopaj (%1 KDV Hariç):", _lblStopaj);
        BilgiSatiriEkle(simTable, 12, "KDV Mahsuplaşma Farkı:", _lblKdvMahs);
        BilgiSatiriEkle(simTable, 13, "İade Riski Payı:", _lblIade);
        BilgiSatiriEkle(simTable, 14, "Reklam Gideri:", _lblReklam);

        _lblUyarilar.Dock = DockStyle.Fill;
        _lblUyarilar.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _lblUyarilar.Appearance.ForeColor = UiYardimcisi.RenkKirmizi;
        _lblUyarilar.Appearance.Options.UseForeColor = true;
        simTable.Controls.Add(_lblUyarilar, 0, 15);
        simTable.SetColumnSpan(_lblUyarilar, 2);

        simScroll.Controls.Add(simTable);
        grpSim.Controls.Add(simScroll);
        splitSag.Panel1.Controls.Add(grpSim);

        // Alt: Gemini AI Kâr & Set Analizi
        var grpAi = new GroupControl
        {
            Text = "Gemini AI — Kâr & Tek Kargo Set Analizi",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        _btnAiAnaliz = new SimpleButton
        {
            Text = "Gemini AI ile Kâr & Set Analizi Yap",
            Dock = DockStyle.Top,
            Height = 36
        };
        _btnAiAnaliz.Appearance.BackColor = UiYardimcisi.RenkMor;
        _btnAiAnaliz.Appearance.ForeColor = Color.White;
        _btnAiAnaliz.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _btnAiAnaliz.Appearance.Options.UseBackColor = true;
        _btnAiAnaliz.Appearance.Options.UseForeColor = true;
        _btnAiAnaliz.Appearance.Options.UseFont = true;
        _btnAiAnaliz.Click += async (_, _) => await GeminiAnalizCalistirAsync();

        _memoAiSonuc = new MemoEdit
        {
            Dock = DockStyle.Fill,
            Properties =
            {
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                NullValuePrompt = "Seçili ürün için AI kâr ve tek kargo set önerisi almak için yukarıdaki butona tıklayın."
            }
        };

        grpAi.Controls.Add(_memoAiSonuc);
        grpAi.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        grpAi.Controls.Add(_btnAiAnaliz);
        splitSag.Panel2.Controls.Add(grpAi);

        splitAna.Panel2.Controls.Add(splitSag);
        Controls.Add(splitAna);

        // Canlı hesaplama olayları
        _spnSatisFiyati.EditValueChanged += async (_, _) => await CanliSimulasyonHesaplaAsync();
        _cmbKargoFirmasi.SelectedIndexChanged += async (_, _) => await CanliSimulasyonHesaplaAsync();
        _spnDesi.EditValueChanged += async (_, _) => await CanliSimulasyonHesaplaAsync();
        _spnReklam.EditValueChanged += async (_, _) => await CanliSimulasyonHesaplaAsync();
        _chkZamaninda.CheckedChanged += async (_, _) => await CanliSimulasyonHesaplaAsync();
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var ayar = await kapsam.AyarlarServisi.AktifAyarlariGetirAsync();
        var firmalar = await kapsam.AyarlarServisi.KargoFirmalariniGetirAsync();
        _urunler = await kapsam.UrunServisi.TumunuGetirAsync();

        _simulasyonGuncelleniyor = true;
        try
        {
            var oncekiFirma = _cmbKargoFirmasi.Text;
            _cmbKargoFirmasi.Properties.Items.Clear();
            _cmbKargoFirmasi.Properties.Items.AddRange(firmalar);
            _cmbKargoFirmasi.Text = !string.IsNullOrWhiteSpace(oncekiFirma) && firmalar.Contains(oncekiFirma)
                ? oncekiFirma
                : ayar.VarsayilanKargoFirmasi;
        }
        finally
        {
            _simulasyonGuncelleniyor = false;
        }

        _gridUrunler.DataSource = _urunler;
        _viewUrunler.PopulateColumns();

        var gizliSutunlar = new[]
        {
            nameof(Urun.Id), nameof(Urun.OlusturmaTarihi), nameof(Urun.GuncellemeTarihi),
            nameof(Urun.SetUrunleri), nameof(Urun.Siparisler), nameof(Urun.Kampanyalar),
            nameof(Urun.UrunGrubu), nameof(Urun.Etiketler)
        };
        foreach (var ad in gizliSutunlar)
        {
            if (_viewUrunler.Columns[ad] is { } col) col.Visible = false;
        }

        if (_viewUrunler.Columns[nameof(Urun.TrendyolSku)] is { } c1) c1.Caption = "SKU";
        if (_viewUrunler.Columns[nameof(Urun.Baslik)] is { } c2) c2.Caption = "Ürün Başlığı";
        if (_viewUrunler.Columns[nameof(Urun.Kategori)] is { } c3) c3.Caption = "Kategori";
        if (_viewUrunler.Columns[nameof(Urun.AltKategori)] is { } c4) c4.Caption = "Alt Kategori";
        if (_viewUrunler.Columns[nameof(Urun.Marka)] is { } c5) c5.Caption = "Marka";
        UiYardimcisi.ParaSutunuFormatla(_viewUrunler, nameof(Urun.MaliyetFiyati), "Maliyet (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewUrunler, nameof(Urun.SatisFiyati), "Satış (₺)");
        if (_viewUrunler.Columns[nameof(Urun.StokAdedi)] is { } c6) c6.Caption = "Stok";
        if (_viewUrunler.Columns[nameof(Urun.Desi)] is { } c7) c7.Caption = "Desi";
        UiYardimcisi.YuzdeSutunuFormatla(_viewUrunler, nameof(Urun.OzelKomisyonOrani), "Özel Kom.");
        if (_viewUrunler.Columns[nameof(Urun.AktifMi)] is { } c8) c8.Caption = "Aktif";
        _viewUrunler.BestFitColumns();

        await SeciliUrunDegistiAsync();
    }

    private Urun? SeciliUrunGetir() => _viewUrunler.GetFocusedRow() as Urun;

    private async Task SeciliUrunDegistiAsync()
    {
        var urun = SeciliUrunGetir();
        if (urun is null)
        {
            _lblSeciliUrun.Text = "Listeden bir ürün seçin...";
            _lblNetKarDeger.Text = "NET KÂR: —";
            return;
        }

        _simulasyonGuncelleniyor = true;
        try
        {
            _lblSeciliUrun.Text = $"[{urun.TrendyolSku}] {urun.Baslik}";
            _spnSatisFiyati.Value = urun.SatisFiyati;
            _spnDesi.Value = urun.Desi;
            _spnReklam.Value = 0m;
        }
        finally
        {
            _simulasyonGuncelleniyor = false;
        }

        await CanliSimulasyonHesaplaAsync();
    }

    private async Task CanliSimulasyonHesaplaAsync()
    {
        if (_simulasyonGuncelleniyor)
            return;

        var urun = SeciliUrunGetir();
        if (urun is null)
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var kirilim = await kapsam.KarServisi.HesaplaAsync(
                urun,
                satisFiyati: _spnSatisFiyati.Value,
                zamanindaTeslimMi: _chkZamaninda.Checked,
                kargoFirmasi: _cmbKargoFirmasi.Text,
                desi: _spnDesi.Value,
                reklamGideri: _spnReklam.Value);

            _sonKirilim = kirilim;

            _lblMaliyet.Text = $"-{kirilim.MaliyetFiyati:N2} ₺";
            _lblKomisyon.Text = $"-{kirilim.KomisyonTutari:N2} ₺ (%{kirilim.KullanilanKomisyonOrani:N2})";
            _lblKargo.Text = $"-{kirilim.KargoToplam:N2} ₺ ({kirilim.KargoYontemi}, %{kirilim.KargoOraniYuzde:N1})";
            _lblPlatform.Text = $"-{kirilim.PlatformUcreti:N2} ₺";
            _lblStopaj.Text = $"-{kirilim.StopajTutari:N2} ₺";
            _lblKdvMahs.Text = $"-{kirilim.KdvMahsuplasma:N2} ₺";
            _lblIade.Text = $"-{kirilim.IadeRiski:N2} ₺";
            _lblReklam.Text = $"-{kirilim.ReklamGideri:N2} ₺";

            var pozitif = kirilim.NetKar >= 0;
            _pnlNetKar.Appearance.BackColor = pozitif
                ? UiYardimcisi.RenkYesilZemin
                : UiYardimcisi.RenkKirmiziZemin;
            _lblNetKarDeger.Appearance.ForeColor = pozitif ? UiYardimcisi.RenkYesilMetin : UiYardimcisi.RenkKirmiziMetin;
            _lblNetKarDeger.Appearance.Options.UseForeColor = true;
            _lblNetKarDeger.Text = $"NET KÂR: {kirilim.NetKar:N2} ₺  (Marj: %{kirilim.NetKarMarjiYuzde:N2})";

            _lblUyarilar.Text = kirilim.Uyarilar.Count > 0
                ? string.Join("\n", kirilim.Uyarilar.Select(u => $"• {u}"))
                : string.Empty;
        }
        catch (Exception ex)
        {
            _lblUyarilar.Text = $"Simülasyon uyarısı: {ex.Message}";
        }
    }

    private async Task YeniUrunAsync()
    {
        using var form = new UrunDuzenleForm();
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await VerileriYenileAsync();
        }
    }

    private async Task SeciliUrunDuzenleAsync()
    {
        var urun = SeciliUrunGetir();
        if (urun is null)
        {
            UiYardimcisi.UyariGoster("Lütfen düzenlemek için bir ürün seçin.");
            return;
        }

        using var form = new UrunDuzenleForm(urun);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await VerileriYenileAsync();
        }
    }

    private async Task SeciliUrunSilAsync()
    {
        var urun = SeciliUrunGetir();
        if (urun is null)
        {
            UiYardimcisi.UyariGoster("Lütfen silmek için bir ürün seçin.");
            return;
        }

        if (!UiYardimcisi.OnayAl($"'{urun.Baslik}' ({urun.TrendyolSku}) ürününü silmek istediğinize emin misiniz?"))
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            await kapsam.UrunServisi.SilAsync(urun.Id);
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Ürün silinemedi (sipariş veya sete bağlı olabilir):\n{ex.Message}");
        }
    }

    private async Task StokGuncelleAsync()
    {
        var urun = SeciliUrunGetir();
        if (urun is null)
        {
            UiYardimcisi.UyariGoster("Lütfen stoğunu güncellemek için bir ürün seçin.");
            return;
        }

        var girdi = XtraInputBox.Show(
            $"'{urun.Baslik}' için yeni stok adedini girin (0 yapılırsa bağlı aktif setler otomatik pasife çekilir):",
            "Stok Güncelle",
            urun.StokAdedi.ToString());

        if (string.IsNullOrWhiteSpace(girdi))
            return;

        if (!int.TryParse(girdi, out var yeniStok))
        {
            UiYardimcisi.UyariGoster("Lütfen geçerli bir tam sayı girin.");
            return;
        }

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var pasifSetSayisi = await kapsam.UrunServisi.StokGuncelleAsync(urun.Id, yeniStok);
            await VerileriYenileAsync();

            if (pasifSetSayisi > 0)
            {
                UiYardimcisi.BilgiGoster(
                    $"Stok 0 olarak güncellendi. Bu ürünü içeren {pasifSetSayisi} aktif set otomatik olarak pasife çekildi.",
                    "Set Stok Senkronizasyonu");
            }
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Stok güncellenemedi:\n{ex.Message}");
        }
    }

    private async Task GeminiAnalizCalistirAsync()
    {
        var urun = SeciliUrunGetir();
        if (urun is null)
        {
            UiYardimcisi.UyariGoster("Lütfen analiz edilecek bir ürün seçin.");
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _btnAiAnaliz.Enabled = false;
            _memoAiSonuc.Text = "Gemini 2.5 Flash analiz üretiyor, lütfen bekleyin...";

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var kirilim = _sonKirilim ?? await kapsam.KarServisi.HesaplaAsync(urun);
            var yanit = await kapsam.YapayZekaServisi.UrunKarVeSetAnaliziYapAsync(urun, kirilim, _urunler);
            _memoAiSonuc.Text = yanit;
        }
        catch (YapayZekaServisException ex)
        {
            _memoAiSonuc.Text = ex.Message;
            UiYardimcisi.UyariGoster(ex.Message, "Gemini AI Yapılandırma / Bağlantı Uyarısı");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"AI analizi sırasında hata oluştu:\n{ex.Message}");
        }
        finally
        {
            _btnAiAnaliz.Enabled = true;
            Cursor = Cursors.Default;
        }
    }

    private static SimpleButton ButonOlustur(string text, Color renk, Action onClick)
    {
        var btn = new SimpleButton { Text = text, Height = 30, AutoWidthInLayoutControl = true, Width = 112 };
        btn.Appearance.BackColor = renk;
        btn.Appearance.ForeColor = Color.White;
        btn.Appearance.Options.UseBackColor = true;
        btn.Appearance.Options.UseForeColor = true;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static void SpinHazirla(SpinEdit spn, decimal min, decimal max, int ondalik)
    {
        spn.Dock = DockStyle.Fill;
        spn.Properties.MinValue = min;
        spn.Properties.MaxValue = max;
        spn.Properties.IsFloatValue = ondalik > 0;
        spn.Properties.EditMask = $"n{ondalik}";
        spn.Properties.MaskSettings.UseMaskAsDisplayFormat = true;
    }

    private static void SatirEkle(TableLayoutPanel table, int row, string etiket, Control kontrol)
    {
        var lbl = new LabelControl { Text = etiket, Dock = DockStyle.Fill };
        lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        lbl.Appearance.Options.UseTextOptions = true;
        table.Controls.Add(lbl, 0, row);
        table.Controls.Add(kontrol, 1, row);
    }

    private static void BilgiSatiriEkle(TableLayoutPanel table, int row, string etiket, LabelControl degerLbl)
    {
        var lbl = new LabelControl
        {
            Text = etiket,
            Dock = DockStyle.Fill,
            Appearance = { ForeColor = UiYardimcisi.RenkMetinIkincil, Options = { UseForeColor = true } }
        };
        degerLbl.Dock = DockStyle.Fill;
        degerLbl.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        degerLbl.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        degerLbl.Appearance.Options.UseFont = true;
        degerLbl.Appearance.Options.UseTextOptions = true;
        table.Controls.Add(lbl, 0, row);
        table.Controls.Add(degerLbl, 1, row);
    }
}
