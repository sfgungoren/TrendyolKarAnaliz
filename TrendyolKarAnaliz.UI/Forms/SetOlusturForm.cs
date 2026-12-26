using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Forms;

/// <summary>
/// SearchLookUpEdit (komisyon tarifesi) ve LookUpEdit (ürün seçimi) ile yeni Ürün Seti oluşturma formu.
/// </summary>
public class SetOlusturForm : XtraForm
{
    private sealed class SecilenKalemModel
    {
        public int UrunId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string Baslik { get; set; } = string.Empty;
        public int Adet { get; set; }
        public decimal BirimSatis { get; set; }
        public decimal BirimMaliyet { get; set; }
    }

    private readonly TextEdit _txtSetAdi = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _txtEtiket = new() { Dock = DockStyle.Fill };
    private readonly SearchLookUpEdit _lkpKomisyon = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnSatisFiyati = new() { Dock = DockStyle.Fill };
    private readonly LookUpEdit _lkpUrun = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnAdet = new() { Dock = DockStyle.Fill };
    private readonly GridControl _gridKalemler = new() { Dock = DockStyle.Fill };
    private readonly GridView _viewKalemler;

    private readonly List<SecilenKalemModel> _kalemler = [];
    private List<Urun> _urunler = [];

    public SetOlusturForm()
    {
        Text = "Yeni Ürün Seti (Bundle) Oluştur";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(720, 560);

        _spnSatisFiyati.Properties.MinValue = 1m;
        _spnSatisFiyati.Properties.MaxValue = 1_000_000m;
        _spnSatisFiyati.Properties.EditMask = "n2";
        _spnSatisFiyati.Properties.MaskSettings.UseMaskAsDisplayFormat = true;

        _spnAdet.Properties.MinValue = 1;
        _spnAdet.Properties.MaxValue = 50;
        _spnAdet.Properties.IsFloatValue = false;
        _spnAdet.Value = 1;

        var ustTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 148,
            ColumnCount = 2,
            Padding = new Padding(12, 10, 12, 4)
        };
        ustTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165f));
        ustTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        ustTable.Controls.Add(new LabelControl { Text = "Set Adı *:" }, 0, 0);
        ustTable.Controls.Add(_txtSetAdi, 1, 0);
        ustTable.Controls.Add(new LabelControl { Text = "Kategori Etiketi:" }, 0, 1);
        ustTable.Controls.Add(_txtEtiket, 1, 1);
        ustTable.Controls.Add(new LabelControl { Text = "Komisyon Tarifesi *:" }, 0, 2);
        ustTable.Controls.Add(_lkpKomisyon, 1, 2);
        ustTable.Controls.Add(new LabelControl { Text = "Set Satış Fiyatı (₺) *:" }, 0, 3);
        ustTable.Controls.Add(_spnSatisFiyati, 1, 3);

        // Ürün ekleme çubuğu
        var urunBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            ColumnCount = 4,
            Padding = new Padding(12, 4, 12, 4)
        };
        urunBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
        urunBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80f));
        urunBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
        urunBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f));

        var btnKalemEkle = new SimpleButton { Text = "Ürünü Ekle", Dock = DockStyle.Fill };
        btnKalemEkle.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnKalemEkle.Appearance.ForeColor = Color.White;
        btnKalemEkle.Appearance.Options.UseBackColor = true;
        btnKalemEkle.Appearance.Options.UseForeColor = true;
        btnKalemEkle.Click += (_, _) => KalemEkle();

        var btnKalemCikar = new SimpleButton { Text = "Çıkar", Dock = DockStyle.Fill };
        btnKalemCikar.Click += (_, _) => KalemCikar();

        urunBar.Controls.Add(_lkpUrun, 0, 0);
        urunBar.Controls.Add(_spnAdet, 1, 0);
        urunBar.Controls.Add(btnKalemEkle, 2, 0);
        urunBar.Controls.Add(btnKalemCikar, 3, 0);

        _viewKalemler = new GridView(_gridKalemler);
        _gridKalemler.MainView = _viewKalemler;
        UiYardimcisi.GridViewTemelAyarla(_viewKalemler, findPanel: false);

        var gridKapsayici = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
        gridKapsayici.Controls.Add(_gridKalemler);

        // Alt Kaydet/İptal paneli
        var altPanel = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(12, 8, 12, 8)
        };
        var btnKaydet = new SimpleButton { Text = "Seti Kaydet", Dock = DockStyle.Right, Width = 120 };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Click += async (_, _) => await KaydetAsync();

        var btnIptal = new SimpleButton { Text = "İptal", Dock = DockStyle.Right, Width = 90 };
        btnIptal.Click += (_, _) => DialogResult = DialogResult.Cancel;

        altPanel.Controls.Add(btnIptal);
        altPanel.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
        altPanel.Controls.Add(btnKaydet);

        Controls.Add(gridKapsayici);
        Controls.Add(urunBar);
        Controls.Add(ustTable);
        Controls.Add(altPanel);

        Shown += async (_, _) => await VerileriYukleAsync();
    }

    private async Task VerileriYukleAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var tarifeler = await kapsam.AyarlarServisi.KomisyonTarifeleriniGetirAsync();
            _urunler = (await kapsam.UrunServisi.TumunuGetirAsync())
                .Where(u => u.AktifMi && u.StokAdedi > 0)
                .ToList();

            var tarifeGorunum = tarifeler.Select(t => new
            {
                t.Id,
                Gosterim = $"{t.Kategori} / {t.AltKategori ?? "-"} (Baz %{t.BazKomisyonOrani:N2})",
                t.Kategori,
                t.AltKategori,
                t.BazKomisyonOrani
            }).ToList();

            _lkpKomisyon.Properties.DataSource = tarifeGorunum;
            _lkpKomisyon.Properties.ValueMember = "Id";
            _lkpKomisyon.Properties.DisplayMember = "Gosterim";
            _lkpKomisyon.Properties.NullText = "Komisyon tarifesi seçin...";
            if (tarifeGorunum.Count > 0)
                _lkpKomisyon.EditValue = tarifeGorunum[0].Id;

            _lkpUrun.Properties.DataSource = _urunler;
            _lkpUrun.Properties.ValueMember = nameof(Urun.Id);
            _lkpUrun.Properties.DisplayMember = nameof(Urun.Baslik);
            _lkpUrun.Properties.NullText = "Sete eklenecek ürünü seçin...";
            _lkpUrun.Properties.Columns.Clear();
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.TrendyolSku), "SKU", 85));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.Baslik), "Ürün Adı", 240));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.SatisFiyati), "Satış ₺", 70));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.StokAdedi), "Stok", 50));

            KalemleriYenile();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Veriler yüklenirken hata oluştu:\n{ex.Message}");
        }
    }

    private void KalemEkle()
    {
        if (_lkpUrun.EditValue is not int urunId)
        {
            UiYardimcisi.UyariGoster("Lütfen eklenecek ürünü seçin.");
            return;
        }

        var urun = _urunler.FirstOrDefault(u => u.Id == urunId);
        if (urun is null) return;

        var adet = Convert.ToInt32(_spnAdet.Value);
        var mevcut = _kalemler.FirstOrDefault(k => k.UrunId == urunId);
        if (mevcut is not null)
            mevcut.Adet += adet;
        else
            _kalemler.Add(new SecilenKalemModel
            {
                UrunId = urun.Id,
                Sku = urun.TrendyolSku,
                Baslik = urun.Baslik,
                Adet = adet,
                BirimSatis = urun.SatisFiyati,
                BirimMaliyet = urun.MaliyetFiyati
            });

        // Önerilen %5 indirimli set satış fiyatını otomatik hesapla
        var toplamSatis = _kalemler.Sum(k => k.BirimSatis * k.Adet);
        _spnSatisFiyati.Value = Math.Round(toplamSatis * 0.95m, 2);

        KalemleriYenile();
    }

    private void KalemCikar()
    {
        if (_viewKalemler.GetFocusedRow() is not SecilenKalemModel secili)
            return;
        _kalemler.Remove(secili);
        KalemleriYenile();
    }

    private void KalemleriYenile()
    {
        _gridKalemler.DataSource = null;
        _gridKalemler.DataSource = _kalemler;
        _viewKalemler.PopulateColumns();
        if (_viewKalemler.Columns[nameof(SecilenKalemModel.UrunId)] is { } idCol) idCol.Visible = false;
        UiYardimcisi.ParaSutunuFormatla(_viewKalemler, nameof(SecilenKalemModel.BirimSatis), "Birim Satış (₺)");
        UiYardimcisi.ParaSutunuFormatla(_viewKalemler, nameof(SecilenKalemModel.BirimMaliyet), "Birim Maliyet (₺)");
        _viewKalemler.BestFitColumns();
    }

    private async Task KaydetAsync()
    {
        if (_lkpKomisyon.EditValue is not int komisyonId)
        {
            UiYardimcisi.UyariGoster("Lütfen bir komisyon tarifesi seçin.");
            return;
        }

        if (_kalemler.Count == 0)
        {
            UiYardimcisi.UyariGoster("Sete en az bir ürün eklemelisiniz.");
            return;
        }

        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var yeniSet = new UrunSeti
            {
                SetAdi = _txtSetAdi.Text,
                KategoriEtiketi = string.IsNullOrWhiteSpace(_txtEtiket.Text) ? null : _txtEtiket.Text.Trim(),
                KomisyonTarifesiId = komisyonId,
                SatisFiyati = _spnSatisFiyati.Value
            };

            await kapsam.SetServisi.SetOlusturAsync(
                yeniSet,
                _kalemler.Select(k => (k.UrunId, k.Adet)));

            DialogResult = DialogResult.OK;
        }
        catch (YetersizStokException ex)
        {
            UiYardimcisi.UyariGoster(ex.Message, "Yetersiz Stok");
        }
        catch (ArgumentException ex)
        {
            UiYardimcisi.UyariGoster(ex.Message, "Geçersiz Veri");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Set kaydedilirken hata oluştu:\n{ex.Message}");
        }
    }
}
