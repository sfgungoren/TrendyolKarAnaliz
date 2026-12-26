using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Forms;

/// <summary>
/// Yeni ürün ekleme ve mevcut ürünü düzenleme modal formu (DevExpress XtraForm + LayoutControl).
/// </summary>
public class UrunDuzenleForm : XtraForm
{
    private readonly TextEdit _txtSku = new();
    private readonly TextEdit _txtBaslik = new();
    private readonly ComboBoxEdit _cmbKategori = new();
    private readonly ComboBoxEdit _cmbAltKategori = new();
    private readonly TextEdit _txtUrunGrubu = new();
    private readonly TextEdit _txtMarka = new();
    private readonly SpinEdit _spnMaliyet = new();
    private readonly SpinEdit _spnSatis = new();
    private readonly SpinEdit _spnStok = new();
    private readonly SpinEdit _spnDesi = new();
    private readonly CheckEdit _chkOzelKomisyon = new() { Text = "Özel Komisyon Oranı Kullan (%)" };
    private readonly SpinEdit _spnOzelKomisyon = new();
    private readonly TextEdit _txtEtiketler = new();
    private readonly CheckEdit _chkAktif = new() { Text = "Ürün Aktif", Checked = true };

    private readonly Urun? _duzenlenenUrun;

    public Urun? KaydedilenUrun { get; private set; }

    public UrunDuzenleForm(Urun? duzenlenenUrun = null)
    {
        _duzenlenenUrun = duzenlenenUrun;

        Text = duzenlenenUrun is null ? "Yeni Ürün Ekle" : $"Ürün Düzenle — {duzenlenenUrun.TrendyolSku}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(560, 560);

        SpinAyarla(_spnMaliyet, -100m, 1_000_000m, 2); // Kapsülleme validasyonunu test edebilmek için -100'e izin verir
        SpinAyarla(_spnSatis, -100m, 1_000_000m, 2);
        SpinAyarla(_spnStok, -10m, 100_000m, 0);
        SpinAyarla(_spnDesi, -5m, 500m, 2);
        SpinAyarla(_spnOzelKomisyon, 0m, 100m, 2);
        _spnOzelKomisyon.Enabled = false;

        _chkOzelKomisyon.CheckedChanged += (_, _) => _spnOzelKomisyon.Enabled = _chkOzelKomisyon.Checked;
        _cmbKategori.SelectedIndexChanged += async (_, _) => await AltKategorileriYukleAsync();

        var layout = new LayoutControl { Dock = DockStyle.Fill };
        var root = layout.Root;
        root.EnableIndentsWithoutBorders = DevExpress.Utils.DefaultBoolean.True;
        root.GroupBordersVisible = false;
        root.Padding = new DevExpress.XtraLayout.Utils.Padding(12);

        root.AddItem("Trendyol SKU *", _txtSku);
        root.AddItem("Ürün Başlığı *", _txtBaslik);
        root.AddItem("Kategori *", _cmbKategori);
        root.AddItem("Alt Kategori", _cmbAltKategori);
        root.AddItem("Ürün Grubu", _txtUrunGrubu);
        root.AddItem("Marka", _txtMarka);
        root.AddItem("Maliyet Fiyatı (₺) *", _spnMaliyet);
        root.AddItem("Satış Fiyatı (₺) *", _spnSatis);
        root.AddItem("Stok Adedi *", _spnStok);
        root.AddItem("Desi *", _spnDesi);

        var ozelChkItem = root.AddItem(string.Empty, _chkOzelKomisyon);
        ozelChkItem.TextVisible = false;
        root.AddItem("Özel Komisyon (%)", _spnOzelKomisyon);
        root.AddItem("Etiketler (virgüllü)", _txtEtiketler);

        var aktifItem = root.AddItem(string.Empty, _chkAktif);
        aktifItem.TextVisible = false;

        var altPanel = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(12, 8, 12, 8)
        };

        var btnKaydet = new SimpleButton
        {
            Text = "Kaydet",
            Dock = DockStyle.Right,
            Width = 115
        };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Click += async (_, _) => await KaydetAsync();

        var btnIptal = new SimpleButton
        {
            Text = "İptal",
            Dock = DockStyle.Right,
            Width = 95
        };
        btnIptal.Click += (_, _) => DialogResult = DialogResult.Cancel;

        var bosluk = new Panel { Dock = DockStyle.Right, Width = 8 };

        altPanel.Controls.Add(btnIptal);
        altPanel.Controls.Add(bosluk);
        altPanel.Controls.Add(btnKaydet);

        Controls.Add(layout);
        Controls.Add(altPanel);

        AcceptButton = btnKaydet;
        CancelButton = btnIptal;

        Shown += async (_, _) => await FormuHazirlaAsync();
    }

    private static void SpinAyarla(SpinEdit spn, decimal min, decimal max, int ondalik)
    {
        spn.Properties.MinValue = min;
        spn.Properties.MaxValue = max;
        spn.Properties.IsFloatValue = ondalik > 0;
        spn.Properties.EditMask = ondalik > 0 ? $"n{ondalik}" : "n0";
        spn.Properties.MaskSettings.UseMaskAsDisplayFormat = true;
    }

    private async Task FormuHazirlaAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var kategoriler = await kapsam.AyarlarServisi.KategorileriGetirAsync();
            _cmbKategori.Properties.Items.Clear();
            _cmbKategori.Properties.Items.AddRange(kategoriler);

            if (_duzenlenenUrun is not null)
            {
                _txtSku.Text = _duzenlenenUrun.TrendyolSku;
                _txtSku.Properties.ReadOnly = true;
                _txtBaslik.Text = _duzenlenenUrun.Baslik;
                _cmbKategori.Text = _duzenlenenUrun.Kategori;
                await AltKategorileriYukleAsync();
                _cmbAltKategori.Text = _duzenlenenUrun.AltKategori ?? string.Empty;
                _txtUrunGrubu.Text = _duzenlenenUrun.UrunGrubu ?? string.Empty;
                _txtMarka.Text = _duzenlenenUrun.Marka ?? string.Empty;
                _spnMaliyet.Value = _duzenlenenUrun.MaliyetFiyati;
                _spnSatis.Value = _duzenlenenUrun.SatisFiyati;
                _spnStok.Value = _duzenlenenUrun.StokAdedi;
                _spnDesi.Value = _duzenlenenUrun.Desi;
                _chkOzelKomisyon.Checked = _duzenlenenUrun.OzelKomisyonOrani.HasValue;
                _spnOzelKomisyon.Value = _duzenlenenUrun.OzelKomisyonOrani ?? 0m;
                _txtEtiketler.Text = _duzenlenenUrun.Etiketler ?? string.Empty;
                _chkAktif.Checked = _duzenlenenUrun.AktifMi;
            }
            else
            {
                _spnDesi.Value = 1m;
                _spnSatis.Value = 199.90m;
                _spnMaliyet.Value = 75m;
                _spnStok.Value = 50;
                if (_cmbKategori.Properties.Items.Count > 0)
                    _cmbKategori.SelectedIndex = 0;
            }
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Form verileri yüklenirken hata oluştu:\n{ex.Message}");
        }
    }

    private async Task AltKategorileriYukleAsync()
    {
        if (string.IsNullOrWhiteSpace(_cmbKategori.Text))
            return;

        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var altKategoriler = await kapsam.AyarlarServisi.AltKategorileriGetirAsync(_cmbKategori.Text);
        _cmbAltKategori.Properties.Items.Clear();
        _cmbAltKategori.Properties.Items.AddRange(altKategoriler);
    }

    private async Task KaydetAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var hedef = _duzenlenenUrun is null
                ? new Urun()
                : await kapsam.UrunServisi.IdIleGetirAsync(_duzenlenenUrun.Id)
                  ?? throw new KeyNotFoundException("Düzenlenen ürün veritabanında bulunamadı.");

            // Entity kapsülleme (encapsulation) doğrulamaları burada tetiklenir
            hedef.TrendyolSku = _txtSku.Text;
            hedef.Baslik = _txtBaslik.Text;
            hedef.Kategori = _cmbKategori.Text;
            hedef.AltKategori = string.IsNullOrWhiteSpace(_cmbAltKategori.Text) ? null : _cmbAltKategori.Text.Trim();
            hedef.UrunGrubu = string.IsNullOrWhiteSpace(_txtUrunGrubu.Text) ? null : _txtUrunGrubu.Text.Trim();
            hedef.Marka = string.IsNullOrWhiteSpace(_txtMarka.Text) ? null : _txtMarka.Text.Trim();
            hedef.MaliyetFiyati = _spnMaliyet.Value;
            hedef.SatisFiyati = _spnSatis.Value;
            hedef.StokAdedi = Convert.ToInt32(_spnStok.Value);
            hedef.Desi = _spnDesi.Value;
            hedef.OzelKomisyonOrani = _chkOzelKomisyon.Checked ? _spnOzelKomisyon.Value : null;
            hedef.Etiketler = string.IsNullOrWhiteSpace(_txtEtiketler.Text) ? null : _txtEtiketler.Text.Trim();
            hedef.AktifMi = _chkAktif.Checked;

            KaydedilenUrun = _duzenlenenUrun is null
                ? await kapsam.UrunServisi.EkleAsync(hedef)
                : await kapsam.UrunServisi.GuncelleAsync(hedef);

            DialogResult = DialogResult.OK;
        }
        catch (ArgumentException ex)
        {
            UiYardimcisi.UyariGoster($"Doğrulama Hatası:\n{ex.Message}", "Geçersiz Veri");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Ürün kaydedilirken hata oluştu:\n{ex.Message}");
        }
    }
}
