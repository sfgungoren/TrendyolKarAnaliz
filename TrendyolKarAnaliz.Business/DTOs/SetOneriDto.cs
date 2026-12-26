namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Kural tabanlı akıllı set önerisi veri transfer nesnesi.
/// </summary>
public class SetOneriDto
{
    public string Imza { get; set; } = string.Empty;
    public string OnerilenSetAdi { get; set; } = string.Empty;
    public int TetikleyiciUrunId { get; set; }
    public string TetikleyiciUrunAdi { get; set; } = string.Empty;
    public decimal TetikleyiciKargoOraniYuzde { get; set; }
    public string Neden { get; set; } = string.Empty;
    public string Kaynak { get; set; } = string.Empty;
    public List<int> OnerilenUrunIdleri { get; set; } = [];
    public List<string> PartnerUrunAdlari { get; set; } = [];
    public decimal OnerilenSetSatisFiyati { get; set; }
    public decimal TahminiKargoTasarrufu { get; set; }
    public decimal TahminiSetNetKari { get; set; }
}
