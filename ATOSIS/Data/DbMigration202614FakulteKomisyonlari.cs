using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Data
{
    public static class DbMigration202614FakulteKomisyonlari
    {
        public static void Apply(AppDbContext db)
        {
            db.Database.ExecuteSqlRaw("""
                INSERT INTO `Komisyonlar` (`KomisyonTurId`, `FakulteId`, `BolumId`, `AktifMi`)
                SELECT 1, f.`Id`, NULL, 1
                FROM `Fakulteler` f
                WHERE NOT EXISTS (
                    SELECT 1 FROM `Komisyonlar` k
                    WHERE k.`FakulteId` = f.`Id`
                      AND k.`KomisyonTurId` = 1
                      AND k.`BolumId` IS NULL
                );
                """);
        }
    }
}