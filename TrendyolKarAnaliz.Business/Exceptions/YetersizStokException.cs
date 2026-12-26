namespace TrendyolKarAnaliz.Business.Exceptions;

/// <summary>
/// İstenen ürün adedi mevcut stoktan fazla olduğunda fırlatılır.
/// </summary>
public class YetersizStokException : Exception
{
    public int UrunId { get; }
    public string UrunAdi { get; }
    public int MevcutStok { get; }
    public int IstenenAdet { get; }

    public YetersizStokException(int urunId, string urunAdi, int mevcutStok, int istenenAdet)
        : base($"'{urunAdi}' (ID: {urunId}) için yetersiz stok. Mevcut: {mevcutStok}, İstenen: {istenenAdet}.")
    {
        UrunId = urunId;
        UrunAdi = urunAdi;
        MevcutStok = mevcutStok;
        IstenenAdet = istenenAdet;
    }
}
