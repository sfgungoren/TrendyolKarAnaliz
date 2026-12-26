using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using TrendyolKarAnaliz.Business.DTOs;
using TrendyolKarAnaliz.Business.Services;
using TrendyolKarAnaliz.Entities.Entities;
using TrendyolKarAnaliz.UI.Helpers;

namespace TrendyolKarAnaliz.UI.Forms;

/// <summary>
/// Tekil sipariş için manuel ödeme mutabakatı ve sapma (₺ / %) hesaplama modal penceresi.
/// </summary>
public class MutabakatForm : XtraForm
{
    private readonly SiparisHakedis _siparis;
    private readonly SpinEdit _spnGerceklesen = new() { Dock = DockStyle.Fill };
    private readonly DateEdit _dtOdemeTarihi = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _lblSapmaOnizleme = new() { Dock = DockStyle.Fill };

    public HakedisMutabakatSonucDto? Sonuc { get; private set; }

    public MutabakatForm(SiparisHakedis siparis)
    {
        _siparis = siparis ?? throw new ArgumentNullException(nameof(siparis));

        Text = $"Ödeme Mutabakatı — {siparis.TrendyolSiparisNo}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Size = new Size(460, 285);

        _spnGerceklesen.Properties.MinValue = -100_000m;
        _spnGerceklesen.Properties.MaxValue = 1_000_000m;
        _spnGerceklesen.Properties.EditMask = "n2";
        _spnGerceklesen.Properties.MaskSettings.UseMaskAsDisplayFormat = true;
        _spnGerceklesen.Value = siparis.GerceklesenHakedisTutari ?? siparis.BeklenenHakedisTutari;
        _spnGerceklesen.EditValueChanged += (_, _) => SapmaOnizle();

        _dtOdemeTarihi.DateTime = siparis.OdemeTarihi ?? DateTime.Today;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(14)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        table.Controls.Add(new LabelControl { Text = "Sipariş No:" }, 0, 0);
        table.Controls.Add(new LabelControl { Text = siparis.TrendyolSiparisNo }, 1, 0);

        table.Controls.Add(new LabelControl { Text = "Beklenen Hakediş:" }, 0, 1);
        table.Controls.Add(new LabelControl
        {
            Text = $"{siparis.BeklenenHakedisTutari:N2} ₺",
            Appearance = { Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Options = { UseFont = true } }
        }, 1, 1);

        table.Controls.Add(new LabelControl { Text = "Gerçekleşen Tutar (₺):" }, 0, 2);
        table.Controls.Add(_spnGerceklesen, 1, 2);

        table.Controls.Add(new LabelControl { Text = "Ödeme Tarihi:" }, 0, 3);
        table.Controls.Add(_dtOdemeTarihi, 1, 3);

        table.Controls.Add(new LabelControl { Text = "Hesaplanan Sapma:" }, 0, 4);
        _lblSapmaOnizleme.Appearance.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _lblSapmaOnizleme.Appearance.Options.UseFont = true;
        table.Controls.Add(_lblSapmaOnizleme, 1, 4);

        var altPanel = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(12, 8, 12, 8)
        };

        var btnKaydet = new SimpleButton { Text = "Mutabakatı Onayla", Dock = DockStyle.Right, Width = 145 };
        btnKaydet.Appearance.BackColor = UiYardimcisi.RenkYesil;
        btnKaydet.Appearance.ForeColor = Color.White;
        btnKaydet.Appearance.Options.UseBackColor = true;
        btnKaydet.Appearance.Options.UseForeColor = true;
        btnKaydet.Click += async (_, _) => await KaydetAsync();

        var btnIptal = new SimpleButton { Text = "İptal", Dock = DockStyle.Right, Width = 85 };
        btnIptal.Click += (_, _) => DialogResult = DialogResult.Cancel;

        altPanel.Controls.Add(btnIptal);
        altPanel.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
        altPanel.Controls.Add(btnKaydet);

        Controls.Add(table);
        Controls.Add(altPanel);

        SapmaOnizle();
    }

    private void SapmaOnizle()
    {
        var sapma = Math.Round(_spnGerceklesen.Value - _siparis.BeklenenHakedisTutari, 2);
        var yuzde = _siparis.BeklenenHakedisTutari != 0m
            ? Math.Round((sapma / Math.Abs(_siparis.BeklenenHakedisTutari)) * 100m, 2)
            : 0m;

        _lblSapmaOnizleme.Text = $"{sapma:+0.00;-0.00;0.00} ₺  ({yuzde:+0.00;-0.00;0.00}%)";
        _lblSapmaOnizleme.Appearance.ForeColor = sapma < 0 ? UiYardimcisi.RenkKirmizi : UiYardimcisi.RenkYesil;
        _lblSapmaOnizleme.Appearance.Options.UseForeColor = true;
    }

    private async Task KaydetAsync()
    {
        try
        {
            await using var kapsam = UygulamaServisKonteyneri.KapsamOlustur();
            Sonuc = await kapsam.HakedisServisi.MutabakatIsleAsync(
                _siparis.Id,
                _spnGerceklesen.Value,
                _dtOdemeTarihi.DateTime.Date);

            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            UiYardimcisi.HataGoster($"Mutabakat işlenirken hata oluştu:\n{ex.Message}");
        }
    }
}
