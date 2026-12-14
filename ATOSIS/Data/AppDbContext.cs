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

        // --- FAALİYET YAPISI ---
        public DbSet<Faaliyet> Faaliyetler { get; set; }
        public DbSet<FaaliyetKategori> FaaliyetKategorileri { get; set; }
        public DbSet<FaaliyetTur> FaaliyetTurleri { get; set; }
        public DbSet<Nitelik> Nitelikler { get; set; }

        public DbSet<BasvuruDegerlendirmeNotu> BasvuruDegerlendirmeNotlari { get; set; }

        // --- FAALİYET DETAY TABLOLARI ---
        public DbSet<Makale> Makaleler { get; set; }
        public DbSet<Kitap> Kitaplar { get; set; }
        public DbSet<DergiEditorlugu> DergiEditorlukleri { get; set; }
        public DbSet<SesGoruntuKaydi> SesGoruntuKayitlari { get; set; }

        // --- İNDEKS VE PUANLAMA ---
        public DbSet<Indeks> Indeksler { get; set; }
        public DbSet<QSinifi> QSiniflari { get; set; }
        public DbSet<IndeksKatsayi> IndeksKatsayilari { get; set; }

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
            // FAALİYET YAPISI VE TÜRLERİ
            // ==========================================
            modelBuilder.Entity<FaaliyetTur>()
                .HasOne(ft => ft.FaaliyetKategori)
                .WithMany()
                .HasForeignKey(ft => ft.KategoriId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Faaliyet>()
                .HasOne(f => f.FaaliyetKategori)
                .WithMany()
                .HasForeignKey(f => f.FaaliyetKategorileriId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Faaliyet>()
                .HasOne(f => f.FaaliyetTur)
                .WithMany()
                .HasForeignKey(f => f.FaaliyetTurleriId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Faaliyet>()
                .HasOne(f => f.Nitelik)
                .WithMany()
                .HasForeignKey(f => f.NitelikId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Makale>()
                .HasOne(m => m.Faaliyet)
                .WithMany()
                .HasForeignKey(m => m.FaaliyetlerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Kitap>()
                .HasOne(k => k.Faaliyet)
                .WithMany()
                .HasForeignKey(k => k.FaaliyetlerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DergiEditorlugu>()
                .HasOne(d => d.Faaliyet)
                .WithMany()
                .HasForeignKey(d => d.FaaliyetlerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SesGoruntuKaydi>()
                .HasOne(s => s.Faaliyet)
                .WithMany()
                .HasForeignKey(s => s.FaaliyetlerId)
                .OnDelete(DeleteBehavior.Cascade);

            // ==========================================
            // İNDEKS VE KATSAYILAR
            // ==========================================
            modelBuilder.Entity<QSinifi>()
                .HasOne(q => q.Indeks)
                .WithMany(i => i.QSiniflari)
                .HasForeignKey(q => q.IndeksId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<IndeksKatsayi>()
                .HasOne(ik => ik.Indeks)
                .WithMany(i => i.IndeksKatsayilari)
                .HasForeignKey(ik => ik.IndeksId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Indeks>()
                .HasIndex(i => i.IndeksAdi)
                .IsUnique();

            modelBuilder.Entity<Nitelik>()
                .HasIndex(n => n.NitelikAdi)
                .IsUnique();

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

            // 1. ÜNVANLAR (Seed Data)
            modelBuilder.Entity<Unvan>().HasData(
                new Unvan { Id = 1, UnvanAdi = "Profesör Dr.", Katsayi = 1.50m },
                new Unvan { Id = 2, UnvanAdi = "Doçent Dr.", Katsayi = 1.30m },
                new Unvan { Id = 3, UnvanAdi = "Doktor Öğretim Üyesi", Katsayi = 1.20m },
                new Unvan { Id = 4, UnvanAdi = "Araştırma Görevlisi Dr.", Katsayi = 1.10m },
                new Unvan { Id = 5, UnvanAdi = "Araştırma Görevlisi", Katsayi = 1.00m },
                new Unvan { Id = 6, UnvanAdi = "Öğretim Görevlisi Dr.", Katsayi = 1.10m },
                new Unvan { Id = 7, UnvanAdi = "Öğretim Görevlisi", Katsayi = 1.00m },
                new Unvan { Id = 8, UnvanAdi = "Sekreterya", Katsayi = 0.00m }
            );

            // 2. NİTELİKLER
            modelBuilder.Entity<Nitelik>().HasData(
                new Nitelik { Id = 1, NitelikAdi = "Uluslararası", Katsayi = 1.00m },
                new Nitelik { Id = 2, NitelikAdi = "Ulusal", Katsayi = 0.50m }
            );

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

            // 5. İNDEKSLER
            modelBuilder.Entity<Indeks>().HasData(
                new Indeks { Id = 1, IndeksAdi = "SCI" },
                new Indeks { Id = 2, IndeksAdi = "SSCI" },
                new Indeks { Id = 3, IndeksAdi = "AHCI" },
                new Indeks { Id = 4, IndeksAdi = "ULAKBİM" },
                new Indeks { Id = 5, IndeksAdi = "Alan Indeksi" },
                new Indeks { Id = 6, IndeksAdi = "Diger" }
            );

            // 6. Q SINIFLARI (SCI için örnek)
            modelBuilder.Entity<QSinifi>().HasData(
                new QSinifi { Id = 1, IndeksId = 1, QSinifiAdi = "Q1", Katsayi = 1.0m },
                new QSinifi { Id = 2, IndeksId = 1, QSinifiAdi = "Q2", Katsayi = 0.8m },
                new QSinifi { Id = 3, IndeksId = 1, QSinifiAdi = "Q3", Katsayi = 0.6m },
                new QSinifi { Id = 4, IndeksId = 1, QSinifiAdi = "Q4", Katsayi = 0.4m }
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