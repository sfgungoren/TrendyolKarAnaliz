using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// XtraTabControl ile Komisyon (464 kategori), Desi Kargo ve Barem Altı Kargo tarifelerini
/// aranabilir ve düzenlenebilir GridControl üzerinde yöneten editör ekranı.
/// </summary>
public class TarifeEditoruControl : XtraUserControl, IVeriYenilenebilir
{
    private readonly XtraTabControl _tabControl = new() { Dock = DockStyle.Fill };

    private readonly GridControl _gridKomisyon = new() { Dock = DockStyle.Fill };
    private readonly GridView _viewKomisyon;
    private readonly GridControl _gridKargo = new() { Dock = DockStyle.Fill };
    private readonly GridView _viewKargo;
    private readonly GridControl _gridBarem = new() { Dock = DockStyle.Fill };
    private readonly GridView _viewBarem;

    private List<KomisyonTarifesi> _komisyonlar = [];
    private List<KargoTarifesi> _kargolar = [];
    private List<KargoBaremTarifesi> _baremler = [];

    public TarifeEditoruControl()
    {
        Padding = new Padding(6);

        // Üst Aksiyon Çubuğu
        var ustBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            Padding = new Padding(4, 6, 4, 4),
            WrapContents = false
        };

        var btnKaydet = new SimpleButton { Text = "Değişiklikleri Veritabanına Kaydet", Width = 250, Height = 32 };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Appearance.Options.UseFont = true;
        btnKaydet.Click += async (_, _) => await DegisiklikleriKaydetAsync();

        var btnYenile = new SimpleButton { Text = "Tarifeleri Yenile", Width = 135, Height = 32 };
        btnYenile.Click += async (_, _) => await VerileriYenileAsync();

        var lblIpucu = new LabelControl
        {
            Text = "İpucu: Tablo hücrelerine çift tıklayarak oran/fiyat güncelleyebilir ve yukarıdaki butonla SQLite veritabanına kaydedebilirsiniz.",
            Padding = new Padding(12, 8, 0, 0),
            Appearance = { ForeColor = UiYardimcisi.RenkMetinIkincil, Options = { UseForeColor = true } }
        };

        ustBar.Controls.AddRange([btnKaydet, btnYenile, lblIpucu]);

        // 3 Düzenlenebilir GridView
        _viewKomisyon = new GridView(_gridKomisyon);
        _gridKomisyon.MainView = _viewKomisyon;
        UiYardimcisi.GridViewTemelAyarla(_viewKomisyon, findPanel: true, showGroupPanel: true, duzenlenebilir: true);

        _viewKargo = new GridView(_gridKargo);
        _gridKargo.MainView = _viewKargo;
        UiYardimcisi.GridViewTemelAyarla(_viewKargo, findPanel: true, showGroupPanel: true, duzenlenebilir: true);

        _viewBarem = new GridView(_gridBarem);
        _gridBarem.MainView = _viewBarem;
        UiYardimcisi.GridViewTemelAyarla(_viewBarem, findPanel: true, showGroupPanel: false, duzenlenebilir: true);

        // 3 Sekme
        var tabKomisyon = new XtraTabPage { Text = "Komisyon Tarifeleri (464 Kategori)" };
        tabKomisyon.Controls.Add(_gridKomisyon);

        var tabKargo = new XtraTabPage { Text = "Desi Kargo Tarifeleri" };
        tabKargo.Controls.Add(_gridKargo);

        var tabBarem = new XtraTabPage { Text = "Barem Altı Kargo Tarifeleri (0-349.99 ₺)" };
        tabBarem.Controls.Add(_gridBarem);

        _tabControl.TabPages.AddRange([tabKomisyon, tabKargo, tabBarem]);

        Controls.Add(_tabControl);
        Controls.Add(ustBar);
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        _komisyonlar = await kapsam.AyarlarServisi.KomisyonTarifeleriniGetirAsync();
        _kargolar = await kapsam.AyarlarServisi.KargoTarifeleriniGetirAsync();
        _baremler = await kapsam.AyarlarServisi.KargoBaremTarifeleriniGetirAsync();

        _tabControl.TabPages[0].Text = $"Komisyon Tarifeleri ({_komisyonlar.Count} Kayıt)";
        _tabControl.TabPages[1].Text = $"Desi Kargo Tarifeleri ({_kargolar.Count:N0} Kayıt)";
        _tabControl.TabPages[2].Text = $"Barem Altı Kargo Tarifeleri ({_baremler.Count} Kayıt)";

        KomisyonGridAyarla();
        KargoGridAyarla();
        BaremGridAyarla();
    }

    private void KomisyonGridAyarla()
    {
        _gridKomisyon.DataSource = _komisyonlar;
        _viewKomisyon.PopulateColumns();

        foreach (var gizli in new[] { nameof(KomisyonTarifesi.Id), nameof(KomisyonTarifesi.OlusturmaTarihi), nameof(KomisyonTarifesi.GuncellemeTarihi), nameof(KomisyonTarifesi.AktifMi), nameof(KomisyonTarifesi.UrunSetleri) })
        {
            if (_viewKomisyon.Columns[gizli] is { } c) c.Visible = false;
        }

        SaltOkunurYap(_viewKomisyon, nameof(KomisyonTarifesi.Kategori), "Kategori");
        SaltOkunurYap(_viewKomisyon, nameof(KomisyonTarifesi.AltKategori), "Alt Kategori");
        SaltOkunurYap(_viewKomisyon, nameof(KomisyonTarifesi.UrunGrubu), "Ürün Grubu");
        SaltOkunurYap(_viewKomisyon, nameof(KomisyonTarifesi.MarkaAdi), "Marka Listesi");

        if (_viewKomisyon.Columns[nameof(KomisyonTarifesi.OdemeVadeGunu)] is { } vade) vade.Caption = "Vade (Gün)";
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.BazKomisyonOrani), "Baz %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye5Orani), "Sev.5 %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye4Orani), "Sev.4 %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye3Orani), "Sev.3 %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.KadinGirisimciOrani), "Kadın Gir. %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.LokasyonBazliOrani), "Lokasyon %");
        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.MarkaKomisyonOrani), "Marka %");
        _viewKomisyon.BestFitColumns();
    }

    private void KargoGridAyarla()
    {
        _gridKargo.DataSource = _kargolar;
        _viewKargo.PopulateColumns();

        foreach (var gizli in new[] { nameof(KargoTarifesi.Id), nameof(KargoTarifesi.OlusturmaTarihi), nameof(KargoTarifesi.GuncellemeTarihi), nameof(KargoTarifesi.AktifMi) })
        {
            if (_viewKargo.Columns[gizli] is { } c) c.Visible = false;
        }

        SaltOkunurYap(_viewKargo, nameof(KargoTarifesi.KargoFirmasi), "Kargo Firması");
        SaltOkunurYap(_viewKargo, nameof(KargoTarifesi.Desi), "Desi / Kg");
        UiYardimcisi.ParaSutunuFormatla(_viewKargo, nameof(KargoTarifesi.KdvHaricFiyat), "KDV Hariç Fiyat (₺)");
        _viewKargo.BestFitColumns();
    }

    private void BaremGridAyarla()
    {
        _gridBarem.DataSource = _baremler;
        _viewBarem.PopulateColumns();

        foreach (var gizli in new[] { nameof(KargoBaremTarifesi.Id), nameof(KargoBaremTarifesi.OlusturmaTarihi), nameof(KargoBaremTarifesi.GuncellemeTarihi), nameof(KargoBaremTarifesi.AktifMi) })
        {
            if (_viewBarem.Columns[gizli] is { } c) c.Visible = false;
        }

        SaltOkunurYap(_viewBarem, nameof(KargoBaremTarifesi.KargoFirmasi), "Kargo Firması");
        SaltOkunurYap(_viewBarem, nameof(KargoBaremTarifesi.TutarAraligi), "Tutar Aralığı (₺)");
        SaltOkunurYap(_viewBarem, nameof(KargoBaremTarifesi.TeslimatPerformansi), "Teslimat Performansı");
        UiYardimcisi.ParaSutunuFormatla(_viewBarem, nameof(KargoBaremTarifesi.KdvHaricFiyat), "KDV Hariç Fiyat (₺)");
        _viewBarem.BestFitColumns();
    }

    private async Task DegisiklikleriKaydetAsync()
    {
        try
        {
            _viewKomisyon.CloseEditor();
            _viewKomisyon.UpdateCurrentRow();
            _viewKargo.CloseEditor();
            _viewKargo.UpdateCurrentRow();
            _viewBarem.CloseEditor();
            _viewBarem.UpdateCurrentRow();

            Cursor = Cursors.WaitCursor;
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();

            var komDegisen = await kapsam.AyarlarServisi.KomisyonTarifeleriniKaydetAsync(_komisyonlar);
            var kargoDegisen = await kapsam.AyarlarServisi.KargoTarifeleriniKaydetAsync(_kargolar);
            var baremDegisen = await kapsam.AyarlarServisi.KargoBaremTarifeleriniKaydetAsync(_baremler);

            var toplam = komDegisen + kargoDegisen + baremDegisen;
            if (toplam == 0)
            {
                UiYardimcisi.BilgiGoster("Kaydedilecek bir değişiklik bulunamadı.", "Bilgi");
                return;
            }

            UiYardimcisi.BilgiGoster(
                $"Tarife değişiklikleri veritabanına kaydedildi!\n• Komisyon: {komDegisen} kayıt\n• Desi Kargo: {kargoDegisen} kayıt\n• Barem Kargo: {baremDegisen} kayıt",
                "Tarifeler Güncellendi");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Tarife değişiklikleri kaydedilemedi:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private static void SaltOkunurYap(GridView view, string fieldName, string caption)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Caption = caption;
        col.OptionsColumn.AllowEdit = false;
        col.OptionsColumn.ReadOnly = true;
    }
}
