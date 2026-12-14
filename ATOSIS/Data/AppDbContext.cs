using Microsoft.EntityFrameworkCore;
using ATOSIS.Models;

namespace ATOSIS.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // --- TEMEL TABLOLAR ---
        public DbSet<Kullanici> Kullanicilar { get; set; }
        public DbSet<Unvan> Unvanlar { get; set; }
        public DbSet<Fakultesi> Fakulteler { get; set; }
        public DbSet<Bolum> Bolumler { get; set; }

        public DbSet<BasvuruDegerlendirmeNotu> BasvuruDegerlendirmeNotlari { get; set; }

        // --- ROL VE YETKİLENDİRME ---
        public DbSet<Rol> Roller { get; set; }
        public DbSet<Kullanici_Roller> Kullanici_Roller { get; set; }
        public DbSet<Yetki> Yetkiler { get; set; }
        public DbSet<RolYetki> RolYetkileri { get; set; }

        // --- BAŞVURU SÜRECİ ---
        public DbSet<AkademikDonem> AkademikDonemler { get; set; }
        public DbSet<DurumKod> DurumKodlari { get; set; }
        public DbSet<BasvuruDurumTanim> BasvuruDurumTanimlari { get; set; }
        public DbSet<Basvuru> Basvurular { get; set; }
        public DbSet<BasvuruDosya> BasvuruDosyalari { get; set; }
        public DbSet<BasvuruFaaliyet> BasvuruFaaliyetleri { get; set; }
        public DbSet<BasvuruFaaliyetDegerlendirme> BasvuruFaaliyetDegerlendirmeleri { get; set; }
        public DbSet<BasvuruHareket> BasvuruHareketleri { get; set; }
        public DbSet<KomisyonDegerlendirme> KomisyonDegerlendirmeleri { get; set; }
        public DbSet<SurecTakvimi> SurecTakvimleri { get; set; }
        public DbSet<BireyselSureIstisnasi> BireyselSureIstisnalari { get; set; }

        // --- KOMİSYONLAR ---
        public DbSet<KomisyonTur> KomisyonTurleri { get; set; }
        public DbSet<Komisyon> Komisyonlar { get; set; }
        public DbSet<KomisyonUyelikTur> KomisyonUyelikTurleri { get; set; }
        public DbSet<KomisyonUye> KomisyonUyeleri { get; set; }

        public DbSet<Duyuru> Duyurular { get; set; }
        public DbSet<PortalIletisim> PortalIletisimAyarlari { get; set; }
        public DbSet<Bildirim> Bildirimler { get; set; }
        public DbSet<BasvuruRevizeMesaj> BasvuruRevizeMesajlari { get; set; }
        public DbSet<YoksisAktarimKaydi> YoksisAktarimKayitlari { get; set; }

        public DbSet<SistemLog> SistemLoglari { get; set; }
        public DbSet<SystemLog> SystemLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ==========================================
            // KULLANICI İLİŞKİLERİ
            // ==========================================
            modelBuilder.Entity<Kullanici>()
                .HasOne(k => k.Unvan)
                .WithMany()
                .HasForeignKey(k => k.UnvanId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Kullanici>()
                .HasOne(k => k.Fakultesi)
                .WithMany()
                .HasForeignKey(k => k.FakultesiId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Kullanici>()
                .HasOne(k => k.Bolum)
                .WithMany()
                .HasForeignKey(k => k.BolumId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<BasvuruDegerlendirmeNotu>()
                .HasOne<Basvuru>()
                .WithMany()
                .HasForeignKey(b => b.BasvuruId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BasvuruDegerlendirmeNotu>()
                .HasOne<BasvuruDurumTanim>()
                .WithMany()
                .HasForeignKey(b => b.DurumId)
                .OnDelete(DeleteBehavior.Restrict);

            // ==========================================
            // BÖLÜM - FAKÜLTE
            // ==========================================
            modelBuilder.Entity<Bolum>()
                .HasOne(b => b.Fakultesi)
                .WithMany()
                .HasForeignKey(b => b.FakultesiId)
                .OnDelete(DeleteBehavior.SetNull);

            // ==========================================
            // ROL VE YETKİLER
            // ==========================================
            modelBuilder.Entity<Kullanici_Roller>()
                .HasOne(kr => kr.Kullanici)
                .WithMany()
                .HasForeignKey(kr => kr.KullaniciId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Kullanici_Roller>()
                .HasOne(kr => kr.Rol)
                .WithMany()
                .HasForeignKey(kr => kr.RolId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolYetki>()
                .HasOne(ry => ry.Rol)
                .WithMany()
                .HasForeignKey(ry => ry.RolId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolYetki>()
                .HasOne(ry => ry.Yetki)
                .WithMany()
                .HasForeignKey(ry => ry.YetkiId)
                .OnDelete(DeleteBehavior.Cascade);

            // ==========================================
            // İNDEKS VE YÖKSİS
            // ==========================================
            modelBuilder.Entity<YoksisAktarimKaydi>()
                .HasOne(x => x.Kullanici)
                .WithMany()
                .HasForeignKey(x => x.KullaniciId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<YoksisAktarimKaydi>()
                .HasIndex(x => new { x.KullaniciId, x.AramaMetni })
                .IsUnique();

            // ==========================================
            // BAŞVURU SÜRECİ
            // ==========================================
            modelBuilder.Entity<BasvuruDurumTanim>()
                .HasOne(bdt => bdt.DurumKod)
                .WithMany()
                .HasForeignKey(bdt => bdt.DurumKodId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Basvuru>()
                .HasOne(b => b.Kullanici)
                .WithMany()
                .HasForeignKey(b => b.KullaniciId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Basvuru>()
                .HasOne(b => b.AkademikDonem)
                .WithMany()
                .HasForeignKey(b => b.DonemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Basvuru>()
                .HasOne(b => b.Durum)
                .WithMany()
                .HasForeignKey(b => b.DurumId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BasvuruDosya>()
                .HasOne(bd => bd.Basvuru)
                .WithMany()
                .HasForeignKey(bd => bd.BasvurularId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BasvuruHareket>()
                .HasOne(bh => bh.Basvuru)
                .WithMany()
                .HasForeignKey(bh => bh.BasvuruId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<KomisyonDegerlendirme>()
                .HasOne(k => k.Basvuru)
                .WithMany()
                .HasForeignKey(k => k.BasvuruId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<KomisyonDegerlendirme>()
                .HasOne(k => k.KomisyonUye)
                .WithMany()
                .HasForeignKey(k => k.KomisyonUyeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<KomisyonDegerlendirme>()
                .HasIndex(k => new { k.BasvuruId, k.KomisyonUyeId })
                .IsUnique();

            // ==========================================
            // KOMİSYONLAR VE BİLDİRİMLER
            // ==========================================
            modelBuilder.Entity<Komisyon>()
                .HasOne(c => c.KomisyonTur)
                .WithMany()
                .HasForeignKey(c => c.KomisyonTurId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<KomisyonUye>()
                .HasOne(ku => ku.Komisyon)
                .WithMany()
                .HasForeignKey(ku => ku.KomisyonId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<KomisyonUye>()
                .HasOne(ku => ku.Kullanici)
                .WithMany()
                .HasForeignKey(ku => ku.KullaniciId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Bildirim>()
                .HasOne(b => b.Kullanici)
                .WithMany()
                .HasForeignKey(b => b.KullaniciId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Bildirim>()
                .HasOne(b => b.Basvuru)
                .WithMany()
                .HasForeignKey(b => b.BasvuruId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<BireyselSureIstisnasi>()
                .HasOne(x => x.Kullanici)
                .WithMany()
                .HasForeignKey(x => x.KullaniciId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}