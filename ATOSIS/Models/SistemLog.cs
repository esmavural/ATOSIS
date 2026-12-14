using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace ATOSIS.Models
{
    [Table("SistemLoglari")]
    public class SistemLog
    {
        public int Id { get; set; }
        public int? KullaniciId { get; set; } // İşlemi yapan kişi
        public string Islem { get; set; }     // Örn: BASVURU_OLUSTURMA, KATSAYI_GUNCELLEME
        public string Detay { get; set; }     
        public string? TabloAdi { get; set; } // Hangi tablo etkilendi?
        public int? KayitId { get; set; }      // Etkilenen satırın ID'si
        public DateTime Tarih { get; set; }
        public string? IpAdresi { get; set; }

        [ForeignKey("KullaniciId")]
        public Kullanici? Kullanici { get; set; }
    }

    public class SystemLog
    {
        public int Id { get; set; }
        public string Level { get; set; } // Error, Warning, Info
        public string Message { get; set; }
        public string StackTrace { get; set; }
        public DateTime Timestamp { get; set; }
        public string? UserId { get; set; }
        public string? IpAddress { get; set; }
    }
}