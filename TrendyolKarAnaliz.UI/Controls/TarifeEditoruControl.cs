using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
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

        // Üst Aksiyon Çubuğu (Koyu temaya uyumlu, kesilmez genişlikte)
        var ustBarPanel = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 52,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(6, 8, 6, 8),
            Appearance =
            {
                BackColor = UiYardimcisi.RenkKartZemin,
                Options = { UseBackColor = true }
            }
        };

        var ustBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };

        var btnKaydet = new SimpleButton
        {
            Text = "Değişiklikleri Veritabanına Kaydet",
            Width = 295,
            Height = 34,
            Margin = new Padding(0, 0, 8, 0)
        };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkTrendyolTuruncu;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnKaydet.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Appearance.Options.UseFont = true;
        btnKaydet.Appearance.Options.UseTextOptions = true;
        btnKaydet.Click += async (_, _) => await DegisiklikleriKaydetAsync();

        var btnYenile = new SimpleButton
        {
            Text = "Tarifeleri Yenile",
            Width = 140,
            Height = 34,
            Margin = new Padding(0, 0, 12, 0)
        };
        btnYenile.Click += async (_, _) => await VerileriYenileAsync();

        var lblIpucu = new LabelControl
        {
            Text = "İpucu: Oran veya fiyat hücrelerine çift tıklayarak düzenleyebilir ve yukarıdaki butonla SQLite veritabanına kaydedebilirsiniz.",
            Padding = new Padding(4, 9, 0, 0),
            Appearance =
            {
                ForeColor = UiYardimcisi.RenkMetinIkincil,
                TextOptions = { HotkeyPrefix = HKeyPrefix.None },
                Options = { UseForeColor = true, UseTextOptions = true }
            }
        };

        ustBar.Controls.AddRange([btnKaydet, btnYenile, lblIpucu]);
        ustBarPanel.Controls.Add(ustBar);

        // 3 Düzenlenebilir GridView (ColumnAutoWidth = false ile tüm sütunlar net okunur)
        _viewKomisyon = new GridView(_gridKomisyon);
        _gridKomisyon.MainView = _viewKomisyon;
        UiYardimcisi.GridViewTemelAyarla(_viewKomisyon, findPanel: true, showGroupPanel: true, duzenlenebilir: true);
        _viewKomisyon.OptionsView.ColumnAutoWidth = false;

        _viewKargo = new GridView(_gridKargo);
        _gridKargo.MainView = _viewKargo;
        UiYardimcisi.GridViewTemelAyarla(_viewKargo, findPanel: true, showGroupPanel: true, duzenlenebilir: true);
        _viewKargo.OptionsView.ColumnAutoWidth = false;

        _viewBarem = new GridView(_gridBarem);
        _gridBarem.MainView = _viewBarem;
        UiYardimcisi.GridViewTemelAyarla(_viewBarem, findPanel: true, showGroupPanel: false, duzenlenebilir: true);
        _viewBarem.OptionsView.ColumnAutoWidth = false;

        // 3 Sekme
        var tabKomisyon = new XtraTabPage { Text = "Komisyon Tarifeleri (464 Kategori)" };
        tabKomisyon.Controls.Add(_gridKomisyon);

        var tabKargo = new XtraTabPage { Text = "Desi Kargo Tarifeleri" };
        tabKargo.Controls.Add(_gridKargo);

        var tabBarem = new XtraTabPage { Text = "Barem Altı Kargo Tarifeleri (0-349.99 ₺)" };
        tabBarem.Controls.Add(_gridBarem);

        _tabControl.TabPages.AddRange([tabKomisyon, tabKargo, tabBarem]);

        Controls.Add(_tabControl);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        Controls.Add(ustBarPanel);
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

        foreach (var gizli in new[]
        {
            nameof(KomisyonTarifesi.Id),
            nameof(KomisyonTarifesi.OlusturmaTarihi),
            nameof(KomisyonTarifesi.GuncellemeTarihi),
            nameof(KomisyonTarifesi.AktifMi),
            nameof(KomisyonTarifesi.UrunSetleri)
        })
        {
            if (_viewKomisyon.Columns[gizli] is { } c) c.Visible = false;
        }

        SutunDuzenle(_viewKomisyon, nameof(KomisyonTarifesi.Kategori), "Kategori", 155, saltOkunur: true);
        SutunDuzenle(_viewKomisyon, nameof(KomisyonTarifesi.AltKategori), "Alt Kategori", 165, saltOkunur: true);
        SutunDuzenle(_viewKomisyon, nameof(KomisyonTarifesi.UrunGrubu), "Ürün Grubu", 240, maxWidth: 260, saltOkunur: true);
        SutunDuzenle(_viewKomisyon, nameof(KomisyonTarifesi.OdemeVadeGunu), "Vade (Gün)", 95);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.BazKomisyonOrani), "Baz Komisyon (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.BazKomisyonOrani), 130);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye5Orani), "Seviye 5 (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.Seviye5Orani), 100);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye4Orani), "Seviye 4 (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.Seviye4Orani), 100);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.Seviye3Orani), "Seviye 3 (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.Seviye3Orani), 100);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.KadinGirisimciOrani), "Kadın Girişimci (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.KadinGirisimciOrani), 135);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.LokasyonBazliOrani), "Lokasyon Bazlı (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.LokasyonBazliOrani), 130);

        SutunDuzenle(_viewKomisyon, nameof(KomisyonTarifesi.MarkaAdi), "Marka Listesi", 240, maxWidth: 260, saltOkunur: true);

        UiYardimcisi.YuzdeSutunuFormatla(_viewKomisyon, nameof(KomisyonTarifesi.MarkaKomisyonOrani), "Marka Komisyon (%)");
        SutunGenislik(_viewKomisyon, nameof(KomisyonTarifesi.MarkaKomisyonOrani), 140);
    }

    private void KargoGridAyarla()
    {
        _gridKargo.DataSource = _kargolar;
        _viewKargo.PopulateColumns();

        foreach (var gizli in new[]
        {
            nameof(KargoTarifesi.Id),
            nameof(KargoTarifesi.OlusturmaTarihi),
            nameof(KargoTarifesi.GuncellemeTarihi),
            nameof(KargoTarifesi.AktifMi)
        })
        {
            if (_viewKargo.Columns[gizli] is { } c) c.Visible = false;
        }

        SutunDuzenle(_viewKargo, nameof(KargoTarifesi.KargoFirmasi), "Kargo Firması", 200, saltOkunur: true);
        SutunDuzenle(_viewKargo, nameof(KargoTarifesi.Desi), "Desi / Kg", 120, saltOkunur: true);
        UiYardimcisi.ParaSutunuFormatla(_viewKargo, nameof(KargoTarifesi.KdvHaricFiyat), "KDV Hariç Kargo Ücreti (₺)");
        SutunGenislik(_viewKargo, nameof(KargoTarifesi.KdvHaricFiyat), 200);
    }

    private void BaremGridAyarla()
    {
        _gridBarem.DataSource = _baremler;
        _viewBarem.PopulateColumns();

        foreach (var gizli in new[]
        {
            nameof(KargoBaremTarifesi.Id),
            nameof(KargoBaremTarifesi.OlusturmaTarihi),
            nameof(KargoBaremTarifesi.GuncellemeTarihi),
            nameof(KargoBaremTarifesi.AktifMi)
        })
        {
            if (_viewBarem.Columns[gizli] is { } c) c.Visible = false;
        }

        SutunDuzenle(_viewBarem, nameof(KargoBaremTarifesi.KargoFirmasi), "Kargo Firması", 200, saltOkunur: true);
        SutunDuzenle(_viewBarem, nameof(KargoBaremTarifesi.TutarAraligi), "Sepet Tutar Aralığı (₺)", 180, saltOkunur: true);
        SutunDuzenle(_viewBarem, nameof(KargoBaremTarifesi.TeslimatPerformansi), "Teslimat Performansı", 180, saltOkunur: true);
        UiYardimcisi.ParaSutunuFormatla(_viewBarem, nameof(KargoBaremTarifesi.KdvHaricFiyat), "KDV Hariç Barem Ücreti (₺)");
        SutunGenislik(_viewBarem, nameof(KargoBaremTarifesi.KdvHaricFiyat), 210);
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

    private static void SutunDuzenle(
        GridView view,
        string fieldName,
        string caption,
        int width,
        int? maxWidth = null,
        bool saltOkunur = false)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Caption = caption;
        col.Width = width;
        col.MinWidth = Math.Min(width, 90);
        if (maxWidth.HasValue)
            col.MaxWidth = maxWidth.Value;
        if (saltOkunur)
        {
            col.OptionsColumn.AllowEdit = false;
            col.OptionsColumn.ReadOnly = true;
        }
    }

    private static void SutunGenislik(GridView view, string fieldName, int width)
    {
        var col = view.Columns[fieldName];
        if (col is null) return;
        col.Width = width;
        col.MinWidth = Math.Min(width, 85);
    }
}
