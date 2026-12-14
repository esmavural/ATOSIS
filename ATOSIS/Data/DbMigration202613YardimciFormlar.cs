using System;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Data
{
    public static class DbMigration202613YardimciFormlar
    {
        public static void Apply(AppDbContext db)
        {
            var conn = db.Database.GetDbConnection();
            bool openedHere = false;
            try
            {
                if (conn.State != ConnectionState.Open) { conn.Open(); openedHere = true; }
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE()
                      AND TABLE_NAME = 'Duyurular'
                      AND COLUMN_NAME = 'Kategori';
                    """;
                if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
                {
                    db.Database.ExecuteSqlRaw(
                        "ALTER TABLE `Duyurular` ADD COLUMN `Kategori` varchar(30) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'DUYURU';");
                }
            }
            finally
            {
                if (openedHere && conn.State == ConnectionState.Open) conn.Close();
            }

            db.Database.ExecuteSqlRaw("""
                INSERT INTO `Duyurular` (`Baslik`, `Icerik`, `Url`, `Kategori`, `OlusturmaTarihi`)
                SELECT 'Akademik Teşvik Ödeneği Süreç Takvimi', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Sure%C3%A7%20Takvimi%202025%20-%20Online.pdf', 'FORM', NOW()
                WHERE NOT EXISTS (SELECT 1 FROM `Duyurular` WHERE `Kategori` = 'FORM' AND `Baslik` = 'Akademik Teşvik Ödeneği Süreç Takvimi');

                INSERT INTO `Duyurular` (`Baslik`, `Icerik`, `Url`, `Kategori`, `OlusturmaTarihi`)
                SELECT 'Akademik Teşvik Ödeneği Yönetmeliği', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/Akademik%20Tesvik%20Odenegi%20Yonetmeligi%202018_11834%20ve%202020_2043%20-%20Copy%201.pdf', 'FORM', NOW()
                WHERE NOT EXISTS (SELECT 1 FROM `Duyurular` WHERE `Kategori` = 'FORM' AND `Baslik` = 'Akademik Teşvik Ödeneği Yönetmeliği');

                INSERT INTO `Duyurular` (`Baslik`, `Icerik`, `Url`, `Kategori`, `OlusturmaTarihi`)
                SELECT 'GRÜ Akademik Teşvik Ödeneği Başvuru Kılavuzu', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/GRU%20Akademik%20Tesvik%20Odenegi%20Basvuru%20Kilavuzu%202025%20ver%201.pdf', 'FORM', NOW()
                WHERE NOT EXISTS (SELECT 1 FROM `Duyurular` WHERE `Kategori` = 'FORM' AND `Baslik` = 'GRÜ Akademik Teşvik Ödeneği Başvuru Kılavuzu');

                INSERT INTO `Duyurular` (`Baslik`, `Icerik`, `Url`, `Kategori`, `OlusturmaTarihi`)
                SELECT 'Akademik Teşvik Ödeneği Başvurusu Aydınlatma Metni', '', 'https://www.giresun.edu.tr/Files/ckFiles/giresun-edu-tr/KVKK%20Mevzuat%20Uyarinca%20AT%20Odenegi%20Basvurusu%20Aydinlatma%20Metni%202025.pdf', 'FORM', NOW()
                WHERE NOT EXISTS (SELECT 1 FROM `Duyurular` WHERE `Kategori` = 'FORM' AND `Baslik` = 'Akademik Teşvik Ödeneği Başvurusu Aydınlatma Metni');
                """);
        }
    }
}