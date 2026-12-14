using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ATOSIS.Models
{
    [Table("Duyurular")]
    public class Duyuru
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Baslik { get; set; } = string.Empty;

        public string Icerik { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Url { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [MaxLength(30)]
        public string Kategori { get; set; } = "DUYURU";
    }
}
