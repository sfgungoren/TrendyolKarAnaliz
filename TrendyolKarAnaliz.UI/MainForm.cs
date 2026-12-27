using System.Text;
using DevExpress.Utils.Svg;
using DevExpress.XtraBars;
using DevExpress.XtraBars.FluentDesignSystem;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraReports.UI;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.UI.Controls;
using TrendyolKarAnaliz.UI.Helpers;
using TrendyolKarAnaliz.UI.Reports;

namespace TrendyolKarAnaliz.UI;

/// <summary>
/// Koyu SaaS temalı (#FF6000 aksanlı), 8 modüllü, canlı/demo mod rozetli ve bildirim zilli ana pencere.
/// </summary>
public class MainForm : FluentDesignForm
{
    private readonly AccordionControl _accordion;
    private readonly FluentDesignFormControl _ustBar;
    private readonly FluentDesignFormContainer _icerikKonteyneri;
    private readonly BarStaticItem _lblAktifModul;
    private readonly BarStaticItem _lblModRozeti;
    private readonly BarButtonItem _btnBildirimler;

    private readonly Dictionary<string, XtraUserControl> _moduller = new();
    private string _aktifModulAnahtari = "dashboard";
    private BildirimOzetDto _sonBildirimler = new();

    public MainForm()
    {
        Text = "Trendyol Satıcı Kâr Analizi, Kampanya Simülasyonu & AI Asistan";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1440, 860);
        MinimumSize = new Size(1160, 700);

        _ustBar = new FluentDesignFormControl
        {
            Dock = DockStyle.Top,
            FluentDesignForm = this
        };

        var barManager = new BarManager { Form = this };
        _ustBar.Manager = barManager;

        _lblAktifModul = new BarStaticItem
        {
            Caption = "  Dashboard (Özet & Grafikler)",
            Alignment = BarItemLinkAlignment.Left
        };
        _lblAktifModul.Appearance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _lblAktifModul.Appearance.ForeColor = UiYardimcisi.RenkMetinAna;
        _lblAktifModul.Appearance.Options.UseFont = true;
        _lblAktifModul.Appearance.Options.UseForeColor = true;

        _lblModRozeti = new BarStaticItem
        {
            Caption = "● DEMO MODU",
            Alignment = BarItemLinkAlignment.Right
        };
        _lblModRozeti.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _lblModRozeti.Appearance.Options.UseFont = true;

        _btnBildirimler = new BarButtonItem(barManager, "Bildirimler (0)")
        {
            Alignment = BarItemLinkAlignment.Right,
            PaintStyle = BarItemPaintStyle.CaptionGlyph
        };
        _btnBildirimler.ImageOptions.SvgImage = IkonYardimcisi.Bildirim(false);
        _btnBildirimler.ImageOptions.SvgImageSize = new Size(18, 18);
        _btnBildirimler.ItemClick += (_, _) => BildirimPenceresiAc();

        var btnRapor = new BarButtonItem(barManager, "PDF / Rapor (XtraReport)")
        {
            Alignment = BarItemLinkAlignment.Right,
            PaintStyle = BarItemPaintStyle.CaptionGlyph
        };
        btnRapor.ImageOptions.SvgImage = IkonYardimcisi.Rapor();
        btnRapor.ImageOptions.SvgImageSize = new Size(18, 18);
        btnRapor.ItemClick += async (_, _) => await RaporOnizleAsync();

        var btnYenile = new BarButtonItem(barManager, "Verileri Yenile")
        {
            Alignment = BarItemLinkAlignment.Right,
            PaintStyle = BarItemPaintStyle.CaptionGlyph
        };
        btnYenile.ImageOptions.SvgImage = IkonYardimcisi.Yenile();
        btnYenile.ImageOptions.SvgImageSize = new Size(18, 18);
        btnYenile.ItemClick += async (_, _) => await AktifModuluYenileAsync();

        barManager.Items.AddRange([_lblAktifModul, _lblModRozeti, _btnBildirimler, btnRapor, btnYenile]);
        _ustBar.Items.AddRange([_lblAktifModul, _lblModRozeti, _btnBildirimler, btnRapor, btnYenile]);

        // Sol Gezinme Menüsü (3 Grup / 8 Modül + Vektör İkonlar)
        _accordion = new AccordionControl
        {
            Dock = DockStyle.Left,
            Width = 264,
            ScrollBarMode = ScrollBarMode.Auto,
            AllowItemSelection = true
        };
        _accordion.Appearance.Group.Normal.ForeColor = UiYardimcisi.RenkTrendyolTuruncu;
        _accordion.Appearance.Group.Normal.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        _accordion.Appearance.Group.Normal.Options.UseForeColor = true;
        _accordion.Appearance.Group.Normal.Options.UseFont = true;

        var grpAnaliz = new AccordionControlElement
        {
            Text = "ANALİZ & YÖNETİM",
            Style = ElementStyle.Group,
            Expanded = true
        };
        var elDashboard = MenuElemaniOlustur("Dashboard (Özet & Grafikler)", "dashboard", IkonYardimcisi.Dashboard());
        var elUrunler = MenuElemaniOlustur("Ürünler & Kâr Simülatörü", "urunler", IkonYardimcisi.Urunler());
        var elSetler = MenuElemaniOlustur("Set (Bundling) Yönetimi", "setler", IkonYardimcisi.Setler());
        var elKampanyalar = MenuElemaniOlustur("Kampanya Simülatörü", "kampanyalar", IkonYardimcisi.Kampanyalar());
        var elHakedis = MenuElemaniOlustur("Sipariş & Hakediş Mutabakatı", "hakedis", IkonYardimcisi.Hakedis());
        grpAnaliz.Elements.AddRange([elDashboard, elUrunler, elSetler, elKampanyalar, elHakedis]);

        var grpEntegrasyon = new AccordionControlElement
        {
            Text = "ENTEGRASYON & TARİFELER",
            Style = ElementStyle.Group,
            Expanded = true
        };
        var elTrendyol = MenuElemaniOlustur("Trendyol API & Doğrulama", "trendyol_api", IkonYardimcisi.TrendyolApi());
        var elTarifeler = MenuElemaniOlustur("Kargo & Komisyon Tarifeleri", "tarifeler", IkonYardimcisi.Tarifeler());
        grpEntegrasyon.Elements.AddRange([elTrendyol, elTarifeler]);

        var grpSistem = new AccordionControlElement
        {
            Text = "YAPAY ZEKA & SİSTEM",
            Style = ElementStyle.Group,
            Expanded = true
        };
        var elAiAyarlar = MenuElemaniOlustur("AI Satıcı Asistanı & Ayarlar", "ai_ayarlar", IkonYardimcisi.YapayZeka());
        grpSistem.Elements.Add(elAiAyarlar);

        _accordion.Elements.AddRange([grpAnaliz, grpEntegrasyon, grpSistem]);
        _accordion.SelectedElement = elDashboard;
        _accordion.ElementClick += async (_, e) =>
        {
            if (e.Element.Style == ElementStyle.Item && e.Element.Tag is string anahtar)
            {
                await ModulAcAsync(anahtar, e.Element.Text);
            }
        };

        _icerikKonteyneri = new FluentDesignFormContainer
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        Controls.Add(_icerikKonteyneri);
        Controls.Add(_accordion);
        Controls.Add(_ustBar);

        FluentDesignFormControl = _ustBar;
        NavigationControl = _accordion;

        Shown += async (_, _) =>
        {
            UstDurumRozetiniGuncelle();
            await ModulAcAsync("dashboard", "Dashboard (Özet & Grafikler)");
        };
    }

    private static AccordionControlElement MenuElemaniOlustur(string text, string tag, SvgImage ikon)
    {
        var el = new AccordionControlElement
        {
            Text = text,
            Tag = tag,
            Style = ElementStyle.Item,
            Height = 40
        };
        el.ImageOptions.SvgImage = ikon;
        el.ImageOptions.SvgImageSize = new Size(18, 18);
        return el;
    }

    /// <summary>
    /// Üst çubuktaki CANLI TRENDYOL API / DEMO MODU rozetini yerel yapılandırmadan günceller.
    /// </summary>
    public void UstDurumRozetiniGuncelle()
    {
        var cfg = YerelYapilandirmaServisi.Yukle();
        if (cfg.CanliApiModu && YerelYapilandirmaServisi.TrendyolKimlikBilgileriTamMi(cfg))
        {
            _lblModRozeti.Caption = "🟢 CANLI TRENDYOL API";
            _lblModRozeti.Appearance.ForeColor = UiYardimcisi.RenkYesil;
        }
        else
        {
            _lblModRozeti.Caption = "🟠 DEMO MODU";
            _lblModRozeti.Appearance.ForeColor = UiYardimcisi.RenkTrendyolTuruncu;
        }
        _lblModRozeti.Appearance.Options.UseForeColor = true;
    }

    private async Task BildirimleriGuncelleAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            _sonBildirimler = await kapsam.RaporServisi.BildirimOzetiGetirAsync();
            var toplam = _sonBildirimler.ToplamUyariSayisi;

            _btnBildirimler.Caption = $"Bildirimler ({toplam})";
            _btnBildirimler.ImageOptions.SvgImage = IkonYardimcisi.Bildirim(toplam > 0);
            _btnBildirimler.Appearance.ForeColor = toplam > 0
                ? UiYardimcisi.RenkTuruncu
                : UiYardimcisi.RenkMetinIkincil;
            _btnBildirimler.Appearance.Options.UseForeColor = true;
        }
        catch
        {
            // Bildirim sayacı hata verirse ana akışı bloklama
        }
    }

    private void BildirimPenceresiAc()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"TOPLAM KRİTİK UYARI: {_sonBildirimler.ToplamUyariSayisi}");
        sb.AppendLine("============================================================");
        sb.AppendLine();

        sb.AppendLine($"1) STOK TÜKENEN ÜRÜNLER ({_sonBildirimler.StokSifirUrunler.Count}):");
        if (_sonBildirimler.StokSifirUrunler.Count == 0)
            sb.AppendLine("   • Stok 0 olan aktif ürün bulunmuyor.");
        else
            foreach (var s in _sonBildirimler.StokSifirUrunler)
                sb.AppendLine($"   • {s}");

        sb.AppendLine();
        sb.AppendLine($"2) VADESİ GEÇMİŞ HAKEDİŞ ÖDEMELERİ ({_sonBildirimler.VadesiGecmisSiparisler.Count}):");
        if (_sonBildirimler.VadesiGecmisSiparisler.Count == 0)
            sb.AppendLine("   • Vadesi geçmiş ödeme bulunmuyor.");
        else
            foreach (var v in _sonBildirimler.VadesiGecmisSiparisler)
                sb.AppendLine($"   • {v}");

        sb.AppendLine();
        sb.AppendLine($"3) ZARAR RİSKLİ AKTİF KAMPANYALAR ({_sonBildirimler.ZararRiskliKampanyalar.Count}):");
        if (_sonBildirimler.ZararRiskliKampanyalar.Count == 0)
            sb.AppendLine("   • Zarar riskli kayıtlı kampanya bulunmuyor.");
        else
            foreach (var k in _sonBildirimler.ZararRiskliKampanyalar)
                sb.AppendLine($"   • {k}");

        using var form = new XtraForm
        {
            Text = $"Bildirim Merkezi ({_sonBildirimler.ToplamUyariSayisi} Uyarı)",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(640, 460),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var memo = new MemoEdit
        {
            Dock = DockStyle.Fill,
            Text = sb.ToString(),
            Font = new Font("Consolas", 9.5F),
            Properties = { ReadOnly = true, ScrollBars = ScrollBars.Vertical }
        };

        var altBar = new PanelControl { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(10, 6, 10, 6) };
        var btnKapat = new SimpleButton { Text = "Kapat", Dock = DockStyle.Right, Width = 100 };
        btnKapat.Click += (_, _) => form.Close();
        altBar.Controls.Add(btnKapat);

        form.Controls.Add(memo);
        form.Controls.Add(altBar);
        form.ShowDialog(this);
    }

    private async Task ModulAcAsync(string anahtar, string baslik)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            _aktifModulAnahtari = anahtar;
            _lblAktifModul.Caption = $"  {baslik}";

            if (!_moduller.TryGetValue(anahtar, out var kontrol))
            {
                kontrol = anahtar switch
                {
                    "dashboard" => new DashboardControl(),
                    "urunler" => new UrunlerControl(),
                    "setler" => new SetlerControl(),
                    "kampanyalar" => new KampanyalarControl(),
                    "hakedis" => new HakedisControl(),
                    "trendyol_api" => new TrendyolEntegrasyonControl(UstDurumRozetiniGuncelle),
                    "tarifeler" => new TarifeEditoruControl(),
                    "ai_ayarlar" => new YapayZekaVeAyarlarControl(),
                    _ => new DashboardControl()
                };

                kontrol.Dock = DockStyle.Fill;
                _moduller[anahtar] = kontrol;
                _icerikKonteyneri.Controls.Add(kontrol);
            }

            kontrol.BringToFront();

            if (kontrol is IVeriYenilenebilir yenilenebilir)
            {
                await yenilenebilir.VerileriYenileAsync();
            }

            UstDurumRozetiniGuncelle();
            await BildirimleriGuncelleAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"'{baslik}' ekranı yüklenirken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task AktifModuluYenileAsync()
    {
        if (!_moduller.TryGetValue(_aktifModulAnahtari, out var kontrol) || kontrol is not IVeriYenilenebilir yenilenebilir)
            return;

        try
        {
            Cursor = Cursors.WaitCursor;
            await yenilenebilir.VerileriYenileAsync();
            UstDurumRozetiniGuncelle();
            await BildirimleriGuncelleAsync();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Veriler yenilenirken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task RaporOnizleAsync()
    {
        try
        {
            Cursor = Cursors.WaitCursor;

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var ayar = await kapsam.AyarlarServisi.AktifAyarlariGetirAsync();
            var ozet = await kapsam.RaporServisi.DashboardOzetiGetirAsync(enKarliLimit: 100);
            var urunler = await kapsam.UrunServisi.TumunuGetirAsync();

            var tumUrunKarListesi = new List<UrunKarOzetDto>(urunler.Count);
            foreach (var u in urunler.Where(x => x.AktifMi))
            {
                var kirilim = await kapsam.KarServisi.HesaplaAsync(u);
                tumUrunKarListesi.Add(new UrunKarOzetDto
                {
                    UrunId = u.Id,
                    TrendyolSku = u.TrendyolSku,
                    Baslik = u.Baslik,
                    Kategori = u.Kategori,
                    SatisFiyati = u.SatisFiyati,
                    NetKar = kirilim.NetKar,
                    NetKarMarjiYuzde = kirilim.NetKarMarjiYuzde,
                    KargoOraniYuzde = kirilim.KargoOraniYuzde,
                    StokAdedi = u.StokAdedi
                });
            }

            tumUrunKarListesi = tumUrunKarListesi.OrderByDescending(x => x.NetKar).ToList();

            var rapor = new KarlilikRaporu(ayar.SirketAdi, ozet, tumUrunKarListesi);
            using var printTool = new ReportPrintTool(rapor);
            Cursor = Cursors.Default;
            printTool.ShowPreviewDialog();
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Rapor oluşturulurken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }
}
