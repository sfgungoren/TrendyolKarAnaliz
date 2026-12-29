using System.Text;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// 5 çok biçimli kampanya tipi simülasyonu, çifte indirim çakışma uyarısı ve kampanya kayıt yönetimi ekranı.
/// </summary>
public class KampanyalarControl : XtraUserControl, IVeriYenilenebilir
{
    private sealed class KampanyaTipSecenegi(KampanyaTipi tip, string ad)
    {
        public KampanyaTipi Tip { get; } = tip;
        public string Ad { get; } = ad;
        public override string ToString() => Ad;
    }

    private sealed class KampanyaListeModel
    {
        public int Id { get; set; }
        public string KampanyaAdi { get; set; } = string.Empty;
        public string Tip { get; set; } = string.Empty;
        public string Hedef { get; set; } = string.Empty;
        public DateTime BaslangicTarihi { get; set; }
        public DateTime BitisTarihi { get; set; }
        public decimal IndirimOrani { get; set; }
        public decimal SimuleNetKar { get; set; }
        public string Notlar { get; set; } = string.Empty;
    }

    // Form girişleri
    private readonly TextEdit _txtKampanyaAdi = new() { Dock = DockStyle.Fill };
    private readonly ComboBoxEdit _cmbTip = new() { Dock = DockStyle.Fill };
    private readonly DateEdit _dtBaslangic = new() { Dock = DockStyle.Fill };
    private readonly DateEdit _dtBitis = new() { Dock = DockStyle.Fill };
    private readonly LookUpEdit _lkpUrun = new() { Dock = DockStyle.Fill };
    private readonly LookUpEdit _lkpSet = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnIndirim = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnTrendyolKatki = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnKampanyaKomisyon = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnKuponSaticiPayi = new() { Dock = DockStyle.Fill };
    private readonly CheckEdit _chkZamaninda = new() { Text = "Zamanında Teslim", Checked = true };
    private readonly TextEdit _txtNotlar = new() { Dock = DockStyle.Fill };

    // Simülasyon sonuç paneli
    private readonly PanelControl _pnlUyariBandi = new();
    private readonly LabelControl _lblUyariBandi = new();
    private readonly PanelControl _pnlSonucNetKar = new();
    private readonly LabelControl _lblSonucNetKar = new();
    private readonly MemoEdit _memoSimulasyon = new();

    // Kayıtlı kampanyalar
    private readonly GridControl _gridKampanyalar;
    private readonly GridView _viewKampanyalar;

    private KampanyaSimulasyonSonucDto? _sonSimulasyon;

    public KampanyalarControl()
    {
        Padding = new Padding(4);

        var splitDikey = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = false,
            SplitterPosition = 395
        };

        // --- ÜST: SOL FORM | SAĞ SİMÜLASYON SONUCU ---
        var splitUst = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            SplitterPosition = 580
        };

        var grpForm = new GroupControl
        {
            Text = "Kampanya Parametreleri (Polymorphic KampanyaBase Motoru)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        var scrollForm = new XtraScrollableControl { Dock = DockStyle.Fill };
        var formTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(4)
        };
        formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205f));
        formTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        _cmbTip.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbTip.Properties.Items.AddRange([
            new KampanyaTipSecenegi(KampanyaTipi.OrtakFinansman, "Ortak Finansman (Trendyol Katkılı)"),
            new KampanyaTipSecenegi(KampanyaTipi.KomisyonIndirimli, "Komisyon İndirimli Kampanya"),
            new KampanyaTipSecenegi(KampanyaTipi.Kupon, "Kupon Kampanyası"),
            new KampanyaTipSecenegi(KampanyaTipi.FlasIndirim, "Flaş İndirim (Loss-Leader)"),
            new KampanyaTipSecenegi(KampanyaTipi.SepetBuyutme, "Sepet Büyütme (Set Bazlı)")
        ]);
        _cmbTip.SelectedIndex = 0;
        _cmbTip.SelectedIndexChanged += (_, _) => KampanyaTipAlanlariniGuncelle();

        _dtBaslangic.DateTime = DateTime.Today;
        _dtBitis.DateTime = DateTime.Today.AddDays(7);

        SpinHazirla(_spnIndirim, 0m, 95m, 15m);
        SpinHazirla(_spnTrendyolKatki, 0m, 100m, 50m);
        SpinHazirla(_spnKampanyaKomisyon, 0m, 100m, 12m);
        SpinHazirla(_spnKuponSaticiPayi, 0m, 100m, 100m);

        _txtKampanyaAdi.Text = "Sezon Ortası Fırsat Kampanyası";

        SatirEkle(formTable, 0, "Kampanya Adı *:", _txtKampanyaAdi);
        SatirEkle(formTable, 1, "Kampanya Tipi *:", _cmbTip);
        SatirEkle(formTable, 2, "Başlangıç Tarihi:", _dtBaslangic);
        SatirEkle(formTable, 3, "Bitiş Tarihi:", _dtBitis);
        SatirEkle(formTable, 4, "Hedef Ürün:", _lkpUrun);
        SatirEkle(formTable, 5, "Hedef Ürün Seti:", _lkpSet);
        SatirEkle(formTable, 6, "İndirim Oranı (%):", _spnIndirim);
        SatirEkle(formTable, 7, "Trendyol Katkı Oranı (%):", _spnTrendyolKatki);
        SatirEkle(formTable, 8, "Kampanya Komisyonu (%):", _spnKampanyaKomisyon);
        SatirEkle(formTable, 9, "Kupon Satıcı Payı (%):", _spnKuponSaticiPayi);
        SatirEkle(formTable, 10, "Notlar:", _txtNotlar);

        formTable.Controls.Add(_chkZamaninda, 1, 11);

        var butonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            Padding = new Padding(4, 6, 4, 4),
            WrapContents = false
        };

        var btnSimule = new SimpleButton { Text = "Simüle Et", Width = 135, Height = 32 };
        btnSimule.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        btnSimule.Appearance.ForeColor = Color.White;
        btnSimule.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnSimule.Appearance.Options.UseBackColor = true;
        btnSimule.Appearance.Options.UseForeColor = true;
        btnSimule.Appearance.Options.UseFont = true;
        btnSimule.Click += async (_, _) => await SimuleEtAsync();

        var btnKaydet = new SimpleButton { Text = "Kampanyayı Kaydet", Width = 155, Height = 32 };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Click += async (_, _) => await KampanyaKaydetAsync();

        butonBar.Controls.AddRange([btnSimule, btnKaydet]);

        scrollForm.Controls.Add(formTable);
        grpForm.Controls.Add(scrollForm);
        grpForm.Controls.Add(butonBar);
        splitUst.Panel1.Controls.Add(grpForm);

        // Sağ: Simülasyon Sonuç & Uyarı Bandı
        var grpSonuc = new GroupControl
        {
            Text = "Simülasyon Sonucu & Çifte İndirim Uyarıları",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        UiYardimcisi.GrupBaslikAyarla(grpSonuc);

        _pnlUyariBandi.Dock = DockStyle.Top;
        _pnlUyariBandi.AutoSize = true;
        _pnlUyariBandi.MinimumSize = new Size(0, 38);
        _pnlUyariBandi.Visible = false;
        _pnlUyariBandi.Padding = new Padding(10, 6, 10, 6);
        _pnlUyariBandi.BorderStyle = BorderStyles.Simple;
        _pnlUyariBandi.Appearance.BackColor = UiYardimcisi.RenkKirmiziZemin;
        _pnlUyariBandi.Appearance.Options.UseBackColor = true;

        _lblUyariBandi.Dock = DockStyle.Fill;
        _lblUyariBandi.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _lblUyariBandi.Appearance.ForeColor = UiYardimcisi.RenkKirmiziMetin;
        _lblUyariBandi.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _lblUyariBandi.Appearance.Options.UseForeColor = true;
        _lblUyariBandi.Appearance.Options.UseFont = true;
        _pnlUyariBandi.Controls.Add(_lblUyariBandi);

        _pnlSonucNetKar.Dock = DockStyle.Top;
        _pnlSonucNetKar.Height = 48;
        _pnlSonucNetKar.BorderStyle = BorderStyles.Simple;
        _pnlSonucNetKar.Appearance.BackColor = UiYardimcisi.RenkKartZemin;
        _pnlSonucNetKar.Appearance.Options.UseBackColor = true;

        _lblSonucNetKar.Dock = DockStyle.Fill;
        _lblSonucNetKar.AutoSizeMode = LabelAutoSizeMode.None;
        _lblSonucNetKar.Appearance.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _lblSonucNetKar.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        _lblSonucNetKar.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _lblSonucNetKar.Appearance.Options.UseFont = true;
        _lblSonucNetKar.Appearance.Options.UseTextOptions = true;
        _lblSonucNetKar.Text = "SİMÜLASYON BEKLENİYOR";
        _pnlSonucNetKar.Controls.Add(_lblSonucNetKar);

        _memoSimulasyon.Dock = DockStyle.Fill;
        _memoSimulasyon.Properties.ReadOnly = true;
        _memoSimulasyon.Properties.ScrollBars = ScrollBars.Vertical;
        _memoSimulasyon.Font = new Font("Consolas", 9.2F);
        _memoSimulasyon.Properties.NullValuePrompt = "Sol panelden kampanya bilgilerini girip 'Simüle Et' butonuna tıklayın.";

        grpSonuc.Controls.Add(_memoSimulasyon);
        grpSonuc.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        grpSonuc.Controls.Add(_pnlSonucNetKar);
        grpSonuc.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        grpSonuc.Controls.Add(_pnlUyariBandi);
        splitUst.Panel2.Controls.Add(grpSonuc);

        // --- ALT: KAYITLI KAMPANYALAR GRİD ---
        var grpListe = new GroupControl
        {
            Text = "Kayıtlı Kampanyalar",
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };

        var altBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false };
        var btnSil = new SimpleButton { Text = "Seçili Kampanyayı Sil", Width = 155, Height = 28 };
        btnSil.Appearance.BackColor = UiYardimcisi.RenkKirmizi;
        btnSil.Appearance.ForeColor = Color.White;
        btnSil.Appearance.Options.UseBackColor = true;
        btnSil.Appearance.Options.UseForeColor = true;
        btnSil.Click += async (_, _) => await SeciliKampanyaSilAsync();
        altBar.Controls.Add(btnSil);

        _gridKampanyalar = new GridControl { Dock = DockStyle.Fill };
        _viewKampanyalar = new GridView(_gridKampanyalar);
        _gridKampanyalar.MainView = _viewKampanyalar;
        UiYardimcisi.GridViewTemelAyarla(_viewKampanyalar, findPanel: true);
        _viewKampanyalar.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(KampanyaListeModel.SimuleNetKar) && e.CellValue is decimal kar)
            {
                e.Appearance.ForeColor = kar >= 0 ? UiYardimcisi.RenkYesil : UiYardimcisi.RenkKirmizi;
                e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
            }
        };

        grpListe.Controls.Add(_gridKampanyalar);
        grpListe.Controls.Add(altBar);

        splitDikey.Panel1.Controls.Add(splitUst);
        splitDikey.Panel2.Controls.Add(grpListe);
        Controls.Add(splitDikey);

        KampanyaTipAlanlariniGuncelle();
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var urunler = await kapsam.UrunServisi.TumunuGetirAsync();
        var setler = await kapsam.SetServisi.TumSetleriGetirAsync();
        var kampanyalar = await kapsam.KampanyaServisi.TumunuGetirAsync();

        var oncekiUrunId = _lkpUrun.EditValue;
        _lkpUrun.Properties.DataSource = urunler;
        _lkpUrun.Properties.ValueMember = nameof(Urun.Id);
        _lkpUrun.Properties.DisplayMember = nameof(Urun.Baslik);
        _lkpUrun.Properties.NullText = "Ürün seçin...";
        _lkpUrun.Properties.Columns.Clear();
        _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.TrendyolSku), "SKU", 85));
        _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.Baslik), "Ürün", 220));
        _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.SatisFiyati), "Satış ₺", 70));
        if (oncekiUrunId is int uid && urunler.Any(u => u.Id == uid))
            _lkpUrun.EditValue = uid;
        else if (urunler.Count > 0)
            _lkpUrun.EditValue = urunler[0].Id;

        var oncekiSetId = _lkpSet.EditValue;
        _lkpSet.Properties.DataSource = setler;
        _lkpSet.Properties.ValueMember = nameof(UrunSeti.Id);
        _lkpSet.Properties.DisplayMember = nameof(UrunSeti.SetAdi);
        _lkpSet.Properties.NullText = "Set seçin (Sepet Büyütme için)...";
        _lkpSet.Properties.Columns.Clear();
        _lkpSet.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSeti.SetAdi), "Set Adı", 240));
        _lkpSet.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSeti.SatisFiyati), "Satış ₺", 80));
        if (oncekiSetId is int sid && setler.Any(s => s.Id == sid))
            _lkpSet.EditValue = sid;
        else if (setler.Count > 0)
            _lkpSet.EditValue = setler[0].Id;

        var liste = kampanyalar.Select(k => new KampanyaListeModel
        {
            Id = k.Id,
            KampanyaAdi = k.KampanyaAdi,
            Tip = k.KampanyaTipi.ToString(),
            Hedef = k.Urun is not null
                ? $"[Ürün] {k.Urun.TrendyolSku} - {k.Urun.Baslik}"
                : (k.UrunSeti is not null ? $"[Set] {k.UrunSeti.SetAdi}" : "-"),
            BaslangicTarihi = k.BaslangicTarihi,
            BitisTarihi = k.BitisTarihi,
            IndirimOrani = k.IndirimOrani,
            SimuleNetKar = k.SimuleNetKar,
            Notlar = k.Notlar ?? string.Empty
        }).ToList();

        _gridKampanyalar.DataSource = liste;
        _viewKampanyalar.PopulateColumns();
        if (_viewKampanyalar.Columns[nameof(KampanyaListeModel.Id)] is { } idCol) idCol.Visible = false;
        if (_viewKampanyalar.Columns[nameof(KampanyaListeModel.KampanyaAdi)] is { } c1) c1.Caption = "Kampanya Adı";
        if (_viewKampanyalar.Columns[nameof(KampanyaListeModel.Tip)] is { } c2) c2.Caption = "Tip";
        if (_viewKampanyalar.Columns[nameof(KampanyaListeModel.Hedef)] is { } c3) c3.Caption = "Hedef Ürün / Set";
        UiYardimcisi.TarihSutunuFormatla(_viewKampanyalar, nameof(KampanyaListeModel.BaslangicTarihi), "Başlangıç");
        UiYardimcisi.TarihSutunuFormatla(_viewKampanyalar, nameof(KampanyaListeModel.BitisTarihi), "Bitiş");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKampanyalar, nameof(KampanyaListeModel.IndirimOrani), "İndirim");
        UiYardimcisi.ParaSutunuFormatla(_viewKampanyalar, nameof(KampanyaListeModel.SimuleNetKar), "Simüle Net Kâr (₺)");
        if (_viewKampanyalar.Columns[nameof(KampanyaListeModel.Notlar)] is { } c4) c4.Caption = "Notlar";
        UiYardimcisi.SutunlariSigdir(_viewKampanyalar);
    }

    private KampanyaTipi SeciliTipGetir() =>
        (_cmbTip.SelectedItem as KampanyaTipSecenegi)?.Tip ?? KampanyaTipi.OrtakFinansman;

    private void KampanyaTipAlanlariniGuncelle()
    {
        var tip = SeciliTipGetir();
        var setBazli = tip == KampanyaTipi.SepetBuyutme;

        _lkpUrun.Enabled = !setBazli;
        _lkpSet.Enabled = setBazli;
        _spnTrendyolKatki.Enabled = tip == KampanyaTipi.OrtakFinansman;
        _spnKampanyaKomisyon.Enabled = tip == KampanyaTipi.KomisyonIndirimli;
        _spnKuponSaticiPayi.Enabled = tip == KampanyaTipi.Kupon;
    }

    private KampanyaKaydi FormdanKayitOlustur()
    {
        var tip = SeciliTipGetir();
        var setBazli = tip == KampanyaTipi.SepetBuyutme;

        return new KampanyaKaydi
        {
            KampanyaAdi = _txtKampanyaAdi.Text,
            KampanyaTipi = tip,
            BaslangicTarihi = _dtBaslangic.DateTime.Date,
            BitisTarihi = _dtBitis.DateTime.Date,
            IndirimOrani = _spnIndirim.Value,
            TrendyolKatkiOrani = tip == KampanyaTipi.OrtakFinansman ? _spnTrendyolKatki.Value : null,
            KampanyaKomisyonOrani = tip == KampanyaTipi.KomisyonIndirimli ? _spnKampanyaKomisyon.Value : null,
            KuponSaticiPayiOrani = tip == KampanyaTipi.Kupon ? _spnKuponSaticiPayi.Value : null,
            UrunId = !setBazli && _lkpUrun.EditValue is int uid ? uid : null,
            UrunSetiId = setBazli && _lkpSet.EditValue is int sid ? sid : null,
            Notlar = string.IsNullOrWhiteSpace(_txtNotlar.Text) ? null : _txtNotlar.Text.Trim()
        };
    }

    private async Task SimuleEtAsync()
    {
        try
        {
            var kayit = FormdanKayitOlustur();
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var sonuc = await kapsam.KampanyaServisi.SimuleEtAsync(
                kayit,
                zamanindaTeslimMi: _chkZamaninda.Checked);

            _sonSimulasyon = sonuc;
            SimulasyonSonucunuGoster(sonuc);
        }
        catch (Exception ex)
        {
            UiYardimcisi.UyariGoster($"Simülasyon yapılamadı:\n{ex.Message}", "Simülasyon Uyarısı");
        }
    }

    private void SimulasyonSonucunuGoster(KampanyaSimulasyonSonucDto s)
    {
        var kritikUyarilar = s.Uyarilar
            .Where(u => u.Contains("Çifte İndirim", StringComparison.OrdinalIgnoreCase) ||
                        u.Contains("Bilinçli Zarar", StringComparison.OrdinalIgnoreCase) ||
                        u.Contains("zarar", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (kritikUyarilar.Count > 0 || s.BilincliZararMi)
        {
            _pnlUyariBandi.Visible = true;
            _lblUyariBandi.Text = string.Join("\n", kritikUyarilar.Count > 0
                ? kritikUyarilar.Select(u => $"⚠ {u}")
                : ["⚠ Flaş İndirim (Bilinçli Zarar / Loss-Leader Modu)"]);
        }
        else
        {
            _pnlUyariBandi.Visible = false;
        }

        var pozitif = s.NetKar >= 0;
        _pnlSonucNetKar.Appearance.BackColor = pozitif
            ? UiYardimcisi.RenkYesilZemin
            : UiYardimcisi.RenkKirmiziZemin;
        _lblSonucNetKar.Appearance.ForeColor = pozitif ? UiYardimcisi.RenkYesilMetin : UiYardimcisi.RenkKirmiziMetin;
        _lblSonucNetKar.Appearance.Options.UseForeColor = true;
        _lblSonucNetKar.Text = $"SİMÜLE NET KÂR: {s.NetKar:N2} ₺  (Marj: %{s.NetKarMarjiYuzde:N2})";

        var sb = new StringBuilder();
        sb.AppendLine($"Kampanya Tipi        : {s.KampanyaTipi}");
        sb.AppendLine($"Orijinal Satış Fiyatı: {s.OrijinalSatisFiyati,10:N2} ₺");
        sb.AppendLine($"Simüle Satış Fiyatı  : {s.SimuleSatisFiyati,10:N2} ₺  (İndirim: %{s.IndirimOrani:N1})");
        if (s.TrendyolDestekTutari > 0)
            sb.AppendLine($"Trendyol Katkı Payı  : +{s.TrendyolDestekTutari,9:N2} ₺");
        if (s.KuponSaticiMaliyeti > 0)
            sb.AppendLine($"Kupon Satıcı Payı    : -{s.KuponSaticiMaliyeti,9:N2} ₺");
        sb.AppendLine("-------------------------------------------");

        if (s.KarKirilimi is { } k)
        {
            sb.AppendLine($"Ürün Maliyeti        : -{k.MaliyetFiyati,9:N2} ₺");
            sb.AppendLine($"Komisyon (%{k.KullanilanKomisyonOrani:N2})      : -{k.KomisyonTutari,9:N2} ₺");
            sb.AppendLine($"Kargo ({k.KargoYontemi,-11})   : -{k.KargoToplam,9:N2} ₺");
            sb.AppendLine($"Platform + Stopaj    : -{k.PlatformUcreti + k.StopajTutari,9:N2} ₺");
            sb.AppendLine($"KDV Mahs. + İade     : -{k.KdvMahsuplasma + k.IadeRiski,9:N2} ₺");
        }
        else if (s.SetKarKirilimi is { } sk)
        {
            sb.AppendLine($"Set Adı              : {sk.SetAdi}");
            sb.AppendLine($"Toplam Maliyet       : -{sk.ToplamMaliyetFiyati,9:N2} ₺");
            sb.AppendLine($"Komisyon (%{sk.KullanilanKomisyonOrani:N2})      : -{sk.ToplamKomisyonTutari,9:N2} ₺");
            sb.AppendLine($"Set Kargo ({sk.KargoYontemi,-11}): -{sk.ToplamKargoTutari,9:N2} ₺ (Tasarruf: +{sk.KargoTasarrufu:N2} ₺)");
        }

        if (s.Uyarilar.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("NOTLAR & UYARILAR:");
            foreach (var u in s.Uyarilar)
                sb.AppendLine($"  • {u}");
        }

        _memoSimulasyon.Text = sb.ToString();
    }

    private async Task KampanyaKaydetAsync()
    {
        try
        {
            var kayit = FormdanKayitOlustur();
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();

            // Önce çakışma kontrolü yapıp kullanıcıya sor
            var cakismalar = await kapsam.KampanyaServisi.CifteIndirimCakismasiKontrolEtAsync(
                kayit.BaslangicTarihi,
                kayit.BitisTarihi,
                kayit.UrunId,
                kayit.UrunSetiId);

            if (cakismalar.Count > 0)
            {
                var devam = UiYardimcisi.OnayAl(
                    string.Join("\n", cakismalar) + "\n\nYine de kampanyayı kaydetmek istiyor musunuz?",
                    "Çifte İndirim Çakışması Tespit Edildi");
                if (!devam) return;
            }

            if (_sonSimulasyon is not null)
                kayit.SimuleNetKar = _sonSimulasyon.NetKar;

            await kapsam.KampanyaServisi.EkleAsync(kayit, otomatikSimuleEt: true);
            UiYardimcisi.BilgiGoster($"'{kayit.KampanyaAdi}' kampanyası kaydedildi (Simüle Net Kâr: {kayit.SimuleNetKar:N2} ₺).");
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Kampanya kaydedilemedi:\n{ex.Message}");
        }
    }

    private async Task SeciliKampanyaSilAsync()
    {
        if (_viewKampanyalar.GetFocusedRow() is not KampanyaListeModel secili)
        {
            UiYardimcisi.UyariGoster("Lütfen silmek için bir kampanya seçin.");
            return;
        }

        if (!UiYardimcisi.OnayAl($"'{secili.KampanyaAdi}' kampanyasını silmek istediğinize emin misiniz?"))
            return;

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            await kapsam.KampanyaServisi.SilAsync(secili.Id);
            await VerileriYenileAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Kampanya silinemedi:\n{ex.Message}");
        }
    }

    private static void SpinHazirla(SpinEdit spn, decimal min, decimal max, decimal varsayilan)
    {
        spn.Properties.MinValue = min;
        spn.Properties.MaxValue = max;
        spn.Properties.EditMask = "n2";
        spn.Properties.MaskSettings.UseMaskAsDisplayFormat = true;
        spn.Value = varsayilan;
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
