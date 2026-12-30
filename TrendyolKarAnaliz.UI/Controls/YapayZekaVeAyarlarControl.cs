using System.Text.RegularExpressions;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using TrendyolKarAnaliz.Business.Exceptions;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Business.Services.AI;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.Entities.Enums;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Controls;

/// <summary>
/// Sol bölüm: Gemini AI Satıcı Asistanı (hızlı sorular, SEO başlık/açıklama ve serbest soru-cevap).
/// Sağ bölüm: Satıcı Profili Ayarları ve yerel appsettings.Local.json API Anahtarı yönetimi.
/// </summary>
public class YapayZekaVeAyarlarControl : XtraUserControl, IVeriYenilenebilir
{
    // AI Asistan Kontrolleri
    private readonly LookUpEdit _lkpSeoUrun = new() { Dock = DockStyle.Fill };
    private readonly TextEdit _txtSoru = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnSor;
    private readonly MemoEdit _memoCevap = new() { Dock = DockStyle.Fill };

    // Satıcı Ayarları Kontrolleri
    private readonly TextEdit _txtSirketAdi = new() { Dock = DockStyle.Fill };
    private readonly ComboBoxEdit _cmbSeviye = new() { Dock = DockStyle.Fill };
    private readonly CheckEdit _chkKadinGirisimci = new() { Text = "Kadın Girişimci Desteği Aktif", Dock = DockStyle.Fill };
    private readonly CheckEdit _chkLokasyonBazli = new() { Text = "Lokasyon Bazlı Satıcı İndirimi Aktif", Dock = DockStyle.Fill };
    private readonly ComboBoxEdit _cmbVarsayilanKargo = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnPlatformBedeli = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnKdvMahs = new() { Dock = DockStyle.Fill };
    private readonly SpinEdit _spnIadeRiski = new() { Dock = DockStyle.Fill };

    // API Anahtarı Kontrolleri
    private readonly LabelControl _lblApiDurum = new() { Dock = DockStyle.Top };
    private readonly TextEdit _txtApiKey = new() { Dock = DockStyle.Fill };

    private List<Urun> _urunler = [];

    public YapayZekaVeAyarlarControl()
    {
        Padding = new Padding(4);

        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = true,
            SplitterPosition = 660
        };

        // --- SOL: GEMİNİ AI SATICI ASİSTANI ---
        var grpAi = new GroupControl
        {
            Text = "Gemini 3.5 Flash Lite — Yapay Zeka Satıcı & SEO Asistanı",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };
        UiYardimcisi.GrupBaslikAyarla(grpAi);

        var hizliPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 120,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(0, 2, 0, 6)
        };
        hizliPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
        hizliPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
        hizliPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        hizliPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
        hizliPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));

        var btnHizli1 = HizliSoruButonu(
            "En düşük marjlı ürünlerim hangileri ve ne yapmalıyım?",
            async () => await AsistanaSorAsync("En düşük marjlı ürünlerim hangileri ve kârlılığı artırmak için somut olarak ne yapmalıyım?"));

        var btnHizli2 = HizliSoruButonu(
            "En kârlı kategorim için kampanya stratejisi öner",
            async () => await AsistanaSorAsync("En kârlı kategorim ve ürünlerim için hangi Trendyol kampanya tipini (Ortak Finansman, Komisyon İndirimli, Kupon, Sepet Büyütme) önerirsin?"));

        var btnHizli3 = HizliSoruButonu(
            "SEO Başlık & Açıklama Öner",
            async () =>
            {
                var urun = _urunler.FirstOrDefault(u => _lkpSeoUrun.EditValue is int id && u.Id == id)
                           ?? _urunler.FirstOrDefault();
                var urunBilgi = urun is not null ? $"[{urun.TrendyolSku}] {urun.Baslik} ({urun.Kategori})" : "en kârlı ürün";
                await AsistanaSorAsync(
                    $"'{urunBilgi}' ürünü için Trendyol arama algoritmasına uygun, yüksek dönüşümlü 3 alternatif SEO ürün başlığı ve 5 maddelik ikna edici ürün açıklaması yaz.");
            });
        btnHizli3.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
        btnHizli3.Margin = new Padding(6, 3, 0, 3);

        _lkpSeoUrun.Margin = new Padding(0, 5, 4, 5);

        hizliPanel.Controls.Add(btnHizli1, 0, 0);
        hizliPanel.SetColumnSpan(btnHizli1, 2);

        hizliPanel.Controls.Add(btnHizli2, 0, 1);
        hizliPanel.SetColumnSpan(btnHizli2, 2);

        hizliPanel.Controls.Add(_lkpSeoUrun, 0, 2);
        hizliPanel.Controls.Add(btnHizli3, 1, 2);

        // Serbest soru çubuğu
        var soruBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 38,
            ColumnCount = 2,
            Padding = new Padding(0, 2, 0, 4)
        };
        soruBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        soruBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));

        _txtSoru.Properties.NullValuePrompt = "Mağazanız hakkında finansal analiz, set veya SEO sorunuzu yazın...";
        _txtSoru.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await AsistanaSorAsync(_txtSoru.Text);
            }
        };

        _btnSor = new SimpleButton { Text = "Asistana Sor", Dock = DockStyle.Fill };
        _btnSor.Appearance.BackColor = UiYardimcisi.RenkMor;
        _btnSor.Appearance.ForeColor = Color.White;
        _btnSor.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _btnSor.Appearance.Options.UseBackColor = true;
        _btnSor.Appearance.Options.UseForeColor = true;
        _btnSor.Appearance.Options.UseFont = true;
        _btnSor.Click += async (_, _) => await AsistanaSorAsync(_txtSoru.Text);

        soruBar.Controls.Add(_txtSoru, 0, 0);
        soruBar.Controls.Add(_btnSor, 1, 0);

        _memoCevap.Properties.ReadOnly = true;
        _memoCevap.Properties.WordWrap = true;
        _memoCevap.Properties.ScrollBars = ScrollBars.Vertical;
        _memoCevap.Properties.Appearance.Font = new Font("Segoe UI", 9.5F);
        _memoCevap.Properties.Appearance.Options.UseFont = true;
        _memoCevap.Properties.NullValuePrompt =
            $"Yapay zeka yanıtları burada görüntülenecektir.{Environment.NewLine}Not: Sağ panelden Gemini API anahtarınızı yerel appsettings.Local.json dosyasına kaydedebilirsiniz.";

        grpAi.Controls.Add(_memoCevap);
        grpAi.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
        grpAi.Controls.Add(soruBar);
        grpAi.Controls.Add(hizliPanel);
        split.Panel1.Controls.Add(grpAi);

        // --- SAĞ: SATICI AYARLARI + GEMİNİ API ANAHTARI ---
        var sagScroll = new XtraScrollableControl { Dock = DockStyle.Fill };
        var sagStack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Padding = new Padding(4)
        };
        sagStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var grpSatici = new GroupControl
        {
            Text = "Satıcı Profili & Kâr Hesaplama Ayarları",
            Dock = DockStyle.Top,
            Height = 370,
            Padding = new Padding(10)
        };
        UiYardimcisi.GrupBaslikAyarla(grpSatici);

        var ayarTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 8
        };
        ayarTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165f));
        ayarTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (var i = 0; i < 8; i++)
            ayarTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));

        _chkKadinGirisimci.Properties.AutoWidth = false;
        _chkKadinGirisimci.Properties.Caption = "Kadın Girişimci Desteği Aktif";
        _chkKadinGirisimci.Margin = new Padding(3, 4, 3, 4);

        _chkLokasyonBazli.Properties.AutoWidth = false;
        _chkLokasyonBazli.Properties.Caption = "Lokasyon Bazlı Satıcı İndirimi Aktif";
        _chkLokasyonBazli.Margin = new Padding(3, 4, 3, 4);

        _cmbSeviye.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbSeviye.Properties.Items.AddRange([SaticiSeviyesi.Seviye3, SaticiSeviyesi.Seviye4, SaticiSeviyesi.Seviye5]);
        _cmbVarsayilanKargo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;

        SpinHazirla(_spnPlatformBedeli, 0m, 1000m);
        SpinHazirla(_spnKdvMahs, 0m, 100m);
        SpinHazirla(_spnIadeRiski, 0m, 100m);

        SatirEkle(ayarTable, 0, "Şirket / Mağaza Adı:", _txtSirketAdi);
        SatirEkle(ayarTable, 1, "Satıcı Seviyesi:", _cmbSeviye);
        ayarTable.Controls.Add(_chkKadinGirisimci, 0, 2);
        ayarTable.SetColumnSpan(_chkKadinGirisimci, 2);
        ayarTable.Controls.Add(_chkLokasyonBazli, 0, 3);
        ayarTable.SetColumnSpan(_chkLokasyonBazli, 2);
        SatirEkle(ayarTable, 4, "Varsayılan Kargo:", _cmbVarsayilanKargo);
        SatirEkle(ayarTable, 5, "Platform Bedeli (₺):", _spnPlatformBedeli);
        SatirEkle(ayarTable, 6, "KDV Mahsuplaşma (%):", _spnKdvMahs);
        SatirEkle(ayarTable, 7, "İade Riski Oranı (%):", _spnIadeRiski);

        var btnAyarKaydet = new SimpleButton
        {
            Text = "Satıcı Ayarlarını Kaydet",
            Dock = DockStyle.Bottom,
            Height = 36
        };
        btnAyarKaydet.Appearance.BackColor = UiYardimcisi.RenkMavi;
        btnAyarKaydet.Appearance.ForeColor = Color.White;
        btnAyarKaydet.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnAyarKaydet.Appearance.Options.UseBackColor = true;
        btnAyarKaydet.Appearance.Options.UseForeColor = true;
        btnAyarKaydet.Appearance.Options.UseFont = true;
        btnAyarKaydet.Click += async (_, _) => await SaticiAyarlariniKaydetAsync();

        grpSatici.Controls.Add(ayarTable);
        grpSatici.Controls.Add(btnAyarKaydet);

        // API Key Grubu
        var grpApi = new GroupControl
        {
            Text = "Gemini API Yapılandırması (appsettings.Local.json)",
            Dock = DockStyle.Top,
            Height = 195,
            Padding = new Padding(10)
        };

        _lblApiDurum.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _lblApiDurum.Padding = new Padding(0, 0, 0, 6);
        _lblApiDurum.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _lblApiDurum.Appearance.Options.UseFont = true;

        var lblAciklama = new LabelControl
        {
            Text = "API anahtarı yalnızca .gitignore kapsamındaki yerel appsettings.Local.json dosyasına kaydedilir; kaynak koda yazılmaz.",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Padding = new Padding(0, 0, 0, 8),
            Appearance = { ForeColor = Color.FromArgb(100, 116, 139), Options = { UseForeColor = true } }
        };

        _txtApiKey.Properties.UseSystemPasswordChar = true;
        _txtApiKey.Properties.NullValuePrompt = "AIza... Gemini API anahtarınızı girin";

        var btnApiKaydet = new SimpleButton
        {
            Text = "API Anahtarını Yerel Dosyaya Kaydet",
            Dock = DockStyle.Bottom,
            Height = 34
        };
        btnApiKaydet.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnApiKaydet.Appearance.ForeColor = Color.White;
        btnApiKaydet.Appearance.Options.UseBackColor = true;
        btnApiKaydet.Appearance.Options.UseForeColor = true;
        btnApiKaydet.Click += (_, _) => ApiAnahtariniKaydet();

        grpApi.Controls.Add(_txtApiKey);
        grpApi.Controls.Add(lblAciklama);
        grpApi.Controls.Add(_lblApiDurum);
        grpApi.Controls.Add(btnApiKaydet);

        sagStack.Controls.Add(grpSatici, 0, 0);
        sagStack.Controls.Add(grpApi, 0, 1);
        sagScroll.Controls.Add(sagStack);
        split.Panel2.Controls.Add(sagScroll);

        Controls.Add(split);
    }

    public async Task VerileriYenileAsync()
    {
        await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
        var ayar = await kapsam.AyarlarServisi.AktifAyarlariGetirAsync();
        var firmalar = await kapsam.AyarlarServisi.KargoFirmalariniGetirAsync();
        _urunler = await kapsam.UrunServisi.TumunuGetirAsync();

        _lkpSeoUrun.Properties.DataSource = null;
        _lkpSeoUrun.Properties.ValueMember = nameof(Urun.Id);
        _lkpSeoUrun.Properties.DisplayMember = nameof(Urun.Baslik);
        _lkpSeoUrun.Properties.NullText = "SEO için ürün seçin...";
        _lkpSeoUrun.Properties.BestFitMode = BestFitMode.BestFitResizePopup;
        _lkpSeoUrun.Properties.Columns.Clear();
        _lkpSeoUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.TrendyolSku), "SKU", 110));
        _lkpSeoUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(Urun.Baslik), "Ürün", 260));
        _lkpSeoUrun.Properties.DataSource = _urunler;
        _lkpSeoUrun.Properties.ForceInitialize();

        if (_urunler.Count > 0)
        {
            var gecerliSecimVar = _lkpSeoUrun.EditValue is int seciliId && _urunler.Any(u => u.Id == seciliId);
            if (!gecerliSecimVar)
            {
                _lkpSeoUrun.ItemIndex = 0;
                _lkpSeoUrun.EditValue = _urunler[0].Id;
            }
        }
        else
        {
            _lkpSeoUrun.EditValue = null;
        }

        _txtSirketAdi.Text = ayar.SirketAdi;
        _cmbSeviye.SelectedItem = ayar.SaticiSeviyesi;
        _chkKadinGirisimci.Checked = ayar.KadinGirisimciMi;
        _chkLokasyonBazli.Checked = ayar.LokasyonBazliMi;

        _cmbVarsayilanKargo.Properties.Items.Clear();
        _cmbVarsayilanKargo.Properties.Items.AddRange(firmalar);
        _cmbVarsayilanKargo.Text = ayar.VarsayilanKargoFirmasi;

        _spnPlatformBedeli.Value = ayar.PlatformHizmetBedeli;
        _spnKdvMahs.Value = ayar.KdvMahsuplasmaOrani;
        _spnIadeRiski.Value = ayar.IadeRiskiOrani;

        ApiDurumunuGuncelle();
    }

    private void ApiDurumunuGuncelle()
    {
        var (tanimli, kaynak) = GeminiYapayZekaServisi.ApiAnahtariDurumunuGetir();
        _lblApiDurum.Text = tanimli
            ? $"Durum: API Anahtarı Aktif ({kaynak})"
            : "Durum: API Anahtarı Tanımlı Değil";
        _lblApiDurum.Appearance.ForeColor = tanimli ? UiYardimcisi.RenkYesil : UiYardimcisi.RenkTuruncu;
        _lblApiDurum.Appearance.Options.UseForeColor = true;
    }

    private async Task AsistanaSorAsync(string soru)
    {
        if (string.IsNullOrWhiteSpace(soru))
        {
            UiYardimcisi.UyariGoster("Lütfen asistana sormak istediğiniz soruyu yazın.");
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _btnSor.Enabled = false;
            _txtSoru.Text = soru;
            _memoCevap.Text = "Gemini 3.5 Flash Lite mağaza verilerinizi analiz ediyor, lütfen bekleyin...";
            _memoCevap.SelectionStart = 0;
            _memoCevap.SelectionLength = 0;

            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var ozet = await kapsam.RaporServisi.DashboardOzetiGetirAsync();
            var urunler = await kapsam.UrunServisi.TumunuGetirAsync();

            var yanit = await kapsam.YapayZekaServisi.SaticiAsistaniSorAsync(soru, ozet, urunler);
            _memoCevap.Text = MarkdowniDuzMetneCevir(yanit);
            _memoCevap.SelectionStart = 0;
            _memoCevap.SelectionLength = 0;
            _memoCevap.ScrollToCaret();
        }
        catch (YapayZekaServisException ex)
        {
            _memoCevap.Text = ex.Message;
            _memoCevap.SelectionStart = 0;
            _memoCevap.SelectionLength = 0;
            UiYardimcisi.UyariGoster(ex.Message, "Gemini AI Uyarısı");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Asistan yanıtı alınırken hata oluştu:\n{ex.Message}");
        }
        finally
        {
            _btnSor.Enabled = true;
            Cursor = Cursors.Default;
            _memoCevap.SelectionStart = 0;
            _memoCevap.SelectionLength = 0;
            if (IsHandleCreated)
            {
                BeginInvoke(() =>
                {
                    _memoCevap.SelectionStart = 0;
                    _memoCevap.SelectionLength = 0;
                });
            }
        }
    }

    private async Task SaticiAyarlariniKaydetAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            var ayar = new SaticiAyarlari
            {
                SirketAdi = _txtSirketAdi.Text,
                SaticiSeviyesi = _cmbSeviye.SelectedItem is SaticiSeviyesi s ? s : SaticiSeviyesi.Seviye3,
                KadinGirisimciMi = _chkKadinGirisimci.Checked,
                LokasyonBazliMi = _chkLokasyonBazli.Checked,
                VarsayilanKargoFirmasi = _cmbVarsayilanKargo.Text,
                PlatformHizmetBedeli = _spnPlatformBedeli.Value,
                KdvMahsuplasmaOrani = _spnKdvMahs.Value,
                IadeRiskiOrani = _spnIadeRiski.Value
            };

            await kapsam.AyarlarServisi.AyarlariKaydetAsync(ayar);
            UiYardimcisi.BilgiGoster("Satıcı profili ve kâr hesaplama ayarları kaydedildi.");
        }
        catch (ArgumentException ex)
        {
            UiYardimcisi.UyariGoster($"Doğrulama Hatası:\n{ex.Message}", "Geçersiz Ayar");
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Ayarlar kaydedilemedi:\n{ex.Message}");
        }
    }

    private void ApiAnahtariniKaydet()
    {
        try
        {
            var dosyaYolu = GeminiYapayZekaServisi.YerelApiAnahtariniKaydet(_txtApiKey.Text);
            _txtApiKey.Text = string.Empty;
            ApiDurumunuGuncelle();
            UiYardimcisi.BilgiGoster(
                $"Gemini API anahtarı yerel yapılandırma dosyasına güvenli şekilde kaydedildi:\n{dosyaYolu}",
                "API Anahtarı Kaydedildi");
        }
        catch (Exception ex)
        {
            UiYardimcisi.UyariGoster($"API anahtarı kaydedilemedi:\n{ex.Message}");
        }
    }

    private static SimpleButton HizliSoruButonu(string metin, Action onClick)
    {
        var btn = new SimpleButton
        {
            Text = metin,
            Dock = DockStyle.Fill,
            Height = 30
        };
        btn.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Near;
        btn.Appearance.TextOptions.HotkeyPrefix = DevExpress.Utils.HKeyPrefix.None;
        btn.Appearance.Options.UseTextOptions = true;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static string MarkdowniDuzMetneCevir(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin))
            return string.Empty;

        var satirlar = metin
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Split('\n');

        var sonuc = new List<string>(satirlar.Length + 8);

        foreach (var hamSatir in satirlar)
        {
            var kirpilmis = hamSatir.Trim();

            // Yatay ayırıcı çizgileri (---, ***, ___) temizle
            if (Regex.IsMatch(kirpilmis, @"^([-*_])\1{2,}$"))
            {
                if (sonuc.Count > 0 && !string.IsNullOrEmpty(sonuc[^1]))
                    sonuc.Add(string.Empty);
                continue;
            }

            // Markdown başlıkları (#, ##, ### ...)
            var baslikEslesme = Regex.Match(kirpilmis, @"^#{1,6}\s+(.+)$");
            if (baslikEslesme.Success)
            {
                var baslik = SatirIciMarkdownTemizle(baslikEslesme.Groups[1].Value).Trim();
                if (sonuc.Count > 0 && !string.IsNullOrEmpty(sonuc[^1]))
                    sonuc.Add(string.Empty);
                sonuc.Add(baslik);
                sonuc.Add(string.Empty);
                continue;
            }

            // Madde işaretleri (*, -, +) -> "• "
            var maddeEslesme = Regex.Match(hamSatir, @"^(\s*)[*\-+]\s+(.+)$");
            if (maddeEslesme.Success)
            {
                var girinti = maddeEslesme.Groups[1].Value.Length >= 2 ? "  " : string.Empty;
                var icerik = SatirIciMarkdownTemizle(maddeEslesme.Groups[2].Value).Trim();
                sonuc.Add($"{girinti}• {icerik}");
                continue;
            }

            // Boş satır (arka arkaya birden fazla boş satır biriktirme)
            if (string.IsNullOrEmpty(kirpilmis))
            {
                if (sonuc.Count > 0 && !string.IsNullOrEmpty(sonuc[^1]))
                    sonuc.Add(string.Empty);
                continue;
            }

            sonuc.Add(SatirIciMarkdownTemizle(hamSatir).TrimEnd());
        }

        while (sonuc.Count > 0 && string.IsNullOrEmpty(sonuc[^1]))
            sonuc.RemoveAt(sonuc.Count - 1);

        return string.Join(Environment.NewLine, sonuc);
    }

    private static string SatirIciMarkdownTemizle(string satir)
    {
        var temiz = Regex.Replace(satir, @"\*\*(.+?)\*\*", "$1");
        temiz = Regex.Replace(temiz, @"__(.+?)__", "$1");
        temiz = Regex.Replace(temiz, @"`([^`]+)`", "$1");
        temiz = Regex.Replace(temiz, @"(?<!\w)\*([^\*\r\n]+?)\*(?!\w)", "$1");
        temiz = temiz.Replace("**", string.Empty);
        return temiz;
    }

    private static void SpinHazirla(SpinEdit spn, decimal min, decimal max)
    {
        spn.Properties.MinValue = min;
        spn.Properties.MaxValue = max;
        spn.Properties.EditMask = "n2";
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
}
