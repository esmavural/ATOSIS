using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ATOSIS.Models
{
    [Table("PortalIletisimAyarlari")]
    public class PortalIletisim
    {
        [Key]
        public int Id { get; set; }

        [MaxLength(200)]
        public string KurumAdi { get; set; } = "Giresun Üniversitesi Rektörlüğü";

        [MaxLength(400)]
        public string Adres { get; set; } = "Gaziler Mahallesi, Prof. Ahmet Taner Kışlalı Caddesi, No: 48, 28200 Merkez/Giresun";

        [MaxLength(150)]
        public string Eposta { get; set; } = "genelsekreterlik@giresun.edu.tr";

        [MaxLength(50)]
        public string? Telefon { get; set; } = "0 (454) 310 10 00";

        [MaxLength(50)]
        public string? Faks { get; set; } = "0 (454) 310 11 19";

        [MaxLength(300)]
        public string? WebSiteUrl { get; set; } = "https://www.giresun.edu.tr";

        [MaxLength(300)]
        public string? FacebookUrl { get; set; } = "https://www.facebook.com/giresununv";

        [MaxLength(300)]
        public string? XUrl { get; set; } = "https://x.com/giresununv";

        [MaxLength(300)]
        public string? LinkedInUrl { get; set; } = "https://www.linkedin.com/school/giresununv/posts/";

        [MaxLength(300)]
        public string? InstagramUrl { get; set; } = "https://www.instagram.com/giresununv";

        [MaxLength(300)]
        public string? YouTubeUrl { get; set; } = "https://www.youtube.com/channel/UCM5yIpXV4MXeiQUCWLSlLFg";

        public DateTime GuncellemeTarihi { get; set; } = DateTime.Now;
    }
}