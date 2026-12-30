using System.Text;
using DevExpress.Utils;
using DevExpress.Utils.Svg;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraReports.UI;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.UI.Controls;
using TrendyolKarAnaliz.UI.Helpers;
using TrendyolKarAnaliz.UI.Reports;

namespace TrendyolKarAnaliz.UI;

/// <summary>
/// Koyu SaaS temalı (#FF6000 aksanlı), 8 modüllü, sabit görünür üst araç çubuklu,
/// canlı/demo mod rozetli ve bildirim zilli ana uygulama penceresi.
/// </summary>
public class MainForm : XtraForm
{
    private readonly AccordionControl _accordion;
    private readonly Panel _icerikKonteyneri;
    private readonly LabelControl _lblAktifModul;
    private readonly PanelControl _pnlModRozeti;
    private readonly LabelControl _lblModRozeti;
    private readonly SimpleButton _btnBildirimler;

    private readonly Dictionary<string, XtraUserControl> _moduller = new();
    private string _aktifModulAnahtari = "dashboard";
    private BildirimOzetDto _sonBildirimler = new();

    public MainForm()
    {
        Text = "Trendyol Satıcı Kâr Analizi, Kampanya Simülasyonu & AI Asistan";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1440, 860);
        MinimumSize = new Size(1280, 760);
        WindowState = FormWindowState.Maximized;

        // 1. SABİT YÜKSEKLİKLİ, YÜKSEK KONTRASTLI ÜST ARAÇ ÇUBUĞU (Her zaman görünür)
        var ustHeaderKapsayici = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(31, 34, 42)
        };

        var altTuruncuSerit = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 2,
            BackColor = UiYardimcisi.RenkTrendyolTuruncu
        };

        var ustBarIcerik = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 8),
            BackColor = Color.Transparent
        };

        _lblAktifModul = new LabelControl
        {
            Text = "Dashboard (Özet & Grafikler)",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance =
            {
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = UiYardimcisi.RenkMetinAna,
                TextOptions =
                {
                    VAlignment = VertAlignment.Center,
                    Trimming = Trimming.EllipsisCharacter,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };

        var sagAksiyonBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0),
            Padding = new Padding(0, 1, 0, 0)
        };

        // Aktif Mod Rozeti (🟢 CANLI TRENDYOL API / 🟠 DEMO MODU) — 1366px'te dahi kırpılmaz
        _pnlModRozeti = new PanelControl
        {
            Width = 208,
            Height = 34,
            Padding = new Padding(6, 0, 6, 0),
            Margin = new Padding(0, 0, 6, 0),
            BorderStyle = BorderStyles.Simple,
            Appearance =
            {
                BackColor = UiYardimcisi.RenkTuruncuZemin,
                BorderColor = UiYardimcisi.RenkTrendyolTuruncu,
                Options = { UseBackColor = true, UseBorderColor = true }
            }
        };
        _lblModRozeti = new LabelControl
        {
            Text = "🟠 DEMO MODU",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Appearance =
            {
                Font = new Font("Segoe UI", 8.6F, FontStyle.Bold),
                ForeColor = UiYardimcisi.RenkTuruncuMetin,
                TextOptions =
                {
                    HAlignment = HorzAlignment.Center,
                    VAlignment = VertAlignment.Center,
                    HotkeyPrefix = HKeyPrefix.None
                },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };
        _pnlModRozeti.Controls.Add(_lblModRozeti);

        // Bildirim Zili Butonu
        _btnBildirimler = UstBarButonOlustur(
            "Bildirimler (0)",
            136,
            Color.FromArgb(48, 52, 64),
            IkonYardimcisi.Bildirim(false));
        _btnBildirimler.Click += (_, _) => BildirimPenceresiAc();

        // PDF / Yazdırılabilir Rapor (XtraReport) Butonu
        var btnRapor = UstBarButonOlustur(
            "PDF / Rapor (XtraReport)",
            216,
            UiYardimcisi.RenkTrendyolTuruncu,
            IkonYardimcisi.Rapor());
        btnRapor.Click += async (_, _) => await RaporOnizleAsync();

        // Verileri Yenile Butonu
        var btnYenile = UstBarButonOlustur(
            "Verileri Yenile",
            128,
            Color.FromArgb(48, 52, 64),
            IkonYardimcisi.Yenile(),
            sagBosluk: 0);
        btnYenile.Click += async (_, _) => await AktifModuluYenileAsync();

        sagAksiyonBar.Controls.AddRange([_pnlModRozeti, _btnBildirimler, btnRapor, btnYenile]);

        ustBarIcerik.Controls.Add(_lblAktifModul);
        ustBarIcerik.Controls.Add(sagAksiyonBar);
        ustHeaderKapsayici.Controls.Add(ustBarIcerik);
        ustHeaderKapsayici.Controls.Add(altTuruncuSerit);

        // 2. SOL GEZİNME MENÜSÜ (3 Grup / 8 Modül + Vektör İkonlar)
        var solMenuPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 248,
            BackColor = Color.FromArgb(26, 28, 34)
        };

        var markaBaslik = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.FromArgb(22, 24, 30),
            Padding = new Padding(14, 8, 12, 8)
        };
        var markaAltSerit = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 2,
            BackColor = UiYardimcisi.RenkTrendyolTuruncu
        };
        var lblMarka = new LabelControl
        {
            Text = "TRENDYOL KÂR ANALİZ",
            Dock = DockStyle.Top,
            Appearance =
            {
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = UiYardimcisi.RenkTrendyolTuruncu,
                TextOptions = { HotkeyPrefix = HKeyPrefix.None },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };
        var lblMarkaAlt = new LabelControl
        {
            Text = "Satıcı Finans, Kampanya & AI Suite",
            Dock = DockStyle.Bottom,
            Appearance =
            {
                Font = new Font("Segoe UI", 8F),
                ForeColor = UiYardimcisi.RenkMetinIkincil,
                TextOptions = { HotkeyPrefix = HKeyPrefix.None },
                Options = { UseFont = true, UseForeColor = true, UseTextOptions = true }
            }
        };
        markaBaslik.Controls.Add(lblMarkaAlt);
        markaBaslik.Controls.Add(lblMarka);
        markaBaslik.Controls.Add(markaAltSerit);

        _accordion = new AccordionControl
        {
            Dock = DockStyle.Fill,
            ScrollBarMode = ScrollBarMode.Auto,
            AllowItemSelection = true
        };
        _accordion.Appearance.Group.Normal.ForeColor = UiYardimcisi.RenkTrendyolTuruncu;
        _accordion.Appearance.Group.Normal.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        _accordion.Appearance.Group.Normal.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _accordion.Appearance.Group.Normal.Options.UseForeColor = true;
        _accordion.Appearance.Group.Normal.Options.UseFont = true;
        _accordion.Appearance.Group.Normal.Options.UseTextOptions = true;

        _accordion.Appearance.Item.Normal.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _accordion.Appearance.Item.Normal.Options.UseTextOptions = true;
        _accordion.Appearance.Item.Hovered.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _accordion.Appearance.Item.Hovered.Options.UseTextOptions = true;
        _accordion.Appearance.Item.Pressed.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        _accordion.Appearance.Item.Pressed.Options.UseTextOptions = true;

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

        solMenuPanel.Controls.Add(_accordion);
        solMenuPanel.Controls.Add(markaBaslik);

        // 3. SAĞ ANA İÇERİK KONTEYNERİ (Üstte Sabit Header Bar + Altta Aktif Ekran)
        _icerikKonteyneri = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6)
        };

        var sagGovde = new Panel { Dock = DockStyle.Fill };
        sagGovde.Controls.Add(_icerikKonteyneri);
        sagGovde.Controls.Add(ustHeaderKapsayici);

        Controls.Add(sagGovde);
        Controls.Add(solMenuPanel);

        Shown += async (_, _) =>
        {
            UstDurumRozetiniGuncelle();
            await ModulAcAsync("dashboard", "Dashboard (Özet & Grafikler)");
        };
    }

    private static SimpleButton UstBarButonOlustur(string text, int genislik, Color arkaPlan, SvgImage ikon, int sagBosluk = 6)
    {
        var btn = new SimpleButton
        {
            Text = text,
            Width = genislik,
            Height = 34,
            Margin = new Padding(0, 0, sagBosluk, 0)
        };
        btn.ImageOptions.SvgImage = ikon;
        btn.ImageOptions.SvgImageSize = new Size(15, 15);
        btn.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
        btn.ImageOptions.ImageToTextIndent = 6;
        btn.Appearance.BackColor = arkaPlan;
        btn.Appearance.ForeColor = Color.White;
        btn.Appearance.Font = new Font("Segoe UI", 8.6F, FontStyle.Bold);
        btn.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        btn.Appearance.Options.UseBackColor = true;
        btn.Appearance.Options.UseForeColor = true;
        btn.Appearance.Options.UseFont = true;
        btn.Appearance.Options.UseTextOptions = true;
        return btn;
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
    /// Üst çubuktaki CANLI TRENDYOL API / DEMO MODU rozetini yerel yapılandırmadan anlık günceller.
    /// </summary>
    public void UstDurumRozetiniGuncelle()
    {
        var cfg = YerelYapilandirmaServisi.Yukle();
        if (cfg.CanliApiModu && YerelYapilandirmaServisi.TrendyolKimlikBilgileriTamMi(cfg))
        {
            _lblModRozeti.Text = "🟢 CANLI TRENDYOL API";
            _lblModRozeti.Appearance.ForeColor = UiYardimcisi.RenkYesilMetin;
            _pnlModRozeti.Appearance.BackColor = UiYardimcisi.RenkYesilZemin;
            _pnlModRozeti.Appearance.BorderColor = UiYardimcisi.RenkYesil;
        }
        else
        {
            _lblModRozeti.Text = "🟠 DEMO MODU";
            _lblModRozeti.Appearance.ForeColor = UiYardimcisi.RenkTuruncuMetin;
            _pnlModRozeti.Appearance.BackColor = UiYardimcisi.RenkTuruncuZemin;
            _pnlModRozeti.Appearance.BorderColor = UiYardimcisi.RenkTrendyolTuruncu;
        }
        _lblModRozeti.Appearance.Options.UseForeColor = true;
        _pnlModRozeti.Appearance.Options.UseBackColor = true;
        _pnlModRozeti.Appearance.Options.UseBorderColor = true;
    }

    private async Task BildirimleriGuncelleAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            _sonBildirimler = await kapsam.RaporServisi.BildirimOzetiGetirAsync();
            var toplam = _sonBildirimler.ToplamUyariSayisi;

            _btnBildirimler.Text = $"Bildirimler ({toplam})";
            _btnBildirimler.ImageOptions.SvgImage = IkonYardimcisi.Bildirim(toplam > 0);
            _btnBildirimler.Appearance.BackColor = toplam > 0
                ? Color.FromArgb(127, 29, 29)
                : Color.FromArgb(48, 52, 64);
            _btnBildirimler.Appearance.Options.UseBackColor = true;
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
        {
            foreach (var s in _sonBildirimler.StokSifirUrunler)
                sb.AppendLine($"   • {s}");
            sb.AppendLine("   (Not: Trendyol Product v2 stoksuz onaylı ürünleri de getirir; isterseniz Trendyol API ekranından");
            sb.AppendLine("    'Yalnızca stokta olan onaylı ürünleri çek' seçeneğini kullanabilir veya stok güncelleyebilirsiniz.)");
        }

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
            _lblAktifModul.Text = baslik;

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
