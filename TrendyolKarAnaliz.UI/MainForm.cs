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
/// DevExpress FluentDesignForm + AccordionControl tabanlı 6 modüllü ana uygulama penceresi.
/// </summary>
public class MainForm : FluentDesignForm
{
    private readonly AccordionControl _accordion;
    private readonly FluentDesignFormControl _ustBar;
    private readonly FluentDesignFormContainer _icerikKonteyneri;
    private readonly BarStaticItem _lblAktifModul;

    private readonly Dictionary<string, XtraUserControl> _moduller = new();
    private string _aktifModulAnahtari = "dashboard";

    public MainForm()
    {
        Text = "Trendyol Satıcı Kâr Analizi, Kampanya Simülasyonu & AI Asistan";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1380, 840);
        MinimumSize = new Size(1120, 680);

        _ustBar = new FluentDesignFormControl
        {
            Dock = DockStyle.Top,
            FluentDesignForm = this
        };

        var barManager = new BarManager { Form = this };
        _ustBar.Manager = barManager;

        _lblAktifModul = new BarStaticItem
        {
            Caption = "Dashboard (Özet & Grafikler)",
            Alignment = BarItemLinkAlignment.Left
        };
        _lblAktifModul.Appearance.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _lblAktifModul.Appearance.Options.UseFont = true;

        var btnRapor = new BarButtonItem(barManager, "PDF / Yazdırılabilir Rapor (XtraReport)")
        {
            Alignment = BarItemLinkAlignment.Right,
            PaintStyle = BarItemPaintStyle.Caption
        };
        btnRapor.ItemClick += async (_, _) => await RaporOnizleAsync();

        var btnYenile = new BarButtonItem(barManager, "Verileri Yenile")
        {
            Alignment = BarItemLinkAlignment.Right,
            PaintStyle = BarItemPaintStyle.Caption
        };
        btnYenile.ItemClick += async (_, _) => await AktifModuluYenileAsync();

        barManager.Items.AddRange([_lblAktifModul, btnRapor, btnYenile]);
        _ustBar.Items.AddRange([_lblAktifModul, btnRapor, btnYenile]);

        _accordion = new AccordionControl
        {
            Dock = DockStyle.Left,
            Width = 250,
            ScrollBarMode = ScrollBarMode.Auto,
            AllowItemSelection = true
        };

        var grpAna = new AccordionControlElement
        {
            Text = "ANALİZ & YÖNETİM MODÜLLERİ",
            Style = ElementStyle.Group,
            Expanded = true
        };

        var elDashboard = MenuElemaniOlustur("Dashboard (Özet & Grafikler)", "dashboard");
        var elUrunler = MenuElemaniOlustur("Ürünler & Kâr Simülatörü", "urunler");
        var elSetler = MenuElemaniOlustur("Set (Bundling) Yönetimi", "setler");
        var elKampanyalar = MenuElemaniOlustur("Kampanya Simülatörü", "kampanyalar");
        var elHakedis = MenuElemaniOlustur("Sipariş & Hakediş Mutabakatı", "hakedis");
        var elAiAyarlar = MenuElemaniOlustur("AI Satıcı Asistanı & Ayarlar", "ai_ayarlar");

        grpAna.Elements.AddRange([elDashboard, elUrunler, elSetler, elKampanyalar, elHakedis, elAiAyarlar]);
        _accordion.Elements.Add(grpAna);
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

        Shown += async (_, _) => await ModulAcAsync("dashboard", "Dashboard (Özet & Grafikler)");
    }

    private static AccordionControlElement MenuElemaniOlustur(string text, string tag)
    {
        return new AccordionControlElement
        {
            Text = text,
            Tag = tag,
            Style = ElementStyle.Item,
            Height = 38
        };
    }

    private async Task ModulAcAsync(string anahtar, string baslik)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            _aktifModulAnahtari = anahtar;
            _lblAktifModul.Caption = baslik;

            if (!_moduller.TryGetValue(anahtar, out var kontrol))
            {
                kontrol = anahtar switch
                {
                    "dashboard" => new DashboardControl(),
                    "urunler" => new UrunlerControl(),
                    "setler" => new SetlerControl(),
                    "kampanyalar" => new KampanyalarControl(),
                    "hakedis" => new HakedisControl(),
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
