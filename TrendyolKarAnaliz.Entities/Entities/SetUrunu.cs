namespace TrendyolKarAnaliz.Entities.Entities;

/// <summary>
/// Ürün seti ile ürün arasındaki çoktan-çoğa (many-to-many) ilişki tablosu.
/// </summary>
public class SetUrunu : BaseEntity
{
    private int _adet;

    public int UrunSetiId { get; set; }
    public virtual UrunSeti? UrunSeti { get; set; }

    public int UrunId { get; set; }
    public virtual Urun? Urun { get; set; }

    public int Adet
    {
        get => _adet;
        set
        {
            if (value <= 0)
                throw new ArgumentException("Set içindeki ürün adedi sıfırdan büyük olmalıdır.", nameof(Adet));
            _adet = value;
        }
    }

    public override string OzetBilgiGetir() =>
        $"Set #{UrunSetiId} - Ürün #{UrunId} x {Adet}";
}
