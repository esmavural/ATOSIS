using System;
using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Data
{
    public static class DbMigration202612PortalIletisim
    {
        public static void Apply(AppDbContext db)
        {
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS `PortalIletisimAyarlari` (
                  `Id` int NOT NULL AUTO_INCREMENT,
                  `KurumAdi` varchar(200) CHARACTER SET utf8mb4 NOT NULL DEFAULT '',
                  `Adres` varchar(400) CHARACTER SET utf8mb4 NOT NULL DEFAULT '',
                  `Eposta` varchar(150) CHARACTER SET utf8mb4 NOT NULL DEFAULT '',
                  `Telefon` varchar(50) CHARACTER SET utf8mb4 NOT NULL DEFAULT '',
                  `Faks` varchar(50) CHARACTER SET utf8mb4 NOT NULL DEFAULT '',
                  `WebSiteUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `FacebookUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `XUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `LinkedInUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `InstagramUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `YouTubeUrl` varchar(300) CHARACTER SET utf8mb4 NULL,
                  `GuncellemeTarihi` datetime(6) NOT NULL,
                  PRIMARY KEY (`Id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
                """);

            db.Database.ExecuteSqlRaw("""
                INSERT INTO `PortalIletisimAyarlari`
                (`KurumAdi`, `Adres`, `Eposta`, `Telefon`, `Faks`, `WebSiteUrl`, `FacebookUrl`, `XUrl`, `LinkedInUrl`, `InstagramUrl`, `YouTubeUrl`, `GuncellemeTarihi`)
                SELECT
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
                WHERE NOT EXISTS (SELECT 1 FROM `PortalIletisimAyarlari`);
                """);

            // Daha önce eski varsayılan değerlerle oluşmuş kayıt varsa güncel adreslere geçir
            db.Database.ExecuteSqlRaw("""
                UPDATE `PortalIletisimAyarlari`
                SET
                    `FacebookUrl` = CASE WHEN `FacebookUrl` IN ('https://www.facebook.com/grubasinhaber/', '') OR `FacebookUrl` IS NULL THEN 'https://www.facebook.com/giresununv' ELSE `FacebookUrl` END,
                    `XUrl` = CASE WHEN `XUrl` = '' OR `XUrl` IS NULL THEN 'https://x.com/giresununv' ELSE `XUrl` END,
                    `LinkedInUrl` = CASE WHEN `LinkedInUrl` = '' OR `LinkedInUrl` IS NULL THEN 'https://www.linkedin.com/school/giresununv/posts/' ELSE `LinkedInUrl` END,
                    `InstagramUrl` = CASE WHEN `InstagramUrl` IN ('https://www.instagram.com/giresununiv/', 'https://www.instagram.com/giresununiv', '') OR `InstagramUrl` IS NULL THEN 'https://www.instagram.com/giresununv' ELSE `InstagramUrl` END,
                    `YouTubeUrl` = CASE WHEN `YouTubeUrl` IN ('https://www.youtube.com/@giresununv', '') OR `YouTubeUrl` IS NULL THEN 'https://www.youtube.com/channel/UCM5yIpXV4MXeiQUCWLSlLFg' ELSE `YouTubeUrl` END
                WHERE `Id` = 1;
                """);
        }
    }
}