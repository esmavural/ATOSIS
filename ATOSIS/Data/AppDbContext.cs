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
                .OnDelete(DeleteBehavior.Cascade); // Başvuru silinirse notlar da silinir

            modelBuilder.Entity<BasvuruDegerlendirmeNotu>()
                .HasOne<BasvuruDurumTanim>() 
                .WithMany()
                .HasForeignKey(b => b.DurumId)
                .OnDelete(DeleteBehavior.Restrict); // Durum tanımı silinirse not silinmez, hata verir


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
            // İNDEKS VE KATSAYILAR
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
            // KOMİSYONLAR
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


            // 3. FAKÜLTELER
            modelBuilder.Entity<Fakultesi>().HasData(
                new Fakultesi { Id = 1, FakultesiAdi = "Eğitim Bilimleri" },
                new Fakultesi { Id = 2, FakultesiAdi = "Fen Bilimleri ve Matematik" },
                new Fakultesi { Id = 3, FakultesiAdi = "Filoloji" },
                new Fakultesi { Id = 4, FakultesiAdi = "Güzel Sanatlar" },
                new Fakultesi { Id = 5, FakultesiAdi = "İlahiyat" },
                new Fakultesi { Id = 6, FakultesiAdi = "Mühendislik" },
                new Fakultesi { Id = 7, FakultesiAdi = "Sağlık Bilimleri" },
                new Fakultesi { Id = 8, FakultesiAdi = "Sosyal, Beşeri ve İdari Bilimler" },
                new Fakultesi { Id = 9, FakultesiAdi = "Ziraat, Orman ve Su Ürünleri" },
                new Fakultesi { Id = 10, FakultesiAdi = "Spor Bilimleri" }
            );

            // 4. BÖLÜMLER (Örnek birkaç tane)
            modelBuilder.Entity<Bolum>().HasData(
                new Bolum { Id = 1, BolumAdi = "Bilgisayar Mühendisliği", FakultesiId = 6 },
                new Bolum { Id = 2, BolumAdi = "Makine Mühendisliği", FakultesiId = 6 },
                new Bolum { Id = 3, BolumAdi = "Matematik", FakultesiId = 2 }
            );


            // 7. ROLLER
            modelBuilder.Entity<Rol>().HasData(
                new Rol { Id = 1, RolAdi = "Standart Kullanıcı" },
                new Rol { Id = 2, RolAdi = "Yetkili Kullanıcı" },
                new Rol { Id = 3, RolAdi = "Birim Komisyon Üyesi" },
                new Rol { Id = 4, RolAdi = "Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu" },
                new Rol { Id = 5, RolAdi = "Admin" },
                new Rol { Id = 6, RolAdi = "Sekreterya" },
                new Rol { Id = 7, RolAdi = "Süper Kullanıcı" }
            );

            // 8. DURUM KODLARI
            modelBuilder.Entity<DurumKod>().HasData(
                new DurumKod { Id = 1, Kod = "YENI" },
                new DurumKod { Id = 2, Kod = "INCELEME" },
                new DurumKod { Id = 3, Kod = "ONAY" },
                new DurumKod { Id = 4, Kod = "RED" },
                new DurumKod { Id = 5, Kod = "REVIZE" },
                new DurumKod { Id = 6, Kod = "TAMAMLANDI" },
                new DurumKod { Id = 7, Kod = "ITIRAZ" }
            );

            // 9. BAŞVURU DURUM TANIMLARI
            modelBuilder.Entity<BasvuruDurumTanim>().HasData(
                new BasvuruDurumTanim { Id = 1, DurumKodId = 1, DurumAciklamasi = "Yeni Başvuru" },
                new BasvuruDurumTanim { Id = 2, DurumKodId = 2, DurumAciklamasi = "İncelemede" },
                new BasvuruDurumTanim { Id = 3, DurumKodId = 3, DurumAciklamasi = "Onaylandı" },
                new BasvuruDurumTanim { Id = 4, DurumKodId = 4, DurumAciklamasi = "Reddedildi" },
                new BasvuruDurumTanim { Id = 5, DurumKodId = 5, DurumAciklamasi = "Revize İstendi" },
                new BasvuruDurumTanim { Id = 6, DurumKodId = 6, DurumAciklamasi = "Birim Komisyonu Süreci Tamamlandı" },
                new BasvuruDurumTanim { Id = 7, DurumKodId = 7, DurumAciklamasi = "İtiraz Edildi" }
            );

            // 10. KOMİSYON TÜRLERİ VE ÜYELİK TÜRLERİ
            modelBuilder.Entity<KomisyonTur>().HasData(
                new KomisyonTur { Id = 1, TurAdi = "Birim Akademik Teşvik Komisyonu" },
                new KomisyonTur { Id = 2, TurAdi = "Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu" }
            );
            modelBuilder.Entity<KomisyonUyelikTur>().HasData(
                new KomisyonUyelikTur { Id = 1, TurAdi = "Komisyon Başkanı" },
                new KomisyonUyelikTur { Id = 2, TurAdi = "Komisyon Üyesi" }
            );

            // 11. SÜPER KULLANICI (SADECE BİR KİŞİ)
            // Not: Şifre normalde hashlenmeli, burada 12345 düz metin olarak sql scriptinden geldiği gibi yazılmıştır.
            modelBuilder.Entity<Kullanici>().HasData(
                new Kullanici
                {
                    Id = 8,
                    Ad = "Süper",
                    Soyad = "Kullanıcı",
                    Email = "super.kullanici@giresun.edu.tr",
                    SifreHash = "12345", // Login kodunda BCrypt veya MD5 kullanıyorsan buna dikkat et
                    UnvanId = 1,
                    FakultesiId = 1,
                    BolumId = 1,
                    Aktif = true,
                    CreatedAt = DateTime.Now
                }
            );

            // 12. SÜPER KULLANICIYA ROLÜNÜ BAĞLA
            modelBuilder.Entity<Kullanici_Roller>().HasData(
                new Kullanici_Roller { Id = 1, KullaniciId = 8, RolId = 7 }
            );
        }
    }


    
}