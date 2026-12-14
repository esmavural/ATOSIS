using System;
using System.Collections.Generic;
using System.Linq;
using ATOSIS.Models;
using Microsoft.Extensions.Configuration;

namespace ATOSIS.Data
{
    public static class DbInitializer
    {
        public static void Seed(AppDbContext db, IConfiguration config, bool isDevelopment)
        {
            // 1. ÜNVANLAR
            if (!db.Unvanlar.Any())
            {
                db.Unvanlar.AddRange(
                    new Unvan { Id = 1, UnvanAdi = "Profesör Dr." },
                    new Unvan { Id = 2, UnvanAdi = "Doçent Dr." },
                    new Unvan { Id = 3, UnvanAdi = "Doktor Öğretim Üyesi" },
                    new Unvan { Id = 4, UnvanAdi = "Araştırma Görevlisi Dr." },
                    new Unvan { Id = 5, UnvanAdi = "Araştırma Görevlisi" },
                    new Unvan { Id = 6, UnvanAdi = "Öğretim Görevlisi Dr." },
                    new Unvan { Id = 7, UnvanAdi = "Öğretim Görevlisi" },
                    new Unvan { Id = 8, UnvanAdi = "Sekreterya" }
                );
                db.SaveChanges();
            }

            // 2. FAKÜLTELER
            if (!db.Fakulteler.Any())
            {
                db.Fakulteler.AddRange(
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
                db.SaveChanges();
            }

            // 3. BÖLÜMLER
            if (!db.Bolumler.Any())
            {
                db.Bolumler.AddRange(
                    new Bolum { Id = 1, BolumAdi = "Bilgisayar Mühendisliği", FakultesiId = 6 },
                    new Bolum { Id = 2, BolumAdi = "Makine Mühendisliği", FakultesiId = 6 },
                    new Bolum { Id = 3, BolumAdi = "Matematik", FakultesiId = 2 },
                    new Bolum { Id = 4, BolumAdi = "Fizik", FakultesiId = 2 },
                    new Bolum { Id = 5, BolumAdi = "Kimya", FakultesiId = 2 },
                    new Bolum { Id = 6, BolumAdi = "Türk Dili ve Edebiyatı", FakultesiId = 3 }
                );
                db.SaveChanges();
            }

            // 4. ROLLER
            if (!db.Roller.Any())
            {
                db.Roller.AddRange(
                    new Rol { Id = 1, RolAdi = "Standart Kullanıcı" },
                    new Rol { Id = 2, RolAdi = "Yetkili Kullanıcı" },
                    new Rol { Id = 3, RolAdi = "Birim Komisyon Üyesi" },
                    new Rol { Id = 4, RolAdi = "Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu" },
                    new Rol { Id = 5, RolAdi = "Sekreterya" },
                    new Rol { Id = 6, RolAdi = "Süper Kullanıcı" }
                );
                db.SaveChanges();
            }

            // 5. YETKİLER
            if (!db.Yetkiler.Any())
            {
                db.Yetkiler.AddRange(
                    new Yetki { Id = 1, YetkiAdi = "Başvuru Yap" },
                    new Yetki { Id = 2, YetkiAdi = "Başvuruyu Sil" },
                    new Yetki { Id = 3, YetkiAdi = "Başvuruyu Görüntüle" },
                    new Yetki { Id = 4, YetkiAdi = "Sonucu İtiraz Et" },
                    new Yetki { Id = 5, YetkiAdi = "Dosya Ekle" },
                    new Yetki { Id = 6, YetkiAdi = "Dosya Sil" },
                    new Yetki { Id = 7, YetkiAdi = "Komisyon Oluştur" },
                    new Yetki { Id = 8, YetkiAdi = "Komisyona Üye Ekle" },
                    new Yetki { Id = 9, YetkiAdi = "Komisyondan Üye Sil" },
                    new Yetki { Id = 10, YetkiAdi = "Başvuruyu Onayla" },
                    new Yetki { Id = 11, YetkiAdi = "Başvuruyu Reddet" },
                    new Yetki { Id = 12, YetkiAdi = "Kullanıcı Listele" },
                    new Yetki { Id = 13, YetkiAdi = "Başvuruları Listele" },
                    new Yetki { Id = 14, YetkiAdi = "Revize İste" },
                    new Yetki { Id = 15, YetkiAdi = "Şerh Düş" },
                    new Yetki { Id = 16, YetkiAdi = "Yetkilendirme Yap" },
                    new Yetki { Id = 17, YetkiAdi = "İstatistiksel Hesaplama Yap" }
                );
                db.SaveChanges();
            }

            // 6. ROL YETKİLERİ
            if (!db.RolYetkileri.Any())
            {
                var rolYetkiMap = new (int RolId, int[] Yetkiler)[]
                {
                    (1, new[] { 1, 2, 3, 4, 5, 6 }),
                    (2, new[] { 3, 7, 8, 9, 12, 13 }),
                    (3, new[] { 3, 10, 11, 13, 14, 15 }),
                    (4, new[] { 3, 10, 11, 13, 14, 15 }),
                    (5, new[] { 3, 7, 8, 9, 12, 13 }),
                    (6, new[] { 2, 3, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 })
                };

                foreach (var (rolId, yetkiler) in rolYetkiMap)
                {
                    foreach (var yId in yetkiler)
                    {
                        db.RolYetkileri.Add(new RolYetki { RolId = rolId, YetkiId = yId });
                    }
                }
                db.SaveChanges();
            }

            // 7. DURUM KODLARI VE TANIMLARI
            if (!db.DurumKodlari.Any())
            {
                db.DurumKodlari.AddRange(
                    new DurumKod { Id = 1, Kod = "YENI" },
                    new DurumKod { Id = 2, Kod = "INCELEME" },
                    new DurumKod { Id = 3, Kod = "ONAY" },
                    new DurumKod { Id = 4, Kod = "RED" },
                    new DurumKod { Id = 5, Kod = "REVIZE" },
                    new DurumKod { Id = 6, Kod = "TAMAMLANDI" },
                    new DurumKod { Id = 7, Kod = "ITIRAZ" }
                );
                db.SaveChanges();
            }

            if (!db.BasvuruDurumTanimlari.Any())
            {
                db.BasvuruDurumTanimlari.AddRange(
                    new BasvuruDurumTanim { Id = 1, DurumKodId = 1, DurumAciklamasi = "Yeni Başvuru" },
                    new BasvuruDurumTanim { Id = 2, DurumKodId = 2, DurumAciklamasi = "İncelemede" },
                    new BasvuruDurumTanim { Id = 3, DurumKodId = 3, DurumAciklamasi = "Onaylandı" },
                    new BasvuruDurumTanim { Id = 4, DurumKodId = 4, DurumAciklamasi = "Reddedildi" },
                    new BasvuruDurumTanim { Id = 5, DurumKodId = 5, DurumAciklamasi = "Revize İstendi" },
                    new BasvuruDurumTanim { Id = 6, DurumKodId = 6, DurumAciklamasi = "Birim Komisyonu Süreci Tamamlandı" },
                    new BasvuruDurumTanim { Id = 7, DurumKodId = 7, DurumAciklamasi = "İtiraz Edildi" }
                );
                db.SaveChanges();
            }

            // 8. KOMİSYON TÜRLERİ, ÜYELİK TÜRLERİ VE KOMİSYONLAR
            if (!db.KomisyonTurleri.Any())
            {
                db.KomisyonTurleri.AddRange(
                    new KomisyonTur { Id = 1, TurAdi = "Birim Akademik Teşvik Komisyonu" },
                    new KomisyonTur { Id = 2, TurAdi = "Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu" }
                );
                db.SaveChanges();
            }

            if (!db.KomisyonUyelikTurleri.Any())
            {
                db.KomisyonUyelikTurleri.AddRange(
                    new KomisyonUyelikTur { Id = 1, TurAdi = "Komisyon Başkanı" },
                    new KomisyonUyelikTur { Id = 2, TurAdi = "Komisyon Üyesi" }
                );
                db.SaveChanges();
            }

            if (!db.Komisyonlar.Any())
            {
                db.Komisyonlar.AddRange(
                    new Komisyon { Id = 1, KomisyonTurId = 1, FakulteId = 6, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 2, KomisyonTurId = 1, FakulteId = 1, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 3, KomisyonTurId = 1, FakulteId = 2, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 4, KomisyonTurId = 1, FakulteId = 3, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 5, KomisyonTurId = 1, FakulteId = 4, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 6, KomisyonTurId = 1, FakulteId = 5, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 7, KomisyonTurId = 1, FakulteId = 7, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 8, KomisyonTurId = 1, FakulteId = 8, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 9, KomisyonTurId = 1, FakulteId = 9, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 10, KomisyonTurId = 1, FakulteId = 10, BolumId = null, AktifMi = true },
                    new Komisyon { Id = 11, KomisyonTurId = 2, FakulteId = 6, BolumId = null, AktifMi = true }
                );
                db.SaveChanges();
            }

            // 9. KULLANICILAR VE ROLLERİ (BCrypt ile Hashlenmiş)
            if (!db.Kullanicilar.Any())
            {
                var rawSeedPassword = config["Seed:DefaultPassword"];
                if (string.IsNullOrWhiteSpace(rawSeedPassword))
                {
                    if (isDevelopment)
                    {
                        rawSeedPassword = "12345";
                    }
                    else
                    {
                        rawSeedPassword = Guid.NewGuid().ToString("N").Substring(0, 12) + "!A1";
                        Console.WriteLine($"[ATOSIS] Ilk kurulum baslangic sifresi: {rawSeedPassword}");
                    }
                }

                string hashed = BCrypt.Net.BCrypt.HashPassword(rawSeedPassword);
                var now = DateTime.Now;

                db.Kullanicilar.AddRange(
                    new Kullanici { Id = 1, Email = "ayse.yilmaz@giresun.edu.tr", SifreHash = hashed, Ad = "Ayşe", Soyad = "Yılmaz", Aktif = true, UnvanId = 1, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 2, Email = "ali.demir@giresun.edu.tr", SifreHash = hashed, Ad = "Ali", Soyad = "Demir", Aktif = true, UnvanId = 5, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 3, Email = "mehmet.oz@giresun.edu.tr", SifreHash = hashed, Ad = "Mehmet", Soyad = "Öz", Aktif = true, UnvanId = 2, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 4, Email = "elif.demir@giresun.edu.tr", SifreHash = hashed, Ad = "Elif", Soyad = "Demir", Aktif = true, UnvanId = 3, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 5, Email = "sinem.celebi@giresun.edu.tr", SifreHash = hashed, Ad = "Sinem", Soyad = "Çelebi", Aktif = true, UnvanId = 1, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 6, Email = "ahmet.yildirim@giresun.edu.tr", SifreHash = hashed, Ad = "Ahmet", Soyad = "Yıldırım", Aktif = true, UnvanId = 8, FakultesiId = 1, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 7, Email = "erkan.guler@giresun.edu.tr", SifreHash = hashed, Ad = "Erkan", Soyad = "Güler", Aktif = true, UnvanId = 3, FakultesiId = 6, BolumId = 1, CreatedAt = now },
                    new Kullanici { Id = 8, Email = "super.kullanici@giresun.edu.tr", SifreHash = hashed, Ad = "Süper", Soyad = "Kullanıcı", Aktif = true, UnvanId = 1, FakultesiId = 1, BolumId = 1, CreatedAt = now }
                );
                db.SaveChanges();
            }

            if (!db.Kullanici_Roller.Any())
            {
                db.Kullanici_Roller.AddRange(
                    new Kullanici_Roller { KullaniciId = 1, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 1, RolId = 3 },
                    new Kullanici_Roller { KullaniciId = 2, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 3, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 3, RolId = 3 },
                    new Kullanici_Roller { KullaniciId = 4, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 4, RolId = 3 },
                    new Kullanici_Roller { KullaniciId = 5, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 5, RolId = 4 },
                    new Kullanici_Roller { KullaniciId = 6, RolId = 5 },
                    new Kullanici_Roller { KullaniciId = 7, RolId = 1 },
                    new Kullanici_Roller { KullaniciId = 8, RolId = 6 }
                );
                db.SaveChanges();
            }

            if (!db.KomisyonUyeleri.Any())
            {
                db.KomisyonUyeleri.AddRange(
                    new KomisyonUye { KomisyonId = 1, KullaniciId = 1, UyelikTuruId = 1, AktifMi = true },
                    new KomisyonUye { KomisyonId = 1, KullaniciId = 3, UyelikTuruId = 2, AktifMi = true },
                    new KomisyonUye { KomisyonId = 1, KullaniciId = 4, UyelikTuruId = 2, AktifMi = true },
                    new KomisyonUye { KomisyonId = 11, KullaniciId = 5, UyelikTuruId = 2, AktifMi = true }
                );
                db.SaveChanges();
            }

            // 10. AKADEMİK DÖNEM VE SÜREÇ TAKVİMİ
            if (!db.AkademikDonemler.Any())
            {
                db.AkademikDonemler.Add(new AkademikDonem
                {
                    Id = 1,
                    DonemAdi = "2024 Yılı Akademik Teşvik Dönemi",
                    BaslangicTarihi = new DateTime(2025, 1, 1),
                    BitisTarihi = new DateTime(2026, 2, 1),
                    AktifMi = true
                });
                db.SaveChanges();
            }

            if (!db.SurecTakvimleri.Any())
            {
                db.SurecTakvimleri.Add(new SurecTakvimi
                {
                    Id = 1,
                    DonemId = 1,
                    BasvuruBaslangic = new DateTime(2025, 1, 5, 0, 0, 0),
                    BasvuruBitis = new DateTime(2025, 1, 15, 23, 59, 59),
                    BirimIncelemeBaslangic = new DateTime(2025, 1, 16, 0, 0, 0),
                    BirimIncelemeBitis = new DateTime(2025, 1, 19, 23, 59, 59),
                    BirimEvrakTeslimBaslangic = new DateTime(2000, 1, 1),
                    BirimEvrakTeslimBitis = new DateTime(2000, 1, 1),
                    BirimEvrakTeslimSon = new DateTime(2025, 1, 20, 17, 0, 0),
                    AtddikIlkIncelemeBaslangic = new DateTime(2025, 1, 21, 0, 0, 0),
                    AtddikIlkIncelemeBitis = new DateTime(2025, 1, 23, 23, 59, 59),
                    OnSonucIlanBaslangic = new DateTime(2000, 1, 1),
                    OnSonucIlanBitis = new DateTime(2000, 1, 1),
                    OnSonucIlanTarihi = new DateTime(2025, 1, 26, 9, 0, 0),
                    ItirazBaslangic = new DateTime(2025, 1, 27, 0, 0, 0),
                    ItirazBitis = new DateTime(2025, 2, 2, 23, 59, 59),
                    ItirazDegerlendirmeBaslangic = new DateTime(2025, 2, 3, 0, 0, 0),
                    ItirazDegerlendirmeBitis = new DateTime(2025, 2, 5, 23, 59, 59),
                    KesinSonucIlanTarihi = new DateTime(2025, 2, 6, 9, 0, 0)
                });
                db.SaveChanges();
            }

            // 11. YARDIMCI FORMLAR VE PORTAL İLETİŞİMİ
            if (!db.Duyurular.Any(d => d.Kategori == "FORM"))
            {
                var now = DateTime.Now;
                db.Duyurular.AddRange(
                    new Duyuru { Baslik = "Akademik Teşvik Ödeneği Süreç Takvimi", Icerik = "", Url = "https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Sure%C3%A7%20Takvimi%202025%20-%20Online.pdf", Kategori = "FORM", OlusturmaTarihi = now },
                    new Duyuru { Baslik = "Akademik Teşvik Ödeneği Yönetmeliği", Icerik = "", Url = "https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Yonetmeligi%202018_11834%20ve%202020_2043%20-%20Copy%201.pdf", Kategori = "FORM", OlusturmaTarihi = now },
                    new Duyuru { Baslik = "GRÜ Akademik Teşvik Ödeneği Başvuru Kılavuzu", Icerik = "", Url = "https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/GRU%20Akademik%20Tesvik%20Odenegi%20Basvuru%20Kilavuzu%202025%20ver%201.pdf", Kategori = "FORM", OlusturmaTarihi = now },
                    new Duyuru { Baslik = "Akademik Teşvik Ödeneği Başvurusu Aydınlatma Metni", Icerik = "", Url = "https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/KVKK%20Mevzuat%20Uyarinca%20AT%20Odenegi%20Basvurusu%20Aydinlatma%20Metni%202025.pdf", Kategori = "FORM", OlusturmaTarihi = now }
                );
                db.SaveChanges();
            }

            if (!db.PortalIletisimAyarlari.Any())
            {
                db.PortalIletisimAyarlari.Add(new PortalIletisim
                {
                    Id = 1,
                    GuncellemeTarihi = DateTime.Now
                });
                db.SaveChanges();
            }
        }
    }
}