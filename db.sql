DROP DATABASE IF EXISTS `atosis`;

CREATE DATABASE `atosis`
  DEFAULT CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE `atosis`;

-- ============================================================
-- 1. TEMEL TANIM TABLOLARI
-- ============================================================

CREATE TABLE `Unvanlar` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `UnvanAdi` VARCHAR(100) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Unvanlar` (`Id`, `UnvanAdi`) VALUES
(1, 'Profesör Dr.'),
(2, 'Doçent Dr.'),
(3, 'Doktor Öğretim Üyesi'),
(4, 'Araştırma Görevlisi Dr.'),
(5, 'Araştırma Görevlisi'),
(6, 'Öğretim Görevlisi Dr.'),
(7, 'Öğretim Görevlisi'),
(8, 'Sekreterya');

CREATE TABLE `Fakulteler` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Fakultesi` VARCHAR(150) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Fakulteler` (`Id`, `Fakultesi`) VALUES
(1, 'Eğitim Bilimleri'),
(2, 'Fen Bilimleri ve Matematik'),
(3, 'Filoloji'),
(4, 'Güzel Sanatlar'),
(5, 'İlahiyat'),
(6, 'Mühendislik'),
(7, 'Sağlık Bilimleri'),
(8, 'Sosyal, Beşeri ve İdari Bilimler'),
(9, 'Ziraat, Orman ve Su Ürünleri'),
(10, 'Spor Bilimleri');

CREATE TABLE `Bolumler` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Bolum` VARCHAR(150) NOT NULL,
    `FakultesiId` INT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_Bolumler_Fakulteler` FOREIGN KEY (`FakultesiId`) REFERENCES `Fakulteler` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Bolumler` (`Id`, `Bolum`, `FakultesiId`) VALUES
(1, 'Bilgisayar Mühendisliği', 6),
(2, 'Makine Mühendisliği', 6),
(3, 'Matematik', 2),
(4, 'Fizik', 2),
(5, 'Kimya', 2),
(6, 'Türk Dili ve Edebiyatı', 3);

-- ============================================================
-- 2. KULLANICILAR, ROLLER VE YETKİLER
-- ============================================================

CREATE TABLE `Kullanicilar` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Email` VARCHAR(255) NOT NULL,
    `SifreHash` VARCHAR(255) NOT NULL,
    `Ad` VARCHAR(100) NULL,
    `Soyad` VARCHAR(100) NULL,
    `Aktif` BIT(1) NOT NULL DEFAULT b'1',
    `UnvanId` INT NULL,
    `FakultesiId` INT NULL,
    `BolumId` INT NULL,
    `Cinsiyet` VARCHAR(20) NULL,
    `DogumTarihi` DATETIME(6) NULL,
    `CreatedAt` DATETIME DEFAULT CURRENT_TIMESTAMP,
    `UpdatedAt` DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    `SonGiris` DATETIME NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `UQ_Kullanicilar_Email` (`Email`),
    CONSTRAINT `FK_Kullanicilar_Unvanlar` FOREIGN KEY (`UnvanId`) REFERENCES `Unvanlar` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_Kullanicilar_Fakulteler` FOREIGN KEY (`FakultesiId`) REFERENCES `Fakulteler` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_Kullanicilar_Bolumler` FOREIGN KEY (`BolumId`) REFERENCES `Bolumler` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Kullanicilar` (`Id`, `Email`, `SifreHash`, `Ad`, `Soyad`, `Aktif`, `UnvanId`, `FakultesiId`, `BolumId`) VALUES
(1, 'ayse.yilmaz@giresun.edu.tr', '12345', 'Ayşe', 'Yılmaz', 1, 1, 6, 1),
(2, 'ali.demir@giresun.edu.tr', '12345', 'Ali', 'Demir', 1, 5, 6, 1),
(3, 'mehmet.oz@giresun.edu.tr', '12345', 'Mehmet', 'Öz', 1, 2, 6, 1),
(4, 'elif.demir@giresun.edu.tr', '12345', 'Elif', 'Demir', 1, 3, 6, 1),
(5, 'sinem.celebi@giresun.edu.tr', '12345', 'Sinem', 'Çelebi', 1, 1, 6, 1),
(6, 'ahmet.yildirim@giresun.edu.tr', '12345', 'Ahmet', 'Yıldırım', 1, 8, 1, 1),
(7, 'erkan.guler@giresun.edu.tr', '12345', 'Erkan', 'Güler', 1, 3, 6, 1),
(8, 'super.kullanici@giresun.edu.tr', '12345', 'Süper', 'Kullanıcı', 1, 1, 1, 1);

CREATE TABLE `Roller` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `RolAdi` VARCHAR(100) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Roller` (`Id`, `RolAdi`) VALUES
(1, 'Standart Kullanıcı'),
(2, 'Yetkili Kullanıcı'),
(3, 'Birim Komisyon Üyesi'),
(4, 'Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu'),
(5, 'Sekreterya'),
(6, 'Süper Kullanıcı');

CREATE TABLE `Kullanici_Roller` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KullaniciId` INT NOT NULL,
    `RolId` INT NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_KullaniciRoller_Kullanicilar` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_KullaniciRoller_Roller` FOREIGN KEY (`RolId`) REFERENCES `Roller` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Kullanici_Roller` (`KullaniciId`, `RolId`) VALUES
(1, 1), (1, 3),
(2, 1),
(3, 1), (3, 3),
(4, 1), (4, 3),
(5, 1), (5, 4),
(6, 5),
(7, 1),
(8, 6);

CREATE TABLE `Yetkiler` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `YetkiAdi` VARCHAR(150) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Yetkiler` (`Id`, `YetkiAdi`) VALUES
(1, 'Başvuru Yap'),
(2, 'Başvuruyu Sil'),
(3, 'Başvuruyu Görüntüle'),
(4, 'Sonucu İtiraz Et'),
(5, 'Dosya Ekle'),
(6, 'Dosya Sil'),
(7, 'Komisyon Oluştur'),
(8, 'Komisyona Üye Ekle'),
(9, 'Komisyondan Üye Sil'),
(10, 'Başvuruyu Onayla'),
(11, 'Başvuruyu Reddet'),
(12, 'Kullanıcı Listele'),
(13, 'Başvuruları Listele'),
(14, 'Revize İste'),
(15, 'Şerh Düş'),
(16, 'Yetkilendirme Yap'),
(17, 'İstatistiksel Hesaplama Yap');

CREATE TABLE `Rol_Yetkileri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `RolId` INT NOT NULL,
    `YetkiId` INT NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_RolYetkileri_Roller` FOREIGN KEY (`RolId`) REFERENCES `Roller` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_RolYetkileri_Yetkiler` FOREIGN KEY (`YetkiId`) REFERENCES `Yetkiler` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Rol_Yetkileri` (`RolId`, `YetkiId`) VALUES
(1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (1, 6),
(2, 3), (2, 7), (2, 8), (2, 9), (2, 12), (2, 13),
(3, 3), (3, 10), (3, 11), (3, 13), (3, 14), (3, 15),
(4, 3), (4, 10), (4, 11), (4, 13), (4, 14), (4, 15),
(5, 3), (5, 7), (5, 8), (5, 9), (5, 12), (5, 13),
(6, 2), (6, 3), (6, 7), (6, 8), (6, 9), (6, 10), (6, 11), (6, 12), (6, 13), (6, 14), (6, 15), (6, 16), (6, 17);

-- ============================================================
-- 3. DÖNEM, SÜREÇ TAKVİMİ VE DURUM TANIMLARI
-- ============================================================

CREATE TABLE `Akademik_Donemler` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `DonemAdi` VARCHAR(150) NOT NULL,
    `BaslangicTarihi` DATETIME NOT NULL,
    `BitisTarihi` DATETIME NOT NULL,
    `AktifMi` TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Akademik_Donemler` (`Id`, `DonemAdi`, `BaslangicTarihi`, `BitisTarihi`, `AktifMi`) VALUES
(1, '2024 Yılı Akademik Teşvik Dönemi', '2025-01-01 00:00:00', '2026-02-01 00:00:00', 1);

CREATE TABLE `SurecTakvimleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `DonemId` INT NOT NULL,
    `BasvuruBaslangic` DATETIME NOT NULL,
    `BasvuruBitis` DATETIME NOT NULL,
    `BirimIncelemeBaslangic` DATETIME NOT NULL,
    `BirimIncelemeBitis` DATETIME NOT NULL,
    `BirimEvrakTeslimBaslangic` DATETIME NOT NULL DEFAULT '2000-01-01 00:00:00',
    `BirimEvrakTeslimBitis` DATETIME NOT NULL DEFAULT '2000-01-01 00:00:00',
    `BirimEvrakTeslimSon` DATETIME NOT NULL,
    `AtddikIlkIncelemeBaslangic` DATETIME NOT NULL,
    `AtddikIlkIncelemeBitis` DATETIME NOT NULL,
    `OnSonucIlanBaslangic` DATETIME NOT NULL DEFAULT '2000-01-01 00:00:00',
    `OnSonucIlanBitis` DATETIME NOT NULL DEFAULT '2000-01-01 00:00:00',
    `OnSonucIlanTarihi` DATETIME NOT NULL,
    `ItirazBaslangic` DATETIME NOT NULL,
    `ItirazBitis` DATETIME NOT NULL,
    `ItirazDegerlendirmeBaslangic` DATETIME NOT NULL,
    `ItirazDegerlendirmeBitis` DATETIME NOT NULL,
    `KesinSonucIlanTarihi` DATETIME NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_SurecTakvimleri_Donem` FOREIGN KEY (`DonemId`) REFERENCES `Akademik_Donemler` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `SurecTakvimleri` (
    `Id`, `DonemId`, `BasvuruBaslangic`, `BasvuruBitis`,
    `BirimIncelemeBaslangic`, `BirimIncelemeBitis`,
    `BirimEvrakTeslimBaslangic`, `BirimEvrakTeslimBitis`, `BirimEvrakTeslimSon`,
    `AtddikIlkIncelemeBaslangic`, `AtddikIlkIncelemeBitis`,
    `OnSonucIlanBaslangic`, `OnSonucIlanBitis`, `OnSonucIlanTarihi`,
    `ItirazBaslangic`, `ItirazBitis`,
    `ItirazDegerlendirmeBaslangic`, `ItirazDegerlendirmeBitis`, `KesinSonucIlanTarihi`
) VALUES (
    1, 1, '2025-01-05 00:00:00', '2025-01-15 23:59:59',
    '2025-01-16 00:00:00', '2025-01-19 23:59:59',
    '2000-01-01 00:00:00', '2000-01-01 00:00:00', '2025-01-20 17:00:00',
    '2025-01-21 00:00:00', '2025-01-23 23:59:59',
    '2000-01-01 00:00:00', '2000-01-01 00:00:00', '2025-01-26 09:00:00',
    '2025-01-27 00:00:00', '2025-02-02 23:59:59',
    '2025-02-03 00:00:00', '2025-02-05 23:59:59', '2025-02-06 09:00:00'
);

CREATE TABLE `Durum_Kodlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Kod` VARCHAR(50) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Durum_Kodlari` (`Id`, `Kod`) VALUES
(1, 'YENI'),
(2, 'INCELEME'),
(3, 'ONAY'),
(4, 'RED'),
(5, 'REVIZE'),
(6, 'TAMAMLANDI'),
(7, 'ITIRAZ');

CREATE TABLE `Basvuru_Durum_Tanimlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `DurumKodId` INT NOT NULL,
    `DurumAciklamasi` VARCHAR(255) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_BasvuruDurumTanimlari_DurumKod` FOREIGN KEY (`DurumKodId`) REFERENCES `Durum_Kodlari` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Basvuru_Durum_Tanimlari` (`Id`, `DurumKodId`, `DurumAciklamasi`) VALUES
(1, 1, 'Yeni Başvuru'),
(2, 2, 'İncelemede'),
(3, 3, 'Onaylandı'),
(4, 4, 'Reddedildi'),
(5, 5, 'Revize İstendi'),
(6, 6, 'Birim Komisyonu Süreci Tamamlandı'),
(7, 7, 'İtiraz Edildi');

-- ============================================================
-- 4. KOMİSYON YAPISI
-- ============================================================

CREATE TABLE `Komisyon_Turleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `TurAdi` VARCHAR(150) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Komisyon_Turleri` (`Id`, `TurAdi`) VALUES
(1, 'Birim Akademik Teşvik Komisyonu'),
(2, 'Akademik Teşvik Düzenleme, Denetleme ve İtiraz Komisyonu');

CREATE TABLE `Komisyonlar` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KomisyonTurId` INT NOT NULL,
    `FakulteId` INT NULL,
    `BolumId` INT NULL,
    `AktifMi` TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_Komisyonlar_KomisyonTur` FOREIGN KEY (`KomisyonTurId`) REFERENCES `Komisyon_Turleri` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Komisyonlar_Fakulte` FOREIGN KEY (`FakulteId`) REFERENCES `Fakulteler` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_Komisyonlar_Bolum` FOREIGN KEY (`BolumId`) REFERENCES `Bolumler` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Komisyonlar` (`Id`, `KomisyonTurId`, `FakulteId`, `BolumId`, `AktifMi`) VALUES
(1, 1, 6, NULL, 1),
(2, 1, 1, NULL, 1),
(3, 1, 2, NULL, 1),
(4, 1, 3, NULL, 1),
(5, 1, 4, NULL, 1),
(6, 1, 5, NULL, 1),
(7, 1, 7, NULL, 1),
(8, 1, 8, NULL, 1),
(9, 1, 9, NULL, 1),
(10, 1, 10, NULL, 1),
(11, 2, 6, NULL, 1);

CREATE TABLE `Komisyon_Uyelik_Turleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `TurAdi` VARCHAR(100) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Komisyon_Uyelik_Turleri` (`Id`, `TurAdi`) VALUES
(1, 'Komisyon Başkanı'),
(2, 'Komisyon Üyesi');

CREATE TABLE `Komisyon_Uyeleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KomisyonId` INT NOT NULL,
    `KullaniciId` INT NOT NULL,
    `UyelikTuruId` INT NOT NULL,
    `AktifMi` TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_KomisyonUyeleri_Komisyon` FOREIGN KEY (`KomisyonId`) REFERENCES `Komisyonlar` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_KomisyonUyeleri_Kullanici` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_KomisyonUyeleri_UyelikTuru` FOREIGN KEY (`UyelikTuruId`) REFERENCES `Komisyon_Uyelik_Turleri` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Komisyon_Uyeleri` (`KomisyonId`, `KullaniciId`, `UyelikTuruId`, `AktifMi`) VALUES
(1, 1, 1, 1),
(1, 3, 2, 1),
(1, 4, 2, 1),
(11, 5, 2, 1);

-- ============================================================
-- 5. BAŞVURU SÜRECİ TABLOLARI
-- ============================================================

CREATE TABLE `Basvurular` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvuruKod` VARCHAR(20) NULL,
    `KullaniciId` INT NOT NULL,
    `DonemId` INT NOT NULL,
    `DurumId` INT NOT NULL,
    `BeyanEdilenPuan` DECIMAL(6,2) NULL,
    `OnaylananPuan` DECIMAL(6,2) NULL,
    `OlusturulmaTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    `GuncellemeTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    `KomisyonKararId` INT NULL COMMENT '3: Onay, 4: Red, 5: Revize - Başkanın son kararı',
    `SonKararTarihi` DATETIME NULL,
    `SonKararAciklama` TEXT NULL,
    `BeyanOnay` TINYINT(1) NOT NULL DEFAULT 0,
    `BirimRevizeSayisi` INT NOT NULL DEFAULT 0,
    `AtddikRevizeSayisi` INT NOT NULL DEFAULT 0,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_Basvurular_Kullanici` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Basvurular_Donem` FOREIGN KEY (`DonemId`) REFERENCES `Akademik_Donemler` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Basvurular_Durum` FOREIGN KEY (`DurumId`) REFERENCES `Basvuru_Durum_Tanimlari` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `BasvuruFaaliyetleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvurularId` INT NOT NULL,
    `KategoriKodu` VARCHAR(40) NOT NULL DEFAULT '',
    `MaddeKodu` VARCHAR(40) NOT NULL DEFAULT '',
    `FaaliyetAdi` VARCHAR(500) NOT NULL,
    `Detay` VARCHAR(1500) NULL,
    `Yil` INT NOT NULL DEFAULT 0,
    `KisiSayisi` INT NOT NULL DEFAULT 1,
    `YazarSirasi` INT NOT NULL DEFAULT 1,
    `BeyanPuan` DECIMAL(6,2) NOT NULL DEFAULT 0.00,
    `OnayPuan` DECIMAL(6,2) NULL,
    `Durum` VARCHAR(30) NOT NULL DEFAULT 'Beklemede',
    `RevizeNotu` VARCHAR(1000) NULL,
    `RevizeCevabi` VARCHAR(1000) NULL,
    `YoksisKaynakli` TINYINT(1) NOT NULL DEFAULT 0,
    `OlusturulmaTarihi` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_BasvuruFaaliyetleri_BasvurularId` (`BasvurularId`),
    CONSTRAINT `FK_BasvuruFaaliyetleri_Basvurular` FOREIGN KEY (`BasvurularId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `BasvuruFaaliyetDegerlendirmeleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvurularId` INT NOT NULL,
    `BasvuruFaaliyetId` INT NOT NULL,
    `KullaniciId` INT NOT NULL,
    `RolId` INT NOT NULL,
    `Durum` VARCHAR(30) NOT NULL DEFAULT 'Beklemede',
    `OnayPuan` DECIMAL(6,2) NULL,
    `RevizeNotu` VARCHAR(1000) NULL,
    `RevizeCevabi` VARCHAR(2000) NULL,
    `Tarih` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `UX_Faaliyet_Kullanici_Rol` (`BasvuruFaaliyetId`, `KullaniciId`, `RolId`),
    KEY `IX_BFD_BasvurularId` (`BasvurularId`),
    CONSTRAINT `FK_BFD_Basvurular` FOREIGN KEY (`BasvurularId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_BFD_Faaliyet` FOREIGN KEY (`BasvuruFaaliyetId`) REFERENCES `BasvuruFaaliyetleri` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Basvuru_Dosyalari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvurularId` INT NOT NULL,
    `BasvuruFaaliyetId` INT NULL,
    `DosyaYolu` VARCHAR(500) NOT NULL,
    `DosyaAdi` VARCHAR(255) NULL,
    `DosyaTuru` VARCHAR(50) NULL,
    `YuklemeTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    `RevizeNotu` TEXT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_BasvuruDosyalari_Basvurular` FOREIGN KEY (`BasvurularId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Basvuru_Hareketleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvuruId` INT NOT NULL,
    `IslemYapanKullaniciId` INT NOT NULL,
    `EskiDurumId` INT NULL,
    `YeniDurumId` INT NOT NULL,
    `Aciklama` TEXT NULL,
    `IslemTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_BasvuruHareketleri_Basvuru` FOREIGN KEY (`BasvuruId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_BasvuruHareketleri_Kullanici` FOREIGN KEY (`IslemYapanKullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_BasvuruHareketleri_EskiDurum` FOREIGN KEY (`EskiDurumId`) REFERENCES `Basvuru_Durum_Tanimlari` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_BasvuruHareketleri_YeniDurum` FOREIGN KEY (`YeniDurumId`) REFERENCES `Basvuru_Durum_Tanimlari` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Basvuru_Degerlendirme_Notlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvuruId` INT NOT NULL,
    `Aciklama` TEXT NULL,
    `IslemTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    `DurumId` INT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_DegerlendirmeNotlari_Basvuru` FOREIGN KEY (`BasvuruId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_DegerlendirmeNotlari_Durum` FOREIGN KEY (`DurumId`) REFERENCES `Basvuru_Durum_Tanimlari` (`Id`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Komisyon_Degerlendirmeleri` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvuruId` INT NOT NULL,
    `KomisyonUyeId` INT NOT NULL,
    `KararId` INT NOT NULL,
    `Aciklama` TEXT NULL,
    `DegerlendirmeTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `UQ_BasvuruUye` (`BasvuruId`, `KomisyonUyeId`),
    CONSTRAINT `FK_KomisyonDeg_Basvuru` FOREIGN KEY (`BasvuruId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_KomisyonDeg_KomisyonUye` FOREIGN KEY (`KomisyonUyeId`) REFERENCES `Komisyon_Uyeleri` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `BasvuruRevizeMesajlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `BasvuruId` INT NOT NULL,
    `BasvuruFaaliyetId` INT NULL,
    `GonderenKullaniciId` INT NOT NULL,
    `AliciKullaniciId` INT NOT NULL,
    `GonderenRol` VARCHAR(20) NOT NULL DEFAULT 'KOMISYON',
    `Mesaj` VARCHAR(1500) NOT NULL,
    `TaslakMi` TINYINT(1) NOT NULL DEFAULT 0,
    `OlusturulmaTarihi` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_BasvuruRevizeMesajlari_BasvuruId` (`BasvuruId`),
    KEY `IX_BasvuruRevizeMesajlari_Taraflar` (`BasvuruId`, `GonderenKullaniciId`, `AliciKullaniciId`),
    CONSTRAINT `FK_RevizeMesaj_Basvurular` FOREIGN KEY (`BasvuruId`) REFERENCES `Basvurular` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ============================================================
-- 6. BİLDİRİM, İSTİSNA, YÖKSİS, PORTAL VE LOG TABLOLARI
-- ============================================================

CREATE TABLE `Bildirimler` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KullaniciId` INT NOT NULL,
    `BasvuruId` INT NULL,
    `Tip` VARCHAR(50) NOT NULL DEFAULT '',
    `Baslik` VARCHAR(200) NOT NULL,
    `Mesaj` VARCHAR(1000) NOT NULL,
    `HedefView` VARCHAR(50) NOT NULL DEFAULT 'dashboard',
    `HedefRolId` INT NULL,
    `OkunduMu` TINYINT(1) NOT NULL DEFAULT 0,
    `OlusturmaTarihi` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_Bildirimler_KullaniciId` (`KullaniciId`),
    KEY `IX_Bildirimler_OkunduMu` (`KullaniciId`, `OkunduMu`),
    CONSTRAINT `FK_Bildirimler_Kullanici` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_Bildirimler_Basvuru` FOREIGN KEY (`BasvuruId`) REFERENCES `Basvurular` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `BireyselSureIstisnalari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KullaniciId` INT NOT NULL,
    `IslemTuru` VARCHAR(30) NOT NULL,
    `BaslangicTarihi` DATETIME(6) NOT NULL,
    `BitisTarihi` DATETIME(6) NOT NULL,
    `Aciklama` VARCHAR(500) NOT NULL,
    `TanimlayanKullaniciId` INT NOT NULL,
    `TanimlayanRolAdi` VARCHAR(50) NOT NULL DEFAULT '',
    `OlusturmaTarihi` DATETIME(6) NOT NULL,
    `AktifMi` TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (`Id`),
    KEY `IX_BireyselSureIstisnalari_KullaniciId` (`KullaniciId`, `IslemTuru`, `AktifMi`),
    CONSTRAINT `FK_BireyselSureIstisnalari_Kullanici` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `YoksisAktarimKayitlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KullaniciId` INT NOT NULL,
    `AramaMetni` VARCHAR(300) NOT NULL,
    `ArastirmaciAdi` VARCHAR(300) NULL,
    `FaaliyetlerJson` LONGTEXT NOT NULL,
    `OlusturulmaTarihi` DATETIME(6) NOT NULL,
    `GuncellenmeTarihi` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`),
    UNIQUE KEY `UQ_YoksisAktarim_Kullanici_Arama` (`KullaniciId`, `AramaMetni`(191)),
    KEY `IX_YoksisAktarim_KullaniciId` (`KullaniciId`),
    CONSTRAINT `FK_YoksisAktarim_Kullanici` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Duyurular` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Baslik` VARCHAR(200) NOT NULL,
    `Icerik` TEXT NOT NULL,
    `Url` VARCHAR(2000) NULL,
    `Kategori` VARCHAR(30) NOT NULL DEFAULT 'DUYURU',
    `OlusturmaTarihi` DATETIME DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `Duyurular` (`Baslik`, `Icerik`, `Url`, `Kategori`, `OlusturmaTarihi`) VALUES
('Akademik Teşvik Ödeneği Süreç Takvimi', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Sure%C3%A7%20Takvimi%202025%20-%20Online.pdf', 'FORM', NOW()),
('Akademik Teşvik Ödeneği Yönetmeliği', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Yonetmeligi%202018_11834%20ve%202020_2043%20-%20Copy%201.pdf', 'FORM', NOW()),
('GRÜ Akademik Teşvik Ödeneği Başvuru Kılavuzu', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/GRU%20Akademik%20Tesvik%20Odenegi%20Basvuru%20Kilavuzu%202025%20ver%201.pdf', 'FORM', NOW()),
('Akademik Teşvik Ödeneği Başvurusu Aydınlatma Metni', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/KVKK%20Mevzuat%20Uyarinca%20AT%20Odenegi%20Basvurusu%20Aydinlatma%20Metni%202025.pdf', 'FORM', NOW());

CREATE TABLE `PortalIletisimAyarlari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KurumAdi` VARCHAR(200) NOT NULL DEFAULT '',
    `Adres` VARCHAR(400) NOT NULL DEFAULT '',
    `Eposta` VARCHAR(150) NOT NULL DEFAULT '',
    `Telefon` VARCHAR(50) NOT NULL DEFAULT '',
    `Faks` VARCHAR(50) NOT NULL DEFAULT '',
    `WebSiteUrl` VARCHAR(300) NULL,
    `FacebookUrl` VARCHAR(300) NULL,
    `XUrl` VARCHAR(300) NULL,
    `LinkedInUrl` VARCHAR(300) NULL,
    `InstagramUrl` VARCHAR(300) NULL,
    `YouTubeUrl` VARCHAR(300) NULL,
    `GuncellemeTarihi` DATETIME(6) NOT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO `PortalIletisimAyarlari` (
    `Id`, `KurumAdi`, `Adres`, `Eposta`, `Telefon`, `Faks`,
    `WebSiteUrl`, `FacebookUrl`, `XUrl`, `LinkedInUrl`, `InstagramUrl`, `YouTubeUrl`, `GuncellemeTarihi`
) VALUES (
    1,
    'Giresun Üniversitesi Rektörlüğü',
    'Gaziler Mahallesi, Prof. Ahmet Taner Kışlalı Caddesi, No: 48, 28200 Merkez/Giresun',
    'genelsekreterlik@giresun.edu.tr',
    '0 (454) 310 10 00',
    '0 (454) 310 11 19',
    'https://www.giresun.edu.tr',
    'https://www.facebook.com/giresununv',
    'https://x.com/giresununv',
    'https://www.linkedin.com/school/giresununv/posts/',
    'https://www.instagram.com/giresununv',
    'https://www.youtube.com/channel/UCM5yIpXV4MXeiQUCWLSlLFg',
    NOW()
);

CREATE TABLE `SistemLoglari` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `KullaniciId` INT NULL,
    `Islem` VARCHAR(100) NOT NULL,
    `Detay` TEXT NOT NULL,
    `TabloAdi` VARCHAR(50) NULL,
    `KayitId` INT NULL,
    `Tarih` DATETIME NOT NULL,
    `IpAdresi` VARCHAR(45) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_SistemLoglari_Kullanicilar` FOREIGN KEY (`KullaniciId`) REFERENCES `Kullanicilar` (`Id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `SystemLogs` (
    `Id` INT NOT NULL AUTO_INCREMENT,
    `Level` VARCHAR(50) NULL,
    `Message` LONGTEXT NULL,
    `StackTrace` LONGTEXT NULL,
    `Timestamp` DATETIME NOT NULL,
    `UserId` VARCHAR(100) NULL,
    `IpAddress` VARCHAR(50) NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;