using TrendyolKarAnaliz.Entities.Enums;

namespace TrendyolKarAnaliz.Business.DTOs;

/// <summary>
/// Çok biçimli kampanya simülasyon motorunun döndürdüğü sonuç DTO'su.
/// </summary>
public class KampanyaSimulasyonSonucDto
{
    public string KampanyaAdi { get; set; } = string.Empty;
    public KampanyaTipi KampanyaTipi { get; set; }
    public decimal OrijinalSatisFiyati { get; set; }
    public decimal SimuleSatisFiyati { get; set; }
    public decimal IndirimOrani { get; set; }
    public decimal TrendyolDestekTutari { get; set; }
    public decimal KuponSaticiMaliyeti { get; set; }
    public bool BilincliZararMi { get; set; }
    public decimal NetKar { get; set; }
    public decimal NetKarMarjiYuzde { get; set; }
    public KarKirilimiDto? KarKirilimi { get; set; }
    public SetKarKirilimiDto? SetKarKirilimi { get; set; }
    public List<string> Uyarilar { get; set; } = [];
}
