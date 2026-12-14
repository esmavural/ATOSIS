using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ATOSIS.Models
{
    [Table("Kullanicilar")]
    public class Kullanici
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        [Column("SifreHash")]
        public string SifreHash { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Ad { get; set; }

        [MaxLength(100)]
        public string? Soyad { get; set; }

        [Column("Aktif", TypeName = "BIT")]
        public bool Aktif { get; set; } = true;

        public int? UnvanId { get; set; }
        
        [ForeignKey("UnvanId")]
        public Unvan? Unvan { get; set; }

        public int? FakultesiId { get; set; }
        
        [ForeignKey("FakultesiId")]
        public Fakultesi? Fakultesi { get; set; }

        public int? BolumId { get; set; }
        [MaxLength(20)]
        public string? Cinsiyet { get; set; }

        public DateTime? DogumTarihi { get; set; }

        [ForeignKey("BolumId")]
        public Bolum? Bolum { get; set; }

        [Column("CreatedAt")]
        public DateTime? CreatedAt { get; set; }

        [Column("UpdatedAt")]
        public DateTime? UpdatedAt { get; set; }

        [Column("SonGiris")]
        public DateTime? SonGiris { get; set; }
    }
}
