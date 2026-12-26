using Microsoft.EntityFrameworkCore;
using TrendyolKarAnaliz.Entities;
using TrendyolKarAnaliz.Entities.Entities;

namespace TrendyolKarAnaliz.DataAccess.Context;

/// <summary>
/// Entity Framework Core (SQLite) veritabanı bağlam sınıfı.
/// </summary>
public class AppDbContext : DbContext
{
    private readonly string _databasePath;

    public AppDbContext()
        : this(Path.Combine(AppContext.BaseDirectory, "trendyol_analiz.db"))
    {
    }

    public AppDbContext(string databasePath)
    {
        _databasePath = string.IsNullOrWhiteSpace(databasePath)
            ? Path.Combine(AppContext.BaseDirectory, "trendyol_analiz.db")
            : databasePath;
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
        _databasePath = Path.Combine(AppContext.BaseDirectory, "trendyol_analiz.db");
    }

    public DbSet<Urun> Urunler => Set<Urun>();
    public DbSet<KomisyonTarifesi> KomisyonTarifeleri => Set<KomisyonTarifesi>();
    public DbSet<KargoTarifesi> KargoTarifeleri => Set<KargoTarifesi>();
    public DbSet<KargoBaremTarifesi> KargoBaremTarifeleri => Set<KargoBaremTarifesi>();
    public DbSet<UrunSeti> UrunSetleri => Set<UrunSeti>();
    public DbSet<SetUrunu> SetUrunleri => Set<SetUrunu>();
    public DbSet<KampanyaKaydi> KampanyaKayitlari => Set<KampanyaKaydi>();
    public DbSet<SiparisHakedis> SiparisHakedisleri => Set<SiparisHakedis>();
    public DbSet<SaticiAyarlari> SaticiAyarlari => Set<SaticiAyarlari>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite($"Data Source={_databasePath}");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Urun
        modelBuilder.Entity<Urun>(entity =>
        {
            entity.ToTable("Urunler");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.TrendyolSku).IsRequired().HasMaxLength(64);
            entity.Property(e => e.Baslik).IsRequired().HasMaxLength(250);
            entity.Property(e => e.Kategori).IsRequired().HasMaxLength(120);
            entity.Property(e => e.AltKategori).HasMaxLength(120);
            entity.Property(e => e.UrunGrubu).HasMaxLength(250);
            entity.Property(e => e.Marka).HasMaxLength(120);
            entity.Property(e => e.MaliyetFiyati).HasPrecision(18, 2);
            entity.Property(e => e.SatisFiyati).HasPrecision(18, 2);
            entity.Property(e => e.Desi).HasPrecision(10, 2);
            entity.Property(e => e.OzelKomisyonOrani).HasPrecision(6, 2);
            entity.Property(e => e.Etiketler).HasMaxLength(500);

            entity.HasIndex(e => e.TrendyolSku).IsUnique();
            entity.HasIndex(e => new { e.Kategori, e.AltKategori });
        });

        // KomisyonTarifesi
        modelBuilder.Entity<KomisyonTarifesi>(entity =>
        {
            entity.ToTable("KomisyonTarifeleri");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Kategori).IsRequired().HasMaxLength(120);
            entity.Property(e => e.AltKategori).HasMaxLength(150);
            entity.Property(e => e.UrunGrubu).HasMaxLength(500);
            entity.Property(e => e.MarkaAdi).HasMaxLength(1000);

            entity.Property(e => e.BazKomisyonOrani).HasPrecision(6, 2);
            entity.Property(e => e.Seviye5Orani).HasPrecision(6, 2);
            entity.Property(e => e.Seviye4Orani).HasPrecision(6, 2);
            entity.Property(e => e.Seviye3Orani).HasPrecision(6, 2);
            entity.Property(e => e.KadinGirisimciOrani).HasPrecision(6, 2);
            entity.Property(e => e.LokasyonBazliOrani).HasPrecision(6, 2);
            entity.Property(e => e.MarkaKomisyonOrani).HasPrecision(6, 2);

            entity.HasIndex(e => new { e.Kategori, e.AltKategori });
        });

        // KargoTarifesi
        modelBuilder.Entity<KargoTarifesi>(entity =>
        {
            entity.ToTable("KargoTarifeleri");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.KargoFirmasi).IsRequired().HasMaxLength(80);
            entity.Property(e => e.KdvHaricFiyat).HasPrecision(18, 2);

            entity.HasIndex(e => new { e.KargoFirmasi, e.Desi }).IsUnique();
        });

        // KargoBaremTarifesi
        modelBuilder.Entity<KargoBaremTarifesi>(entity =>
        {
            entity.ToTable("KargoBaremTarifeleri");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.KargoFirmasi).IsRequired().HasMaxLength(80);
            entity.Property(e => e.TutarAraligi).IsRequired().HasMaxLength(32);
            entity.Property(e => e.TeslimatPerformansi).IsRequired().HasMaxLength(32);
            entity.Property(e => e.KdvHaricFiyat).HasPrecision(18, 2);

            entity.HasIndex(e => new { e.KargoFirmasi, e.TutarAraligi, e.TeslimatPerformansi }).IsUnique();
        });

        // UrunSeti
        modelBuilder.Entity<UrunSeti>(entity =>
        {
            entity.ToTable("UrunSetleri");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.SetAdi).IsRequired().HasMaxLength(200);
            entity.Property(e => e.KategoriEtiketi).HasMaxLength(120);
            entity.Property(e => e.SatisFiyati).HasPrecision(18, 2);

            entity.HasOne(e => e.KomisyonTarifesi)
                  .WithMany(k => k.UrunSetleri)
                  .HasForeignKey(e => e.KomisyonTarifesiId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // SetUrunu
        modelBuilder.Entity<SetUrunu>(entity =>
        {
            entity.ToTable("SetUrunleri");
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => new { e.UrunSetiId, e.UrunId }).IsUnique();

            entity.HasOne(e => e.UrunSeti)
                  .WithMany(s => s.SetUrunleri)
                  .HasForeignKey(e => e.UrunSetiId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Urun)
                  .WithMany(u => u.SetUrunleri)
                  .HasForeignKey(e => e.UrunId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // KampanyaKaydi
        modelBuilder.Entity<KampanyaKaydi>(entity =>
        {
            entity.ToTable("KampanyaKayitlari");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.KampanyaAdi).IsRequired().HasMaxLength(200);
            entity.Property(e => e.IndirimOrani).HasPrecision(6, 2);
            entity.Property(e => e.TrendyolKatkiOrani).HasPrecision(6, 2);
            entity.Property(e => e.KampanyaKomisyonOrani).HasPrecision(6, 2);
            entity.Property(e => e.KuponSaticiPayiOrani).HasPrecision(6, 2);
            entity.Property(e => e.SimuleNetKar).HasPrecision(18, 2);
            entity.Property(e => e.Notlar).HasMaxLength(1000);

            entity.HasOne(e => e.Urun)
                  .WithMany(u => u.Kampanyalar)
                  .HasForeignKey(e => e.UrunId)
                  .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.UrunSeti)
                  .WithMany(s => s.Kampanyalar)
                  .HasForeignKey(e => e.UrunSetiId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // SiparisHakedis
        modelBuilder.Entity<SiparisHakedis>(entity =>
        {
            entity.ToTable("SiparisHakedisleri");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.TrendyolSiparisNo).IsRequired().HasMaxLength(64);
            entity.Property(e => e.KargoFirmasi).IsRequired().HasMaxLength(80);
            entity.Property(e => e.SatisFiyati).HasPrecision(18, 2);
            entity.Property(e => e.Desi).HasPrecision(10, 2);
            entity.Property(e => e.TahminiNetKar).HasPrecision(18, 2);
            entity.Property(e => e.BeklenenHakedisTutari).HasPrecision(18, 2);
            entity.Property(e => e.GerceklesenHakedisTutari).HasPrecision(18, 2);

            entity.HasIndex(e => e.TrendyolSiparisNo).IsUnique();
            entity.HasIndex(e => e.SiparisTarihi);
            entity.HasIndex(e => new { e.BeklenenOdemeTarihi, e.MutabikMi });

            entity.HasOne(e => e.Urun)
                  .WithMany(u => u.Siparisler)
                  .HasForeignKey(e => e.UrunId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // SaticiAyarlari
        modelBuilder.Entity<SaticiAyarlari>(entity =>
        {
            entity.ToTable("SaticiAyarlari");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.SirketAdi).IsRequired().HasMaxLength(200);
            entity.Property(e => e.VarsayilanKargoFirmasi).IsRequired().HasMaxLength(80);
            entity.Property(e => e.PlatformHizmetBedeli).HasPrecision(18, 2);
            entity.Property(e => e.KdvMahsuplasmaOrani).HasPrecision(6, 2);
            entity.Property(e => e.IadeRiskiOrani).HasPrecision(6, 2);
        });
    }

    public override int SaveChanges()
    {
        ZamanDamgalariniGuncelle();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ZamanDamgalariniGuncelle();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ZamanDamgalariniGuncelle()
    {
        var simdi = DateTime.Now;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.OlusturmaTarihi == default)
            {
                entry.Entity.OlusturmaTarihi = simdi;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.GuncellemeTarihi = simdi;
            }
        }
    }
}
