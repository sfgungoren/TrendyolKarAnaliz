namespace TrendyolKarAnaliz.Entities;

/// <summary>
/// Tüm veritabanı varlıkları için temel soyut sınıf (Abstraction &amp; Inheritance).
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }

    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;

    public DateTime? GuncellemeTarihi { get; set; }

    public bool AktifMi { get; set; } = true;

    /// <summary>
    /// Alt sınıfların kendi özet bilgisini döndürmesi için çok biçimli (polymorphic) metot.
    /// </summary>
    public virtual string OzetBilgiGetir() => $"[{GetType().Name} #{Id}]";
}
