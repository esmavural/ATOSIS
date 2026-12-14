using System;
using System.Data;
using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Data
{
    public static class DbMigration202611Demografi
    {
        public static void Apply(AppDbContext db)
        {
            EnsureColumn(db, "Kullanicilar", "Cinsiyet", "ALTER TABLE `Kullanicilar` ADD COLUMN `Cinsiyet` varchar(20) NULL;");
            EnsureColumn(db, "Kullanicilar", "DogumTarihi", "ALTER TABLE `Kullanicilar` ADD COLUMN `DogumTarihi` datetime(6) NULL;");
        }

        private static void EnsureColumn(AppDbContext db, string table, string column, string alterSql)
        {
            var conn = db.Database.GetDbConnection();
            bool openedHere = false;
            try
            {
                if (conn.State != ConnectionState.Open)
                {
                    conn.Open();
                    openedHere = true;
                }

                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"""
                    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND COLUMN_NAME = '{column}';
                    """;

                if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
                {
                    db.Database.ExecuteSqlRaw(alterSql);
                }
            }
            finally
            {
                if (openedHere && conn.State == ConnectionState.Open) conn.Close();
            }
        }
    }
}