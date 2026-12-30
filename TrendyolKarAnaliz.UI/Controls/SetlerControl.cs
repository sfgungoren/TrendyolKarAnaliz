using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Forms;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Akıllı Set Önerileri, Mevcut Ürün Setleri CRUD ve Tek Kargo Set Kâr Simülatörü ekranı.
/// </summary>
public class SetlerControl : XtraUserControl, IVeriYenilenebilir
{
    private sealed class SetListeModel
    {
        public int Id { get; set; }
        public string SetAdi { get; set; } = string.Empty;
        public string KategoriEtiketi { get; set; } = string.Empty;
        public string Icerik { get; set; } = string.Empty;
        public decimal SatisFiyati { get; set; }
        public bool AktifMi { get; set; }
    }

    private readonly GridControl _gridOneriler;
    private readonly GridView _viewOneriler;
    private readonly LabelControl _lblOneriBosDurum;
    private readonly SimpleButton _btnOneriKaydet;
    private readonly GridControl _gridSetler;
    private readonly GridView _viewSetler;

    // Set Kâr Simülatörü
    private readonly LabelControl _lblSeciliSet = new();
    private readonly SpinEdit _spnSetFiyat = new();
    private readonly CheckEdit _chkZamaninda = new() { Text = "Zamanında Teslim (Barem Avantajı)", Checked = true };
    private readonly PanelControl _pnlSetNetKar = new();
    private readonly LabelControl _lblSetNetKar = new();
    private readonly MemoEdit _memoSetDetay = new();

    private List<SetOneriDto> _oneriler = [];
    private List<UrunSeti> _setler = [];
    private List<SetListeModel> _setListeModelleri = [];

    public SetlerControl()
    {
        Padding = new Padding(4);

        var splitDikey = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            SplitterPosition = 290
        };

        // --- ÜST: AKILLI SET ÖNERİLERİ ---
        var grpOneriler = new GroupControl
        {
            Text = "Akıllı Set (Bundle) Önerileri — Yüksek Kargo Oranlı & Uyumlu Ürünler",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };
        UiYardimcisi.GrupBaslikAyarla(grpOneriler);

        var ustBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false };
        _btnOneriKaydet = new SimpleButton { Text = "Seçili Öneriyi Set Olarak Kaydet", Width = 230, Height = 30 };
        _btnOneriKaydet.Appearance.BackColor = UiYardimcisi.RenkYesil;
        _btnOneriKaydet.Appearance.ForeColor = Color.White;
        _btnOneriKaydet.Appearance.Options.UseBackColor = true;
        _btnOneriKaydet.Appearance.Options.UseForeColor = true;
        _btnOneriKaydet.Click += async (_, _) => await SeciliOneriyiKaydetAsync();

        var btnOneriYenile = new SimpleButton { Text = "Önerileri Yenile", Width = 120, Height = 30 };
        btnOneriYenile.Click += async (_, _) => await VerileriYenileAsync();

        ustBar.Controls.AddRange([_btnOneriKaydet, btnOneriYenile]);

        _gridOneriler = new GridControl { Dock = DockStyle.Fill };
        _viewOneriler = new GridView(_gridOneriler);
        _gridOneriler.MainView = _viewOneriler;
        UiYardimcisi.GridViewTemelAyarla(_viewOneriler, findPanel: false);

        _lblOneriBosDurum = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Visible = false,
            Padding = new Padding(18),
            Appearance =
            {
                BackColor = UiYardimcisi.RenkZeminKoyu,
                ForeColor = UiYardimcisi.RenkMetinIkincil,
                Font = new Font("Segoe UI", 9.8F, FontStyle.Regular),
                TextOptions =
                {
                    HAlignment = DevExpress.Utils.HorzAlignment.Center,
                    VAlignment = DevExpress.Utils.VertAlignment.Center,
                    WordWrap = DevExpress.Utils.WordWrap.Wrap,
                    HotkeyPrefix = DevExpress.Utils.HKeyPrefix.None
                },
                Options = { UseBackColor = true, UseForeColor = true, UseFont = true, UseTextOptions = true }
            }
        };

        grpOneriler.Controls.Add(_lblOneriBosDurum);
        grpOneriler.Controls.Add(_gridOneriler);
        grpOneriler.Controls.Add(ustBar);
        splitDikey.Panel1.Controls.Add(grpOneriler);

        // --- ALT: SOL MEVCUT SETLER | SAĞ SET KÂR SİMÜLATÖRÜ ---
        var splitAlt = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            SplitterPosition = 640
        };

        var grpSetler = new GroupControl
        {
            Text = "Kayıtlı Ürün Setleri",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };

        var setBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false };
        var btnYeniSet = new SimpleButton { Text = "Yeni Set Oluştur", Width = 135, Height = 30 };
        btnYeniSet.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        btnYeniSet.Appearance.ForeColor = Color.White;
        btnYeniSet.Appearance.Options.UseBackColor = true;
        btnYeniSet.Appearance.Options.UseForeColor = true;
        btnYeniSet.Click += async (_, _) => await YeniSetOlusturAsync();

        var btnSetSil = new SimpleButton { Text = "Seti Sil", Width = 95, Height = 30 };
        btnSetSil.Appearance.BackColor = UiYardimcisi.RenkKirmizi;
        btnSetSil.Appearance.ForeColor = Color.White;
        btnSetSil.Appearance.Options.UseBackColor = true;
        btnSetSil.Appearance.Options.UseForeColor = true;
        btnSetSil.Click += async (_, _) => await SeciliSetSilAsync();

        setBar.Controls.AddRange([btnYeniSet, btnSetSil]);

        _gridSetler = new GridControl { Dock = DockStyle.Fill };
        _viewSetler = new GridView(_gridSetler);
        _gridSetler.MainView = _viewSetler;
        UiYardimcisi.GridViewTemelAyarla(_viewSetler, findPanel: true);
        _viewSetler.FocusedRowChanged += async (_, _) => await SeciliSetDegistiAsync();
        _viewSetler.RowStyle += (_, e) =>
        {
            if (_viewSetler.GetRow(e.RowHandle) is SetListeModel m && !m.AktifMi)
            {
                e.Appearance.BackColor = UiYardimcisi.RenkGriZemin;
                e.Appearance.ForeColor = UiYardimcisi.RenkMetinIkincil;
            }
        };

        grpSetler.Controls.Add(_gridSetler);
        grpSetler.Controls.Add(setBar);
        splitAlt.Panel1.Controls.Add(grpSetler);

        // Sağ: Set Kâr Simülatörü
        var grpSim = new GroupControl
        {
            Text = "Tek Kargo Set Kâr Simülatörü",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        _lblSeciliSet.Dock = DockStyle.Top;
        _lblSeciliSet.Text = "Simüle etmek için soldan bir set seçin...";
        _lblSeciliSet.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _lblSeciliSet.Appearance.ForeColor = UiYardimcisi.RenkTrendyolTuruncu;
        _lblSeciliSet.Appearance.Options.UseFont = true;
        _lblSeciliSet.Appearance.Options.UseForeColor = true;

        var simGirdiBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 78,
            ColumnCount = 3,
            RowCount = 2,
            Padding = new Padding(0, 6, 0, 4)
        };
        simGirdiBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125f));
        simGirdiBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        simGirdiBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
        simGirdiBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        simGirdiBar.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));

        _chkZamaninda.Dock = DockStyle.Fill;
        _chkZamaninda.Properties.AutoWidth = false;
        _chkZamaninda.Properties.Appearance.TextOptions.HotkeyPrefix = DevExpress.Utils.HKeyPrefix.None;
        _chkZamaninda.Properties.Appearance.Options.UseTextOptions = true;

        _spnSetFiyat.Dock = DockStyle.Fill;
        _spnSetFiyat.Properties.MinValue = 1m;
        _spnSetFiyat.Properties.MaxValue = 1_000_000m;
        _spnSetFiyat.Properties.EditMask = "n2";
        _spnSetFiyat.Properties.MaskSettings.UseMaskAsDisplayFormat = true;

        var btnHesapla = new SimpleButton { Text = "Hesapla", Dock = DockStyle.Fill };
        btnHesapla.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnHesapla.Appearance.ForeColor = Color.White;
        btnHesapla.Appearance.Options.UseBackColor = true;
        btnHesapla.Appearance.Options.UseForeColor = true;
        btnHesapla.Click += async (_, _) => await SetSimuleEtAsync();

        simGirdiBar.Controls.Add(new LabelControl { Text = "Set Satış Fiyatı (₺):" }, 0, 0);
        simGirdiBar.Controls.Add(_spnSetFiyat, 1, 0);
        simGirdiBar.Controls.Add(btnHesapla, 2, 0);
        simGirdiBar.Controls.Add(_chkZamaninda, 0, 1);
        simGirdiBar.SetColumnSpan(_chkZamaninda, 3);

        _pnlSetNetKar.Dock = DockStyle.Top;
        _pnlSetNetKar.Height = 46;
        _pnlSetNetKar.Appearance.BackColor = UiYardimcisi.RenkKartZemin;
        _pnlSetNetKar.Appearance.Options.UseBackColor = true;
        _lblSetNetKar.Dock = DockStyle.Fill;
        _lblSetNetKar.AutoSizeMode = LabelAutoSizeMode.None;
        _lblSetNetKar.Appearance.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        _lblSetNetKar.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        _lblSetNetKar.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _lblSetNetKar.Appearance.Options.UseFont = true;
        _lblSetNetKar.Appearance.Options.UseTextOptions = true;
        _lblSetNetKar.Text = "SET NET KÂR: —";
        _pnlSetNetKar.Controls.Add(_lblSetNetKar);

        _memoSetDetay.Dock = DockStyle.Fill;
        _memoSetDetay.Properties.ReadOnly = true;
        _memoSetDetay.Properties.ScrollBars = ScrollBars.Vertical;
        _memoSetDetay.Font = new Font("Consolas", 9F);

        grpSim.Controls.Add(_memoSetDetay);
        grpSim.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        grpSim.Controls.Add(_pnlSetNetKar);
        grpSim.Controls.Add(simGirdiBar);
        grpSim.Controls.Add(_lblSeciliSet);

        splitAlt.Panel2.Controls.Add(grpSim);
        splitDikey.Panel2.Controls.Add(splitAlt);
        Controls.Add(splitDikey);
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var tumUrunler = await kapsam.UrunServisi.TumunuGetirAsync();
        var aktifUrunSayisi = tumUrunler.Count(u => u.AktifMi);
        var stokluAktifSayisi = tumUrunler.Count(u => u.AktifMi && u.StokAdedi > 0);
        _oneriler = await kapsam.SetServisi.SetOnerileriGetirAsync(0.25m);
        _setler = await kapsam.SetServisi.TumSetleriGetirAsync();

        _gridOneriler.DataSource = _oneriler;
        _viewOneriler.PopulateColumns();
        if (_viewOneriler.Columns[nameof(SetOneriDto.Imza)] is { } c1) c1.Visible = false;
        if (_viewOneriler.Columns[nameof(SetOneriDto.TetikleyiciUrunId)] is { } c2) c2.Visible = false;
        if (_viewOneriler.Columns[nameof(SetOneriDto.OnerilenUrunIdleri)] is { } c3) c3.Visible = false;
        if (_viewOneriler.Columns[nameof(SetOneriDto.PartnerUrunAdlari)] is { } c4) c4.Visible = false;
        if (_viewOneriler.Columns[nameof(SetOneriDto.OnerilenSetAdi)] is { } c5) c5.Caption = "Önerilen Set Adı";
        if (_viewOneriler.Columns[nameof(SetOneriDto.TetikleyiciUrunAdi)] is { } c6) c6.Caption = "Tetikleyici Ürün";
        UiYardimcisi.YuzdeSutunuFormatla(_viewOneriler, nameof(SetOneriDto.TetikleyiciKargoOraniYuzde), "Kargo Oranı");
        if (_viewOneriler.Columns[nameof(SetOneriDto.Kaynak)] is { } c7) c7.Caption = "Kaynak";
        if (_viewOneriler.Columns[nameof(SetOneriDto.Neden)] is { } c8) c8.Caption = "Öneri Nedeni";
        UiYardimcisi.ParaSutunuFormatla(_viewOneriler, nameof(SetOneriDto.OnerilenSetSatisFiyati), "Önerilen Fiyat (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewOneriler, nameof(SetOneriDto.TahminiKargoTasarrufu), "Kargo Tasarrufu (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewOneriler, nameof(SetOneriDto.TahminiSetNetKari), "Tahmini Net Kâr (₺)");
        UiYardimcisi.SutunlariSigdir(_viewOneriler);

        if (_oneriler.Count == 0)
        {
            _btnOneriKaydet.Enabled = false;
            _gridOneriler.Visible = false;
            _lblOneriBosDurum.Text = stokluAktifSayisi < 2
                ? $"Akıllı set önerisi için en az 2 stoklu (Stok > 0) aktif ürün gerekli; mevcut stoklu ürün sayısı: {stokluAktifSayisi} (toplam aktif ürün: {aktifUrunSayisi}).{Environment.NewLine}{Environment.NewLine}" +
                  "İpucu: Ürünler ekranından stokları güncelleyebilir veya Trendyol API ekranındaki 'Mevcut Ürünlerime Sipariş & Set Verisi Üret' düğmesini kullanabilirsiniz."
                : $"Mevcut {stokluAktifSayisi} stoklu aktif ürün için otomatik set önerisi bulunamadı.{Environment.NewLine}{Environment.NewLine}" +
                  "İpucu: 'Yeni Set Oluştur' ile manuel set tanımlayabilir veya Trendyol API ekranındaki 'Mevcut Ürünlerime Sipariş & Set Verisi Üret' düğmesini kullanabilirsiniz.";
            _lblOneriBosDurum.Visible = true;
            _lblOneriBosDurum.BringToFront();
        }
        else
        {
            _lblOneriBosDurum.Visible = false;
            _gridOneriler.Visible = true;
            _btnOneriKaydet.Enabled = true;
        }

        _setListeModelleri = _setler.Select(s => new SetListeModel
        {
            Id = s.Id,
            SetAdi = s.SetAdi,
            KategoriEtiketi = s.KategoriEtiketi ?? "-",
            Icerik = string.Join(" + ", s.SetUrunleri.Select(su => $"{su.Urun?.TrendyolSku ?? $"#{su.UrunId}"} x{su.Adet}")),
            SatisFiyati = s.SatisFiyati,
            AktifMi = s.AktifMi
        }).ToList();

        _gridSetler.DataSource = _setListeModelleri;
        _viewSetler.PopulateColumns();
        if (_viewSetler.Columns[nameof(SetListeModel.Id)] is { } sid) sid.Visible = false;
        if (_viewSetler.Columns[nameof(SetListeModel.SetAdi)] is { } s1) s1.Caption = "Set Adı";
        if (_viewSetler.Columns[nameof(SetListeModel.KategoriEtiketi)] is { } s2) s2.Caption = "Etiket";
        if (_viewSetler.Columns[nameof(SetListeModel.Icerik)] is { } s3) s3.Caption = "Set İçeriği";
        UiYardimcisi.ParaSutunuFormatla(_viewSetler, nameof(SetListeModel.SatisFiyati), "Satış Fiyatı (₺)");
        if (_viewSetler.Columns[nameof(SetListeModel.AktifMi)] is { } s4) s4.Caption = "Aktif";
        UiYardimcisi.SutunlariSigdir(_viewSetler);

        // Kayıtlı set varsa ilk satır otomatik seçili gelsin ve sağdaki simülatör anında dolsun
        if (_setListeModelleri.Count > 0)
        {
            _viewSetler.FocusedRowHandle = 0;
            _viewSetler.SelectRow(0);
        }

        await SeciliSetDegistiAsync();
    }

    private async Task SeciliOneriyiKaydetAsync()
    {
        if (_viewOneriler.GetFocusedRow() is not SetOneriDto oneri)
        {
            UiYardimcisi.UyariGoster("Lütfen kaydetmek için yukarıdaki tablodan bir set önerisi seçin.");
            return;
        }

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var tetikUrun = await kapsam.UrunServisi.IdIleGetirAsync(oneri.TetikleyiciUrunId);
            var tarifeler = await kapsam.AyarlarServisi.KomisyonTarifeleriniGetirAsync();

            var uygunTarife = tarifeler.FirstOrDefault(t =>
                tetikUrun is not null &&
                string.Equals(t.Kategori, tetikUrun.Kategori, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(t.AltKategori, tetikUrun.AltKategori, StringComparison.OrdinalIgnoreCase))
                ?? tarifeler.FirstOrDefault(t =>
                    tetikUrun is not null &&
                    string.Equals(t.Kategori, tetikUrun.Kategori, StringComparison.OrdinalIgnoreCase))
                ?? tarifeler.First();

            var yeniSet = new UrunSeti
            {
                SetAdi = oneri.OnerilenSetAdi,
                KategoriEtiketi = oneri.Kaynak,
                KomisyonTarifesiId = uygunTarife.Id,
                SatisFiyati = oneri.OnerilenSetSatisFiyati
            };

            await kapsam.SetServisi.SetOlusturAsync(
                yeniSet,
                oneri.OnerilenUrunIdleri.Select(id => (id, 1)));

            UiYardimcisi.BilgiGoster($"'{oneri.OnerilenSetAdi}' başarıyla set olarak kaydedildi.");
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Öneri set olarak kaydedilemedi:\n{ex.Message}");
        }
    }

    private async Task YeniSetOlusturAsync()
    {
        using var form = new SetOlusturForm();
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            await VerileriYenileAsync();
        }
    }

    private async Task SeciliSetSilAsync()
    {
        if (_viewSetler.GetFocusedRow() is not SetListeModel secili)
        {
            UiYardimcisi.UyariGoster("Lütfen silmek için bir set seçin.");
            return;
        }

        if (!UiYardimcisi.OnayAl($"'{secili.SetAdi}' setini silmek istediğinize emin misiniz?"))
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            await kapsam.SetServisi.SetSilAsync(secili.Id);
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Set silinemedi:\n{ex.Message}");
        }
    }

    private SetListeModel? SeciliSetModeliGetir() =>
        (_viewSetler.GetFocusedRow() as SetListeModel) ?? _setListeModelleri.FirstOrDefault();

    private async Task SeciliSetDegistiAsync()
    {
        var secili = SeciliSetModeliGetir();
        if (secili is null)
        {
            _lblSeciliSet.Text = "Simüle etmek için soldan bir set seçin...";
            _lblSetNetKar.Text = "SET NET KÂR: —";
            _memoSetDetay.Text = string.Empty;
            return;
        }

        _lblSeciliSet.Text = secili.SetAdi + (secili.AktifMi ? "" : "  [PASİF - STOK TÜKENDİ]");
        _spnSetFiyat.Value = secili.SatisFiyati;
        await SetSimuleEtAsync();
    }

    private async Task SetSimuleEtAsync()
    {
        var secili = SeciliSetModeliGetir();
        if (secili is null)
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var sonuc = await kapsam.SetServisi.SetKariHesaplaAsync(
                secili.Id,
                ozelSatisFiyati: _spnSetFiyat.Value,
                zamanindaTeslimMi: _chkZamaninda.Checked);

            var pozitif = sonuc.NetKar >= 0;
            _pnlSetNetKar.Appearance.BackColor = pozitif
                ? UiYardimcisi.RenkYesilZemin
                : UiYardimcisi.RenkKirmiziZemin;
            _lblSetNetKar.Appearance.ForeColor = pozitif ? UiYardimcisi.RenkYesilMetin : UiYardimcisi.RenkKirmiziMetin;
            _lblSetNetKar.Appearance.Options.UseForeColor = true;
            _lblSetNetKar.Text = $"SET NET KÂR: {sonuc.NetKar:N2} ₺ (Marj: %{sonuc.NetKarMarjiYuzde:N2})";

            var sb = new StringBuilder();
            sb.AppendLine($"Toplam Satış Fiyatı : {sonuc.ToplamSatisFiyati,10:N2} ₺");
            sb.AppendLine($"Toplam Ürün Maliyeti: -{sonuc.ToplamMaliyetFiyati,9:N2} ₺");
            sb.AppendLine($"Komisyon (%{sonuc.KullanilanKomisyonOrani:N2})   : -{sonuc.ToplamKomisyonTutari,9:N2} ₺");
            sb.AppendLine($"Set Kargo ({sonuc.KargoYontemi,-11}): -{sonuc.ToplamKargoTutari,9:N2} ₺  ({sonuc.ToplamDesi:N1} desi)");
            sb.AppendLine($"  Tekil Kargo Toplamı:  {sonuc.TekilSatisToplamKargo,9:N2} ₺");
            sb.AppendLine($"  TEK KARGO TASARRUFU: +{sonuc.KargoTasarrufu,9:N2} ₺");
            sb.AppendLine($"Platform Bedeli     : -{sonuc.PlatformUcreti,9:N2} ₺");
            sb.AppendLine($"Stopaj (%1)         : -{sonuc.StopajTutari,9:N2} ₺");
            sb.AppendLine($"KDV Mahsuplaşma     : -{sonuc.KdvMahsuplasma,9:N2} ₺");
            sb.AppendLine($"İade Riski          : -{sonuc.IadeRiski,9:N2} ₺");
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("SET KALEMLERİ:");
            foreach (var k in sonuc.Kalemler)
            {
                sb.AppendLine($"  • {k.UrunBaslik} (x{k.Adet}) — Birim Maliyet: {k.BirimMaliyet:N2} ₺");
            }
            if (sonuc.Uyarilar.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("UYARILAR:");
                foreach (var u in sonuc.Uyarilar)
                    sb.AppendLine($"  ! {u}");
            }

            _memoSetDetay.Text = sb.ToString();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Set simülasyonu hesaplanamadı:\n{ex.Message}");
        }
    }
}
