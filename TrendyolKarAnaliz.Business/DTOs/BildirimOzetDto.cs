namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Ana pencere üst çubuğundaki bildirim zili için kritik uyarı özeti.
/// </summary>
public class BildirimOzetDto
{
    public List<string> StokSifirUrunler { get; set; } = [];
    public List<string> VadesiGecmisSiparisler { get; set; } = [];
    public List<string> ZararRiskliKampanyalar { get; set; } = [];

    public int ToplamUyariSayisi =>
        StokSifirUrunler.Count + VadesiGecmisSiparisler.Count + ZararRiskliKampanyalar.Count;
}
