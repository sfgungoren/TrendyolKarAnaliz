namespace TrendyolKarAnaliz.Business.Exceptions;

/// <summary>
/// İstenen kargo firması ve desi/barem aralığı için veritabanında tarife bulunamadığında fırlatılır.
/// </summary>
public class KargoTarifeBulunamadiException : Exception
{
    public string KargoFirmasi { get; }
    public decimal Desi { get; }

    public KargoTarifeBulunamadiException(string kargoFirmasi, decimal desi)
        : base($"'{kargoFirmasi}' firması için {desi:N2} desi değerine uygun kargo tarifesi bulunamadı.")
    {
        KargoFirmasi = kargoFirmasi;
        Desi = desi;
    }

    public KargoTarifeBulunamadiException(string kargoFirmasi, decimal desi, string message)
        : base(message)
    {
        KargoFirmasi = kargoFirmasi;
        Desi = desi;
    }
}
