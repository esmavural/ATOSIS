using System;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO;
using ATOSIS.Data;
using ATOSIS.Models;
using ATOSIS.Models.Dtos;
using ATOSIS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Hosting;
using ClosedXML.Excel;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using System.Net;
using System.Security.Cryptography;

namespace ATOSIS.Pages
{
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly ILogService _logService;
        private readonly IBildirimService _bildirimService;
        private readonly AppDbContext _context;
        private readonly ILogger<IndexModel> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IYoksisService _yoksisService;
        private readonly IEmailService _emailService;
        private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);

        private static string NormalizeYoksisAramaMetni(string adSoyad)
        {
            var t = (adSoyad ?? "").Trim();
            if (t.Length == 0) return "";
            var sb = new StringBuilder(t.Length);
            foreach (var ch in t.Normalize(NormalizationForm.FormC))
            {
                if (char.IsWhiteSpace(ch)) continue;
                sb.Append(char.ToUpper(ch, CultureInfo.GetCultureInfo("tr-TR")));
            }
            return sb.ToString();
        }

        private const int KomisyonTurBirimId = 1;
        private const int KomisyonTurAtddikId = 2;
        private const int KomisyonUyelikBaskanId = 1;
        private const int KomisyonUyelikUyeId = 2;
        private static Dictionary<int, (int MinT1, int MaxT1, int CountT1)> BuildFakulteBolumsuzBirimTurMinMax(IEnumerable<Komisyon> rows)
        {
            var d = new Dictionary<int, (int, int, int)>();
            foreach (var g in rows
                         .Where(k => k.FakulteId != null && k.BolumId == null && k.KomisyonTurId == KomisyonTurBirimId)
                         .GroupBy(k => k.FakulteId!.Value))
            {
                var ids = g.Select(x => x.Id).ToList();
                d[g.Key] = (ids.Min(), ids.Max(), ids.Count);
            }
            return d;
        }

        private static bool KomisyonAtddikSayilir(Komisyon? k, IReadOnlyDictionary<int, (int MinT1, int MaxT1, int CountT1)> bounds)
        {
            if (k == null) return false;
            if (k.KomisyonTurId == KomisyonTurAtddikId) return true;
            if (k.KomisyonTurId != KomisyonTurBirimId || k.BolumId != null || k.FakulteId == null) return false;
            if (!bounds.TryGetValue(k.FakulteId.Value, out var b)) return false;
            return b.CountT1 == 2 && b.MaxT1 > b.MinT1 && k.Id == b.MaxT1;
        }

        private static bool KomisyonBirimSayilir(Komisyon? k, IReadOnlyDictionary<int, (int MinT1, int MaxT1, int CountT1)> bounds)
        {
            if (k == null || k.KomisyonTurId != KomisyonTurBirimId) return false;
            if (k.BolumId != null) return true;
            if (k.FakulteId == null) return false;
            if (!bounds.TryGetValue(k.FakulteId.Value, out var b)) return false;
            if (b.CountT1 == 2 && b.MaxT1 > b.MinT1) return k.Id == b.MinT1;
            return k.Id == b.MinT1;
        }

        private static List<int> KomisyonIdleriFakulteSekreterya(IReadOnlyList<Komisyon> fakulteRows, bool atddikModu)
        {
            var list = fakulteRows.Where(k => k.FakulteId != null).ToList();
            var bounds = BuildFakulteBolumsuzBirimTurMinMax(list);
            var tur2 = list.Where(k => k.KomisyonTurId == KomisyonTurAtddikId).Select(k => k.Id).ToList();
            if (atddikModu)
            {
                if (tur2.Count > 0) return tur2;
                foreach (var g in list.GroupBy(k => k.FakulteId!.Value))
                {
                    if (!bounds.TryGetValue(g.Key, out var b) || b.CountT1 != 2 || b.MaxT1 <= b.MinT1) continue;
                    return new List<int> { b.MaxT1 };
                }
                return new List<int>();
            }
            var ids = new List<int>();
            foreach (var k in list.Where(k => k.KomisyonTurId == KomisyonTurBirimId))
            {
                if (k.BolumId != null) { ids.Add(k.Id); continue; }
                if (k.FakulteId.HasValue && bounds.TryGetValue(k.FakulteId.Value, out var b) && b.CountT1 == 2 && b.MaxT1 > b.MinT1 && k.Id == b.MaxT1)
                    continue;
                ids.Add(k.Id);
            }
            return ids;
        }
        private static bool TryParseDecimalFlexible(string? s, out decimal value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().Replace('\u00a0', ' ');
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
                return true;
            return decimal.TryParse(s, NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"), out value);
        }

        private static string FormatScoreInvariant(decimal? d) =>
            d.HasValue ? d.Value.ToString("F2", CultureInfo.InvariantCulture) : "0.00";
        private async Task<KomisyonUye?> ResolveActiveKomisyonUyeligiAsync(int kullaniciId, bool atddikRoluMu)
        {
            var list = await _context.KomisyonUyeleri
                .Include(ku => ku.Komisyon)
                .AsNoTracking()
                .Where(ku => ku.KullaniciId == kullaniciId && ku.AktifMi == true) 
                .ToListAsync();

            if (list.Count == 0) return null;

            var fakulteIds = list.Select(ku => ku.Komisyon?.FakulteId).Where(f => f.HasValue).Select(f => f!.Value).Distinct().ToList();
            var allBoundsRows = await _context.Komisyonlar.AsNoTracking()
                .Where(k => k.FakulteId != null && fakulteIds.Contains(k.FakulteId.Value))
                .ToListAsync();
            var bounds = BuildFakulteBolumsuzBirimTurMinMax(allBoundsRows);

            if (atddikRoluMu)
            {
                foreach (var ku in list)
                {
                    if (KomisyonAtddikSayilir(ku.Komisyon, bounds)) return ku;
                }
                return null;
            }

            foreach (var ku in list.OrderBy(x => x.Komisyon?.Id ?? 0))
            {
                if (KomisyonBirimSayilir(ku.Komisyon, bounds)) return ku;
            }
            return null;
        }

        public string UserName { get; set; } = "";
        public string UserUnvan { get; set; } = "";
        public string UserRole { get; set; } = "";

        public Kullanici? CurrentUserProfile { get; set; }
        public bool IsSuperUser { get; set; } = false;
        public List<SystemLog> SystemLogs { get; set; } = new();
        public List<SistemLog> SistemLoglariListesi { get; set; } = new();
        public bool IsKomisyonRole { get; set; } = false;
        public bool IsKomisyonBaskani { get; set; } = false;
        public bool BasvuruBasarili { get; set; } = false;
        public bool ForceDashboardAfterLogin { get; set; }
        public bool IsAtddikRole { get; set; } = false;
        public bool IsSekreteryaRole { get; set; }
        public bool IsYetkiliRole { get; set; }
        public bool IsOversightRole { get; set; }

        public List<BireyselSureIstisnasi> BireyselIstisnalar { get; set; } = new();
        public List<Kullanici> IstisnaKullaniciListesi { get; set; } = new();
        public BireyselSureIstisnasi? AktifBasvuruIstisnasi { get; set; }
        public BireyselSureIstisnasi? AktifDosyaIstisnasi { get; set; }
        public BireyselSureIstisnasi? AktifItirazIstisnasi { get; set; }

        public bool CanUserBasvuru => IsBasvuruAcik || AktifBasvuruIstisnasi != null;
        public bool CanUserDosyaYukle => IsBasvuruAcik || AktifDosyaIstisnasi != null;
        public bool CanUserItiraz => IsItirazAcik || AktifItirazIstisnasi != null;
        public SurecTakvimi AktifTakvim { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? SelectedTakvimDonemId { get; set; }

        public List<AkademikDonem> TumDonemler { get; set; }
        public AkademikDonem AktifDonem { get; set; }

        public bool IsOnSonucIlanBasladi => AktifTakvim != null && DateTime.Now >= AktifTakvim.OnSonucIlanBaslangic;
        public bool IsBasvuruAcik => AktifTakvim != null && DateTime.Now >= AktifTakvim.BasvuruBaslangic && DateTime.Now <= AktifTakvim.BasvuruBitis;
        public bool IsBirimIncelemeAcik => AktifTakvim != null && DateTime.Now >= AktifTakvim.BirimIncelemeBaslangic && DateTime.Now <= AktifTakvim.BirimIncelemeBitis;
        public bool IsAtddikIncelemeAcik => AktifTakvim != null && DateTime.Now >= AktifTakvim.AtddikIlkIncelemeBaslangic && DateTime.Now <= AktifTakvim.AtddikIlkIncelemeBitis;
        public bool IsItirazAcik => AktifTakvim != null && DateTime.Now >= AktifTakvim.OnSonucIlanTarihi && DateTime.Now >= AktifTakvim.ItirazBaslangic && DateTime.Now <= AktifTakvim.ItirazBitis;

        public bool IsItirazDegerlendirmeAcik => AktifTakvim != null && DateTime.Now >= AktifTakvim.ItirazDegerlendirmeBaslangic && DateTime.Now <= AktifTakvim.ItirazDegerlendirmeBitis;

        public int? CurrentKomisyonId { get; set; } = null;

        public bool IsBirimEvrakTeslimAcik => AktifTakvim != null
            && DateTime.Now >= AktifTakvim.BirimIncelemeBaslangic
            && DateTime.Now <= AktifTakvim.BirimEvrakTeslimSon;

        public List<RolDto> UserRoles { get; set; } = new List<RolDto>();
        public DashboardStatsDto DashboardData { get; set; } = new DashboardStatsDto();
        public List<BasvuruOzetDto> BasvuruListesi { get; set; } = new List<BasvuruOzetDto>();
        public List<SidebarMenuItem> SidebarMenu { get; set; } = new List<SidebarMenuItem>();
        public List<KomisyonKararSatiriDto> KomisyonKararlari { get; set; } = new List<KomisyonKararSatiriDto>();

        public List<DonemOzetDto> DonemOzetleri { get; set; } = new();
        public int? SekreteryaDonemFiltreId { get; set; }
        public List<SekreteryaKullaniciSatirDto> SekreteryaKullaniciListesi { get; set; } = new();
        public List<Komisyon> SekreteryaKomisyonlari { get; set; } = new();
        public List<KomisyonUye> SekreteryaKomisyonUyeleri { get; set; } = new();
        public List<KomisyonUyelikTur> KomisyonUyelikTurleriListesi { get; set; } = new();
        public List<Kullanici> SekreteryaKullaniciSecimListesi { get; set; } = new();
        public List<SekreteryaFakulteKararOzetDto> SekreteryaFakulteKararOzetleri { get; set; } = new();
        /// <summary>Admin: Sekreterya rolü olmayan aktif kullanıcılar (dropdown ile atama).</summary>
        public List<Kullanici> AdminSekreteryaEklenebilirKullanicilar { get; set; } = new();
        public HashSet<int> AtddikKomisyonIdSet { get; set; } = new();
        public Komisyon? BaskaninBirimKomisyonu { get; set; }
        public List<KomisyonUye> BaskanBirimKomisyonUyeleri { get; set; } = new();
        public List<Kullanici> BaskanBirimKullaniciSecimListesi { get; set; } = new();
        public List<DonemMiniDto> IncomingDonemFiltreSecenekleri { get; set; } = new();
        public List<Duyuru> Duyurular { get; set; } = new();
        public List<Duyuru> YardimciFormlar { get; set; } = new();
        public PortalIletisim PortalIletisimBilgisi { get; set; } = new();

        public IReadOnlyList<Fakultesi> Alanlar { get; private set; } = new List<Fakultesi>();
       

        public string HataMesaji { get; set; } = string.Empty;
        public List<KomisyonUye> KomisyonUyeleriListesi { get; set; } = new List<KomisyonUye>();

        public IndexModel(
            ILogService logService,
            IBildirimService bildirimService,
            AppDbContext context,
            ILogger<IndexModel> logger,
            IWebHostEnvironment environment,
            IYoksisService yoksisService,
            IEmailService emailService)
        {
            _logService = logService;
            _bildirimService = bildirimService;
            _context = context;
            _logger = logger;
            _environment = environment;
            _yoksisService = yoksisService;
            _emailService = emailService;
        }
        private async Task LoadSurecTakvimiAsync(int? donemId = null)
        {
            TumDonemler = await _context.AkademikDonemler.OrderByDescending(d => d.Id).ToListAsync();

            if (donemId.HasValue)
            {
                AktifTakvim = await _context.SurecTakvimleri.FirstOrDefaultAsync(t => t.DonemId == donemId.Value);
                SelectedTakvimDonemId = donemId.Value;
            }
            else
            {
                var aktifDonem = await _context.AkademikDonemler.OrderByDescending(d => d.Id).FirstOrDefaultAsync(d => d.AktifMi)
                                ?? await _context.AkademikDonemler.OrderByDescending(d => d.Id).FirstOrDefaultAsync();

                if (aktifDonem != null)
                {
                    AktifTakvim = await _context.SurecTakvimleri.FirstOrDefaultAsync(t => t.DonemId == aktifDonem.Id);
                    SelectedTakvimDonemId = aktifDonem.Id;
                }
            }
        }

        public async Task<IActionResult> OnPostSetDonemActiveAsync(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();

            var donemler = await _context.AkademikDonemler.ToListAsync();
            foreach (var d in donemler)
            {
                d.AktifMi = (d.Id == id); 
            }
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "ADMIN_AKTIF_DONEM_DEGISTIRME", $"Aktif akademik dönem ID:{id} olarak değiştirildi.", "AkademikDonemler", id); TempData["SekreteryaMesaj"] = "Seçilen dönem aktif edildi. Artık tüm yeni başvurular bu dönem üzerinden yapılacak.";
            return RedirectToPage();
        }

        
        public async Task<IActionResult> OnPostUpdateDonemInfoAsync(int id, string yeniAd)
        {
            yeniAd = (yeniAd ?? "").Trim();
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            var donem = await _context.AkademikDonemler.FindAsync(id);
            if (donem != null)
            {
                var eskiAd = donem.DonemAdi;
                donem.DonemAdi = yeniAd;
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "ADMIN_DONEM_GUNCELLEME", $"Dönem adı değiştirildi: {eskiAd} -> {yeniAd}", "AkademikDonemler", id);
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteDonemAsync(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            var donem = await _context.AkademikDonemler.FindAsync(id);
            if (donem != null)
            {
                var hasApps = await _context.Basvurular.AnyAsync(b => b.DonemId == id);
                if (hasApps)
                {
                    TempData["HataMesaji"] = "Bu döneme ait başvurular olduğu için silemezsiniz.";
                    return RedirectToPage();
                }
                _context.AkademikDonemler.Remove(donem);
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "ADMIN_DONEM_SILME", $"Dönem silindi. ID: {id}");
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostCreateNewPeriodAsync(string donemAdi)
        {
            donemAdi = (donemAdi ?? "").Trim();
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            var eskiDonemler = await _context.AkademikDonemler.ToListAsync();
            eskiDonemler.ForEach(d => d.AktifMi = false);

            var yeniDonem = new AkademikDonem { DonemAdi = donemAdi, AktifMi = true };
            _context.AkademikDonemler.Add(yeniDonem);
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "ADMIN_DONEM_OLUSTURMA", $"Yeni dönem oluşturuldu: {donemAdi}");


            var yeniTakvim = new SurecTakvimi
            {
                DonemId = yeniDonem.Id,
                BasvuruBaslangic = DateTime.Now,
                BasvuruBitis = DateTime.Now.AddDays(15),
            };
            _context.SurecTakvimleri.Add(yeniTakvim);
            await _context.SaveChangesAsync();

            TempData["SekreteryaMesaj"] = $"{donemAdi} başarıyla oluşturuldu. Takvimini aşağıdan düzenleyebilirsiniz.";
            return RedirectToPage(new { SelectedTakvimDonemId = yeniDonem.Id });
        }
        public async Task<IActionResult> OnGetAsync([FromQuery] int? donemFilter = null)
        {
            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";

           
            var userId = HttpContext.Session.GetInt32("UserId");
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId");

            IsAtddikRole = selectedRolId == 4;

            if (!userId.HasValue) { HttpContext.Session.Clear(); return RedirectToPage("/Login"); }

            if (!selectedRolId.HasValue)
            {
                var userRoleCount = await _context.Kullanici_Roller.Where(kr => kr.KullaniciId == userId.Value).CountAsync();
                if (userRoleCount > 1) { HttpContext.Session.Clear(); return RedirectToPage("/Login"); }
                else if (userRoleCount == 1)
                {
                    var userRole = await _context.Kullanici_Roller.Include(kr => kr.Rol).FirstOrDefaultAsync(kr => kr.KullaniciId == userId.Value);
                    if (userRole != null)
                    {
                        HttpContext.Session.SetInt32("SelectedRolId", userRole.RolId);
                        HttpContext.Session.SetString("SelectedRolAdi", userRole.Rol.RolAdi);
                        await HttpContext.Session.CommitAsync();
                        selectedRolId = userRole.RolId;
                    }
                }
                else { HttpContext.Session.Clear(); return RedirectToPage("/Login"); }
            }

            UserName = HttpContext.Session.GetString("UserName") ?? "";
            UserUnvan = HttpContext.Session.GetString("UserUnvan") ?? "";
            UserRole = HttpContext.Session.GetString("SelectedRolAdi") ?? "Rol Bilgisi Yok";
            CurrentUserProfile = await _context.Kullanicilar
    .AsNoTracking()
    .Include(u => u.Unvan)
    .Include(u => u.Fakultesi)
    .Include(u => u.Bolum)
    .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (CurrentUserProfile == null || !CurrentUserProfile.Aktif)
            {
                HttpContext.Session.Clear();
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToPage("/Login");
            }

            if (selectedRolId.HasValue && !await _context.Kullanici_Roller.AnyAsync(kr => kr.KullaniciId == userId.Value && kr.RolId == selectedRolId.Value))
            {
                HttpContext.Session.Clear();
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToPage("/Login");
            }

            IsSekreteryaRole = selectedRolId == 5 || UserRole.Contains("Sekreterya", StringComparison.OrdinalIgnoreCase);
            IsYetkiliRole = selectedRolId == 2 || UserRole.Contains("Yetkili", StringComparison.OrdinalIgnoreCase);
            IsSuperUser = selectedRolId == 6 || UserRole.Contains("Süper", StringComparison.OrdinalIgnoreCase);
            IsOversightRole = IsSekreteryaRole || IsSuperUser || IsYetkiliRole;

            if (IsSuperUser)
            {
                SystemLogs = await _context.SystemLogs
                    .OrderByDescending(x => x.Timestamp)
                    .Take(500)
                    .ToListAsync();

                SistemLoglariListesi = await _context.SistemLoglari
                    .Include(x => x.Kullanici)
                    .OrderByDescending(x => x.Tarih)
                    .Take(500)
                    .ToListAsync();
            }

            if (IsOversightRole && donemFilter.HasValue)
            {
                if (donemFilter.Value <= 0)
                    HttpContext.Session.Remove("SekreteryaDonemFilter");
                else
                    HttpContext.Session.SetInt32("SekreteryaDonemFilter", donemFilter.Value);
                await HttpContext.Session.CommitAsync();
            }

            SekreteryaDonemFiltreId = HttpContext.Session.GetInt32("SekreteryaDonemFilter");

            if (TempData["BasvuruBasarili"] != null)
            {
                BasvuruBasarili = true;
            }

            if (TempData["FreshLoginDashboard"] != null)
            {
                ForceDashboardAfterLogin = true;
            }

            IsKomisyonRole = UserRole.Contains("Komisyon") || UserRole.Contains("Birim") || UserRole.Contains("Yönetici")
                || IsOversightRole;

            UserRoles = await _context.Kullanici_Roller
                .Where(kr => kr.KullaniciId == userId.Value)
                .Include(kr => kr.Rol)
                .Select(kr => new RolDto { RolId = kr.RolId, RolAdi = kr.Rol.RolAdi })
                .ToListAsync();

            if (selectedRolId.HasValue) ViewData["SeciliRolId"] = selectedRolId.Value;

            Alanlar = await _context.Fakulteler.AsNoTracking().OrderBy(f => f.FakultesiAdi).ToListAsync();

            AktifDonem = await _context.AkademikDonemler.FirstOrDefaultAsync(d => d.AktifMi)

            ?? await _context.AkademikDonemler.OrderByDescending(d => d.Id).FirstOrDefaultAsync();

            await LoadRealDashboardDataAsync(userId.Value);
            await LoadUserActiveExceptionsAsync(userId.Value);

            await LoadBaskanBirimKomisyonYonetimAsync(userId.Value);

            if (IsKomisyonRole || IsAtddikRole)
            {
                IncomingDonemFiltreSecenekleri = await _context.AkademikDonemler.AsNoTracking()
                    .OrderByDescending(d => d.Id)
                    .Select(d => new DonemMiniDto { Id = d.Id, Ad = d.DonemAdi })
                    .ToListAsync();
            }

            IQueryable<KomisyonUye> komisyonUyeleriQuery = _context.Set<KomisyonUye>()
    .Include(k => k.Kullanici).ThenInclude(u => u.Unvan)
    .Include(k => k.UyelikTuru)
    .Include(k => k.Komisyon).ThenInclude(km => km.Fakultesi)
    .Include(k => k.Komisyon).ThenInclude(km => km.Bolum)
    .Where(k => k.AktifMi == true); 

            if ((IsKomisyonRole || IsAtddikRole) && !IsOversightRole && CurrentKomisyonId.HasValue)
            {
                komisyonUyeleriQuery = komisyonUyeleriQuery
                    .Where(k => k.KomisyonId == CurrentKomisyonId.Value);
            }

            KomisyonUyeleriListesi = await komisyonUyeleriQuery.ToListAsync();

            if (IsKomisyonRole || IsAtddikRole)
            {
                await LoadKomisyonKararlariAsync();
            }

            if (IsOversightRole || IsSuperUser)
            {
                await LoadSekreteryaDonemOzetleriAsync();
                await LoadSekreteryaKullaniciListesiAsync();
                await LoadSekreteryaKomisyonYonetimAsync();
                await LoadSekreteryaFakulteKararPanosuAsync();
                await LoadBireyselIstisnalarAsync();
            }

            if (IsSuperUser)
            {
                await LoadAdminSekreteryaAtamaListesiAsync();
            }

            var tumYardimciKayitlar = await _context.Duyurular.AsNoTracking()
                .OrderByDescending(d => d.OlusturmaTarihi)
                .Take(100)
                .ToListAsync();

            Duyurular = tumYardimciKayitlar
                .Where(d => !string.Equals(d.Kategori, "FORM", StringComparison.OrdinalIgnoreCase))
                .Take(50)
                .ToList();

            YardimciFormlar = tumYardimciKayitlar
                .Where(d => string.Equals(d.Kategori, "FORM", StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.Id)
                .ToList();
            PortalIletisimBilgisi = await _context.PortalIletisimAyarlari
    .AsNoTracking()
    .OrderBy(x => x.Id)
    .FirstOrDefaultAsync() ?? new PortalIletisim();

            return Page();
        }

        private bool CurrentUserIsSekreterya()
        {
            var rid = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            var rad = HttpContext.Session.GetString("SelectedRolAdi") ?? "";
            return rid == 5 || rad.Contains("Sekreterya", StringComparison.OrdinalIgnoreCase);
        }

        private bool CurrentUserIsSuperUser()
        {
            var rid = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            var rad = HttpContext.Session.GetString("SelectedRolAdi") ?? "";
            return rid == 6 || rad.Contains("Süper", StringComparison.OrdinalIgnoreCase);
        }

        private bool CurrentUserIsOversight() => CurrentUserIsSekreterya() || CurrentUserIsSuperUser() || CurrentUserIsYetkili();

        /// <summary>Sekreterya veya sistem yöneticisi — aynı idari panel yetkileri.</summary>
        private bool CurrentUserIsYetkili()
        {
            var rid = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            var rad = HttpContext.Session.GetString("SelectedRolAdi") ?? "";
            return rid == 2 || rad.Contains("Yetkili", StringComparison.OrdinalIgnoreCase);
        }
        private async Task LoadUserActiveExceptionsAsync(int userId)
        {
            var now = DateTime.Now;
            var aktifs = await _context.BireyselSureIstisnalari
                .AsNoTracking()
                .Where(x => x.KullaniciId == userId
                         && x.AktifMi
                         && x.BaslangicTarihi <= now
                         && x.BitisTarihi >= now)
                .OrderByDescending(x => x.BitisTarihi)
                .ToListAsync();

            AktifBasvuruIstisnasi = aktifs.FirstOrDefault(x => x.IslemTuru == "BASVURU");
            AktifDosyaIstisnasi = aktifs.FirstOrDefault(x => x.IslemTuru == "DOSYA_YUKLEME");
            AktifItirazIstisnasi = aktifs.FirstOrDefault(x => x.IslemTuru == "ITIRAZ");
        }

        private async Task LoadBireyselIstisnalarAsync()
        {
            BireyselIstisnalar = await _context.BireyselSureIstisnalari
                .Include(x => x.Kullanici).ThenInclude(u => u.Fakultesi)
                .OrderByDescending(x => x.OlusturmaTarihi)
                .Take(100)
                .ToListAsync();

            IstisnaKullaniciListesi = await _context.Kullanicilar
                .AsNoTracking()
                .Include(u => u.Fakultesi)
                .Where(u => u.Aktif)
                .OrderBy(u => u.Soyad).ThenBy(u => u.Ad)
                .ToListAsync();
        }

        private async Task<bool> HasActiveExceptionAsync(int userId, string islemTuru)
        {
            var now = DateTime.Now;
            return await _context.BireyselSureIstisnalari.AnyAsync(x =>
                x.KullaniciId == userId &&
                x.IslemTuru == islemTuru &&
                x.AktifMi &&
                x.BaslangicTarihi <= now &&
                x.BitisTarihi >= now);
        }

        public async Task<IActionResult> OnPostAddBireyselIstisnaAsync(
            int targetUserId,
            string islemTuru,
            DateTime baslangicTarihi,
            DateTime bitisTarihi,
            string aciklama)
        {
            if (!CurrentUserIsOversight()) return Forbid();
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");

            aciklama = (aciklama ?? "").Trim();
            var gecerliTurler = new[] { "BASVURU", "DOSYA_YUKLEME", "ITIRAZ", "BIRIM_DEGERLENDIRME", "ATDDIK_DEGERLENDIRME" };
            if (!gecerliTurler.Contains(islemTuru))
            {
                TempData["HataMesaji"] = "Geçersiz işlem türü seçildi.";
                return RedirectToPage();
            }
            if (baslangicTarihi >= bitisTarihi)
            {
                TempData["HataMesaji"] = "Başlangıç tarihi bitiş tarihinden önce olmalıdır.";
                return RedirectToPage();
            }
            if (aciklama.Length < 5)
            {
                TempData["HataMesaji"] = "İstisna gerekçesi en az 5 karakter olmalıdır.";
                return RedirectToPage();
            }

            var targetUser = await _context.Kullanicilar.FindAsync(targetUserId);
            if (targetUser == null)
            {
                TempData["HataMesaji"] = "Seçilen kullanıcı bulunamadı.";
                return RedirectToPage();
            }

            string rolAdi = CurrentUserIsSuperUser() ? "Süper Kullanıcı" : CurrentUserIsSekreterya() ? "Sekreterya" : "Yetkili Kişi";

            _context.BireyselSureIstisnalari.Add(new BireyselSureIstisnasi
            {
                KullaniciId = targetUserId,
                IslemTuru = islemTuru,
                BaslangicTarihi = baslangicTarihi,
                BitisTarihi = bitisTarihi,
                Aciklama = aciklama,
                TanimlayanKullaniciId = userId.Value,
                TanimlayanRolAdi = rolAdi,
                OlusturmaTarihi = DateTime.Now,
                AktifMi = true
            });

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "BIREYSEL_SURE_ISTISNASI", $"{targetUser.Ad} {targetUser.Soyad} için {islemTuru} izni verildi ({baslangicTarihi:g} - {bitisTarihi:g}). Gerekçe: {aciklama}");
            TempData["SekreteryaMesaj"] = $"{targetUser.Ad} {targetUser.Soyad} için kişiye özel '{islemTuru}' süresi tanımlandı.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostToggleBireyselIstisnaAsync(int istisnaId)
        {
            if (!CurrentUserIsOversight()) return Forbid();
            var row = await _context.BireyselSureIstisnalari.FindAsync(istisnaId);
            if (row != null)
            {
                row.AktifMi = !row.AktifMi;
                await _context.SaveChangesAsync();
                TempData["SekreteryaMesaj"] = "Bireysel süre istisnası durumu güncellendi.";
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteBireyselIstisnaAsync(int istisnaId)
        {
            if (!CurrentUserIsOversight()) return Forbid();
            var row = await _context.BireyselSureIstisnalari.FindAsync(istisnaId);
            if (row != null)
            {
                _context.BireyselSureIstisnalari.Remove(row);
                await _context.SaveChangesAsync();
                TempData["SekreteryaMesaj"] = "Bireysel süre istisnası silindi.";
            }
            return RedirectToPage();
        }
        public async Task<IActionResult> OnPostSaveFileNoteAsync(int fileId, string note)
        {
            note = (note ?? "").Trim();
            var userId = HttpContext.Session.GetInt32("UserId");
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;

            if (!userId.HasValue || (selectedRolId != 3 && selectedRolId != 4))
                return new JsonResult(new { success = false, message = "Bu işlem yalnızca aktif komisyon üyelerine açıktır." });

            note = (note ?? "").Trim();
            if (note.Length < 10 || note.Length > 2000)
                return new JsonResult(new { success = false, message = "Revize notu 10 ile 2000 karakter arasında olmalıdır." });

            var uyelik = await ResolveActiveKomisyonUyeligiAsync(userId.Value, selectedRolId == 4);
            if (uyelik == null)
                return new JsonResult(new { success = false, message = "Aktif komisyon üyeliğiniz bulunamadı." });

            await LoadSurecTakvimiAsync();

            var dosya = await _context.BasvuruDosyalari
                .Include(d => d.Basvuru)
                .ThenInclude(b => b != null ? b.Kullanici : null)
                .FirstOrDefaultAsync(d => d.Id == fileId);

            if (dosya?.Basvuru == null) return new JsonResult(new { success = false });
            if (dosya.Basvuru.KullaniciId == userId.Value)
                return new JsonResult(new { success = false, message = "Kendi başvurunuz üzerinde komisyon işlemi yapamazsınız." });

            if (selectedRolId == 4)
            {
                if (dosya.Basvuru.DurumId != 6 && dosya.Basvuru.DurumId != 7)
                    return new JsonResult(new { success = false, message = "Bu başvuru ATDDİK inceleme aşamasında değil." });
                bool hasAtddikIstisna = await HasActiveExceptionAsync(dosya.Basvuru.KullaniciId, "ATDDIK_DEGERLENDIRME");
                if (!IsAtddikIncelemeAcik && !IsItirazDegerlendirmeAcik && !hasAtddikIstisna)
                    return new JsonResult(new { success = false, message = "ATDDİK değerlendirme takvimi dışında işlem yapılamaz." });
            }
            else
            {
                if (dosya.Basvuru.DurumId != 1 && dosya.Basvuru.DurumId != 2)
                    return new JsonResult(new { success = false, message = "Bu başvuru birim inceleme aşamasında değil." });
                bool hasBirimIstisna = await HasActiveExceptionAsync(dosya.Basvuru.KullaniciId, "BIRIM_DEGERLENDIRME");
                if (!IsBirimIncelemeAcik && !hasBirimIstisna)
                    return new JsonResult(new { success = false, message = "Birim inceleme süreci kapalıdır. İşlem yapılamaz." });

                var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                if (dosya.Basvuru?.Kullanici?.FakultesiId != currentUser?.FakultesiId)
                    return new JsonResult(new { success = false, message = "Bu belge üzerinde işlem yetkiniz yok." });
            }

            if (dosya.Basvuru != null)
            {
                _context.BasvuruRevizeMesajlari.Add(new BasvuruRevizeMesaj
                {
                    BasvuruId = dosya.BasvurularId,
                    BasvuruFaaliyetId = dosya.BasvuruFaaliyetId,
                    GonderenKullaniciId = userId.Value,
                    AliciKullaniciId = dosya.Basvuru.KullaniciId,
                    GonderenRol = "KOMISYON",
                    Mesaj = note.Trim(),
                    TaslakMi = false,
                    OlusturulmaTarihi = DateTime.Now
                });
            }

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "DOSYA_NOTU_KAYDET", $"Dosya (ID:{fileId}) için kişisel revize notu kaydedildi.", "BasvuruDosyalari", fileId);
            return new JsonResult(new { success = true });
        }

        public async Task<IActionResult> OnPostEvaluateFaaliyetAsync(
            int faaliyetId,
            string karar,
            string? onayPuan,
            string? revizeNotu)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var currentUserName = HttpContext.Session.GetString("UserName") ?? "Komisyon Üyesi";
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;

            if (!userId.HasValue || (selectedRolId != 3 && selectedRolId != 4))
                return new JsonResult(new { success = false, message = "Bu işlem yalnızca aktif komisyon üyelerine açıktır." });

            karar = (karar ?? "").Trim();
            if (karar != "Onayla" && karar != "Revize" && karar != "Reddet")
                return new JsonResult(new { success = false, message = "Geçersiz karar türü." });

            var uyelik = await ResolveActiveKomisyonUyeligiAsync(userId.Value, selectedRolId == 4);
            if (uyelik == null)
                return new JsonResult(new { success = false, message = "Aktif komisyon üyeliğiniz bulunamadı." });

            await LoadSurecTakvimiAsync();

            var faaliyet = await _context.BasvuruFaaliyetleri
                .Include(f => f.Basvuru).ThenInclude(b => b != null ? b.Kullanici : null)
                .FirstOrDefaultAsync(f => f.Id == faaliyetId);

            if (faaliyet?.Basvuru == null)
                return new JsonResult(new { success = false, message = "Faaliyet bulunamadı." });

            if (faaliyet.Basvuru.KullaniciId == userId.Value)
                return new JsonResult(new { success = false, message = "Kendi faaliyetinizi değerlendiremezsiniz." });

            if (selectedRolId == 4)
            {
                if (faaliyet.Basvuru.DurumId != 6 && faaliyet.Basvuru.DurumId != 7)
                    return new JsonResult(new { success = false, message = "Başvuru ATDDİK inceleme aşamasında değil." });
                if (!IsAtddikIncelemeAcik && !IsItirazDegerlendirmeAcik && !await HasActiveExceptionAsync(faaliyet.Basvuru.KullaniciId, "ATDDIK_DEGERLENDIRME"))
                    return new JsonResult(new { success = false, message = "ATDDİK değerlendirme takvimi kapalıdır." });
            }
            else
            {
                if (faaliyet.Basvuru.DurumId != 1 && faaliyet.Basvuru.DurumId != 2)
                    return new JsonResult(new { success = false, message = "Başvuru birim inceleme aşamasında değil." });
                if (!IsBirimIncelemeAcik && !await HasActiveExceptionAsync(faaliyet.Basvuru.KullaniciId, "BIRIM_DEGERLENDIRME"))
                    return new JsonResult(new { success = false, message = "Birim inceleme takvimi kapalıdır." });

                var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                if (faaliyet.Basvuru.Kullanici?.FakultesiId != currentUser?.FakultesiId)
                    return new JsonResult(new { success = false, message = "Bu faaliyet üzerinde yetkiniz yok." });
            }

            int hedefRolId = selectedRolId;

            var kisiselOy = await _context.BasvuruFaaliyetDegerlendirmeleri
                .FirstOrDefaultAsync(d => d.BasvuruFaaliyetId == faaliyet.Id
                                       && d.KullaniciId == userId.Value
                                       && d.RolId == hedefRolId);

            if (kisiselOy == null)
            {
                kisiselOy = new BasvuruFaaliyetDegerlendirme
                {
                    BasvurularId = faaliyet.BasvurularId,
                    BasvuruFaaliyetId = faaliyet.Id,
                    KullaniciId = userId.Value,
                    RolId = hedefRolId
                };
                _context.BasvuruFaaliyetDegerlendirmeleri.Add(kisiselOy);
            }

            if (karar == "Onayla")
            {
                decimal? mevcutOrtakPuan = faaliyet.OnayPuan ?? await _context.BasvuruFaaliyetDegerlendirmeleri
                    .AsNoTracking()
                    .Where(d => d.BasvuruFaaliyetId == faaliyet.Id && d.OnayPuan != null)
                    .OrderByDescending(d => d.Tarih)
                    .Select(d => d.OnayPuan)
                    .FirstOrDefaultAsync();

                decimal yeniPuan = mevcutOrtakPuan ?? faaliyet.BeyanPuan;
                if (!string.IsNullOrWhiteSpace(onayPuan) && TryParseDecimalFlexible(onayPuan, out var parsedPuan))
                    yeniPuan = Math.Clamp(parsedPuan, 0m, 100m);

                kisiselOy.Durum = "Onaylandı";
                kisiselOy.OnayPuan = yeniPuan;
                kisiselOy.RevizeNotu = null;

                faaliyet.OnayPuan = yeniPuan;
            }
            else if (karar == "Revize")
            {
                revizeNotu = (revizeNotu ?? "").Trim();
                if (string.IsNullOrWhiteSpace(revizeNotu) || revizeNotu.Length < 5)
                    return new JsonResult(new { success = false, message = "Revize notu en az 5 karakter olmalıdır." });

                var yeniNotSatiri = $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}] ({currentUserName}): {revizeNotu}";
                kisiselOy.Durum = "Revize";
                kisiselOy.OnayPuan = null;
                kisiselOy.RevizeNotu = string.IsNullOrWhiteSpace(kisiselOy.RevizeNotu)
                    ? yeniNotSatiri
                    : $"{kisiselOy.RevizeNotu}\n{yeniNotSatiri}";
            }
            else if (karar == "Reddet")
            {
                kisiselOy.Durum = "Reddedildi";
                kisiselOy.OnayPuan = 0m;
                kisiselOy.RevizeNotu = !string.IsNullOrWhiteSpace(revizeNotu)
                    ? $"({currentUserName}) {revizeNotu.Trim()}"
                    : null;

                faaliyet.OnayPuan = 0m;
            }
            else
            {
                return new JsonResult(new { success = false, message = "Geçersiz karar." });
            }

            kisiselOy.Tarih = DateTime.Now;
            await _context.SaveChangesAsync();

            // Tüm komisyon üyelerinde ortak görünecek güncel onay puanını hesapla ve başvuruya kaydet
            var tumFaaliyetler = await _context.BasvuruFaaliyetleri
                .AsNoTracking()
                .Where(f => f.BasvurularId == faaliyet.BasvurularId)
                .ToListAsync();

            var sonGuncelOyPuanMap = (await _context.BasvuruFaaliyetDegerlendirmeleri
                .AsNoTracking()
                .Where(d => d.BasvurularId == faaliyet.BasvurularId && d.OnayPuan != null)
                .OrderByDescending(d => d.Tarih)
                .ToListAsync())
                .GroupBy(d => d.BasvuruFaaliyetId)
                .ToDictionary(g => g.Key, g => g.First().OnayPuan);

            var katToplam = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in tumFaaliyetler)
            {
                decimal p = item.OnayPuan
                    ?? (sonGuncelOyPuanMap.TryGetValue(item.Id, out var sonPuan) && sonPuan.HasValue ? sonPuan.Value : item.BeyanPuan);
                var kat = string.IsNullOrWhiteSpace(item.KategoriKodu) ? "GENEL" : item.KategoriKodu;
                katToplam[kat] = (katToplam.TryGetValue(kat, out var cur) ? cur : 0m) + p;
            }

            decimal yeniToplam = Math.Min(100m, katToplam.Values.Sum(v => Math.Min(30m, v)));
            faaliyet.Basvuru.OnaylananPuan = yeniToplam;
            await _context.SaveChangesAsync();

            await _logService.LogYazAsync(userId, "FAALIYET_DEGERLENDIRME", $"Üye #{userId} Faaliyet #{faaliyetId} -> {kisiselOy.Durum} (Puan: {kisiselOy.OnayPuan})", "BasvuruFaaliyetDegerlendirmeleri", kisiselOy.Id);

            return new JsonResult(new
            {
                success = true,
                durum = kisiselOy.Durum,
                onayPuan = kisiselOy.OnayPuan,
                revizeNotu = kisiselOy.RevizeNotu,
                yeniToplamOnayPuan = FormatScoreInvariant(yeniToplam)
            });
        }

        public async Task<IActionResult> OnPostSaveFaaliyetRevizeCevabiAsync(int faaliyetId, string revizeCevabi, int? hedefKullaniciId = null)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
                return new JsonResult(new { success = false, message = "Oturum bulunamadı." });

            var cevap = (revizeCevabi ?? "").Trim();
            if (cevap.Length < 5)
                return new JsonResult(new { success = false, message = "Revize cevabı en az 5 karakter olmalıdır." });

            var faaliyet = await _context.BasvuruFaaliyetleri
                .Include(f => f.Basvuru)
                .FirstOrDefaultAsync(f => f.Id == faaliyetId);

            if (faaliyet?.Basvuru == null || faaliyet.Basvuru.KullaniciId != userId.Value)
                return new JsonResult(new { success = false, message = "Yetkisiz işlem." });

            if (faaliyet.Basvuru.DurumId != 5)
                return new JsonResult(new { success = false, message = "Başvuru revize aşamasında değil." });

            // Hedef komisyon üyesinin kendi değerlendirme satırını bul (diğer üyeler kesinlikle göremez)
            var hedefKayitQuery = _context.BasvuruFaaliyetDegerlendirmeleri
                .Where(d => d.BasvuruFaaliyetId == faaliyetId && d.Durum == "Revize");

            if (hedefKullaniciId.HasValue && hedefKullaniciId.Value > 0)
                hedefKayitQuery = hedefKayitQuery.Where(d => d.KullaniciId == hedefKullaniciId.Value);

            var hedefKayit = await hedefKayitQuery
                .OrderByDescending(d => d.Tarih)
                .FirstOrDefaultAsync();

            var currentUserName = HttpContext.Session.GetString("UserName") ?? "Başvuran";
            var temizCevap = cevap.Trim().Replace("\r\n", "\n").Replace("\n", "\\n");
            var yeniTaslak = $"[TASLAK] ({currentUserName}): {temizCevap}";

            if (hedefKayit != null)
            {
                var mevcutSatirlar = (hedefKayit.RevizeCevabi ?? "")
                    .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(s => !s.TrimStart().StartsWith("[TASLAK]"))
                    .ToList();
                mevcutSatirlar.Add(yeniTaslak);

                hedefKayit.RevizeCevabi = string.Join("\n", mevcutSatirlar);
                hedefKayit.Tarih = DateTime.Now;
            }
            else
            {
                // Eski ortak kayıtlar için geri uyumluluk
                var mevcutSatirlar = (faaliyet.RevizeCevabi ?? "")
                    .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(s => !s.TrimStart().StartsWith("[TASLAK]"))
                    .ToList();
                mevcutSatirlar.Add(yeniTaslak);
                faaliyet.RevizeCevabi = string.Join("\n", mevcutSatirlar);
            }

            await _context.SaveChangesAsync();
            return new JsonResult(new { success = true, revizeCevabi = cevap });
        }

        public async Task<IActionResult> OnPostUpdateTakvimAsync(SurecTakvimi takvim)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();

            var mevcut = await _context.Set<SurecTakvimi>().FirstOrDefaultAsync(t => t.Id == takvim.Id);

            if (mevcut != null)
            {
                mevcut.BasvuruBaslangic = takvim.BasvuruBaslangic;
                mevcut.BasvuruBitis = takvim.BasvuruBitis;

                mevcut.BirimIncelemeBaslangic = takvim.BirimIncelemeBaslangic;
                mevcut.BirimIncelemeBitis = takvim.BirimIncelemeBitis;

                mevcut.BirimEvrakTeslimBaslangic = takvim.BirimEvrakTeslimBaslangic;
                mevcut.BirimEvrakTeslimBitis = takvim.BirimEvrakTeslimBitis;
                mevcut.BirimEvrakTeslimSon = takvim.BirimEvrakTeslimBitis; 

                mevcut.AtddikIlkIncelemeBaslangic = takvim.AtddikIlkIncelemeBaslangic;
                mevcut.AtddikIlkIncelemeBitis = takvim.AtddikIlkIncelemeBitis;

                mevcut.OnSonucIlanBaslangic = takvim.OnSonucIlanBaslangic;
                mevcut.OnSonucIlanBitis = takvim.OnSonucIlanBitis;
                mevcut.OnSonucIlanTarihi = takvim.OnSonucIlanBaslangic; 

                mevcut.ItirazBaslangic = takvim.ItirazBaslangic;
                mevcut.ItirazBitis = takvim.ItirazBitis;

                mevcut.ItirazDegerlendirmeBaslangic = takvim.ItirazDegerlendirmeBaslangic;
                mevcut.ItirazDegerlendirmeBitis = takvim.ItirazDegerlendirmeBitis;
                mevcut.KesinSonucIlanTarihi = takvim.KesinSonucIlanTarihi;

                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "ADMIN_TAKVIM_GUNCELLEME", $"{takvim.DonemId} nolu dönemin süreç takvimi değiştirildi.", "SurecTakvimleri", takvim.Id);
                TempData["SekreteryaMesaj"] = "Süreç takvimi başarıyla güncellendi.";
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSubmitObjectionAsync(int basvuruId, string aciklama)
        {
            aciklama = (aciklama ?? "").Trim();
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");
            await LoadSurecTakvimiAsync();
            if (!IsItirazAcik && !await HasActiveExceptionAsync(userId.Value, "ITIRAZ"))
                return BadRequest("İtiraz süreci dışındasınız.");

            var basvuru = await _context.Basvurular
                .FirstOrDefaultAsync(b => b.Id == basvuruId && b.KullaniciId == userId.Value);

            if (basvuru == null || (basvuru.DurumId != 3 && basvuru.DurumId != 4)) return RedirectToPage();

            var eskiOylar = _context.KomisyonDegerlendirmeleri
                .Where(kd => kd.BasvuruId == basvuruId && kd.KomisyonUye.Komisyon.KomisyonTurId == 2);
            _context.KomisyonDegerlendirmeleri.RemoveRange(eskiOylar);

            basvuru.DurumId = 7;

            _context.BasvuruDegerlendirmeNotlari.Add(new BasvuruDegerlendirmeNotu
            {
                BasvuruId = basvuruId,
                Aciklama = "PERSONEL İTİRAZI: " + aciklama,
                IslemTarihi = DateTime.Now,
                DurumId = 7
            });
            basvuru.OlusturulmaTarihi = DateTime.Now;
            await _context.SaveChangesAsync();
            await _bildirimService.BildirItirazGeldiAsync(basvuru);
            await _logService.LogYazAsync(userId, "BASVURU_ITIRAZ", $"Kullanıcı nihai karara itiraz etti. Gerekçe: {aciklama}", "Basvurular", basvuruId);
            TempData["Mesaj"] = "İtirazınız iletildi. ATDDİK tarafından yeniden incelenecektir.";
            return RedirectToPage();
        }

        private async Task LoadSekreteryaDonemOzetleriAsync()
        {
            var countRows = await _context.Basvurular.AsNoTracking()
                .GroupBy(b => b.DonemId)
                .Select(g => new { DonemId = g.Key, Sayi = g.Count() })
                .ToListAsync();
            var countMap = countRows.ToDictionary(x => x.DonemId, x => x.Sayi);
            var donemler = await _context.AkademikDonemler.AsNoTracking().OrderByDescending(d => d.Id).ToListAsync();
            DonemOzetleri = donemler.Select(d => new DonemOzetDto
            {
                Id = d.Id,
                DonemAdi = d.DonemAdi,
                BasvuruSayisi = countMap.TryGetValue(d.Id, out var n) ? n : 0
            }).ToList();
        }
        private async Task LoadSekreteryaKullaniciListesiAsync()
        {
            var users = await _context.Kullanicilar.AsNoTracking()
                .Include(u => u.Unvan)
                .Include(u => u.Fakultesi)
                .Include(u => u.Bolum)
                .OrderBy(u => u.Soyad)
                .ThenBy(u => u.Ad)
                .ToListAsync();
            var roller = await _context.Kullanici_Roller.AsNoTracking().Include(kr => kr.Rol).ToListAsync();
            var basvuranIds = await _context.Basvurular.AsNoTracking()
                .Select(b => b.KullaniciId)
                .Distinct()
                .ToListAsync();

            SekreteryaKullaniciListesi = users.Select(u => new SekreteryaKullaniciSatirDto
            {
                Id = u.Id,
                AdSoyad = $"{u.Ad} {u.Soyad}".Trim(),
                Email = u.Email,
                Unvan = u.Unvan?.UnvanAdi ?? "-",
                Fakulte = u.Fakultesi?.FakultesiAdi ?? "-",
                Bolum = u.Bolum?.BolumAdi ?? "-",
                Aktif = u.Aktif,
                RollerMetni = string.Join(", ", roller.Where(kr => kr.KullaniciId == u.Id).Select(kr => kr.Rol != null ? kr.Rol.RolAdi : "")),
                SekreteryaRoluVar = roller.Any(kr => kr.KullaniciId == u.Id && kr.RolId == 5),
                BasvuruYapmisMi = basvuranIds.Contains(u.Id)
            }).ToList();
        }

        private async Task LoadSekreteryaFakulteKararPanosuAsync()
        {
            var komisyonlar = await _context.Komisyonlar.AsNoTracking()
                .Where(k => k.FakulteId != null)
                .ToListAsync();
            var fakulteIds = komisyonlar.Select(k => k.FakulteId!.Value).Distinct().ToList();
            if (fakulteIds.Count == 0)
            {
                SekreteryaFakulteKararOzetleri = new List<SekreteryaFakulteKararOzetDto>();
                return;
            }

            var fakulteler = await _context.Fakulteler.AsNoTracking()
                .Where(f => fakulteIds.Contains(f.Id))
                .OrderBy(f => f.FakultesiAdi)
                .ToListAsync();

            SekreteryaFakulteKararOzetleri = fakulteler.Select(f =>
            {
                var fk = komisyonlar.Where(k => k.FakulteId == f.Id).ToList();
                var hasAtddik = KomisyonIdleriFakulteSekreterya(fk, true).Count > 0;
                var hasBirim = KomisyonIdleriFakulteSekreterya(fk, false).Count > 0;
                return new SekreteryaFakulteKararOzetDto
                {
                    FakulteId = f.Id,
                    FakulteAdi = f.FakultesiAdi ?? "",
                    HasAtddikKomisyon = hasAtddik,
                    HasBirimKomisyon = hasBirim
                };
            }).ToList();
        }

        private async Task<int?> ResolveBirimBaskanYonetilebilirKomisyonIdAsync(int kullaniciId)
        {
            var baskanAdaylari = await _context.KomisyonUyeleri
                .AsNoTracking()
                .Include(ku => ku.Komisyon)
                .Where(ku => ku.KullaniciId == kullaniciId && ku.AktifMi && ku.UyelikTuruId == KomisyonUyelikBaskanId)
                .ToListAsync();
            if (baskanAdaylari.Count == 0) return null;

            var fakulteIds = baskanAdaylari
                .Select(ku => ku.Komisyon?.FakulteId)
                .Where(f => f.HasValue)
                .Select(f => f!.Value)
                .Distinct()
                .ToList();
            if (fakulteIds.Count == 0) return null;

            var allForBounds = await _context.Komisyonlar.AsNoTracking()
                .Where(k => k.FakulteId != null && fakulteIds.Contains(k.FakulteId.Value))
                .ToListAsync();

            foreach (var ku in baskanAdaylari)
            {
                var k = ku.Komisyon;
                if (k == null || k.FakulteId == null) continue;
                var bounds = BuildFakulteBolumsuzBirimTurMinMax(allForBounds.Where(x => x.FakulteId == k.FakulteId));
                if (KomisyonBirimSayilir(k, bounds)) return k.Id;
            }

            return null;
        }

        private async Task LoadBaskanBirimKomisyonYonetimAsync(int userId)
        {
            BaskaninBirimKomisyonu = null;
            BaskanBirimKomisyonUyeleri = new List<KomisyonUye>();
            BaskanBirimKullaniciSecimListesi = new List<Kullanici>();

            var komisyonId = await ResolveBirimBaskanYonetilebilirKomisyonIdAsync(userId);
            if (!komisyonId.HasValue) return;

            BaskaninBirimKomisyonu = await _context.Komisyonlar.AsNoTracking()
                .Include(k => k.Fakultesi)
                .Include(k => k.Bolum)
                .Include(k => k.KomisyonTur)
                .FirstOrDefaultAsync(k => k.Id == komisyonId.Value);

            if (BaskaninBirimKomisyonu == null) return;

            BaskanBirimKomisyonUyeleri = await _context.KomisyonUyeleri
                .Include(ku => ku.Kullanici).ThenInclude(u => u!.Unvan)
                .Include(ku => ku.UyelikTuru)
                .Where(ku => ku.KomisyonId == komisyonId.Value && ku.AktifMi)
                .OrderBy(ku => ku.UyelikTuruId)
                .ThenBy(ku => ku.Id)
                .ToListAsync();

            var aktifUyeIdleri = await _context.KomisyonUyeleri
                .Where(ku => ku.AktifMi)
                .Select(ku => ku.KullaniciId)
                .Distinct()
                .ToListAsync();

            var kom = BaskaninBirimKomisyonu;
            var q = _context.Kullanicilar.AsNoTracking()
                .Where(u => u.Aktif && !aktifUyeIdleri.Contains(u.Id));

            if (kom.FakulteId.HasValue)
                q = q.Where(u => u.FakultesiId == kom.FakulteId.Value);
            if (kom.BolumId.HasValue)
                q = q.Where(u => u.BolumId == kom.BolumId.Value);

            BaskanBirimKullaniciSecimListesi = await q
                .OrderBy(u => u.Soyad)
                .ThenBy(u => u.Ad)
                .ToListAsync();
        }

        private async Task LoadSekreteryaKomisyonYonetimAsync()
        {
            SekreteryaKomisyonlari = await _context.Komisyonlar.AsNoTracking()
                .Include(k => k.KomisyonTur)
                .Include(k => k.Fakultesi)
                .Include(k => k.Bolum)
                .OrderBy(k => k.FakulteId ?? int.MaxValue)
                .ThenBy(k => k.KomisyonTurId)
                .ThenBy(k => k.Id)
                .ToListAsync();

            SekreteryaKomisyonUyeleri = await _context.KomisyonUyeleri
                .Include(ku => ku.Kullanici).ThenInclude(u => u!.Unvan)
                .Include(ku => ku.UyelikTuru)
                .Include(ku => ku.Komisyon)
                .Where(ku => ku.AktifMi == true)
                .OrderBy(ku => ku.KomisyonId)
                .ThenBy(ku => ku.Id)
                .ToListAsync();

            KomisyonUyelikTurleriListesi = await _context.KomisyonUyelikTurleri.AsNoTracking()
                .OrderBy(t => t.Id)
                .ToListAsync();

            var aktifUyeIdleri = await _context.KomisyonUyeleri
                .Where(ku => ku.AktifMi == true)
                .Select(ku => ku.KullaniciId)
                .Distinct()
                .ToListAsync();

            var sessionUserId = HttpContext.Session.GetInt32("UserId");

            SekreteryaKullaniciSecimListesi = await _context.Kullanicilar.AsNoTracking()
                .Where(u => u.Aktif
                       && !aktifUyeIdleri.Contains(u.Id)
                       && u.Id != sessionUserId) 
                .OrderBy(u => u.Soyad)
                .ThenBy(u => u.Ad)
                .ToListAsync();
            AtddikKomisyonIdSet.Clear();
            foreach (var g in SekreteryaKomisyonlari.Where(k => k.FakulteId != null).GroupBy(k => k.FakulteId!.Value))
            {
                foreach (var id in KomisyonIdleriFakulteSekreterya(g.ToList(), true))
                    AtddikKomisyonIdSet.Add(id);
            }
        }

        private async Task LoadAdminSekreteryaAtamaListesiAsync()
        {
            var sekreteryaKullaniciIdleri = await _context.Kullanici_Roller.AsNoTracking()
                .Where(kr => kr.RolId == 5)
                .Select(kr => kr.KullaniciId)
                .Distinct()
                .ToListAsync();

            AdminSekreteryaEklenebilirKullanicilar = await _context.Kullanicilar.AsNoTracking()
                .Where(u => u.Aktif && !sekreteryaKullaniciIdleri.Contains(u.Id))
                .OrderBy(u => u.Soyad)
                .ThenBy(u => u.Ad)
                .ToListAsync();
        }


        public async Task<IActionResult> OnPostAdminAssignSekreteryaRolAsync(int kullaniciId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsSuperUser()) return Forbid();
            var userExists = await _context.Kullanicilar.AnyAsync(u => u.Id == kullaniciId);
            if (!userExists) return RedirectToPage();
            var exists = await _context.Kullanici_Roller.AnyAsync(x => x.KullaniciId == kullaniciId && x.RolId == 5);
            if (!exists)
            {
                _context.Kullanici_Roller.Add(new Kullanici_Roller { KullaniciId = kullaniciId, RolId = 5 });
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "YONETICI_ROL_ATAMA", $"Kullanıcı ID:{kullaniciId} kişisine Sekreterya rolü verildi.");
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostAdminRemoveSekreteryaRolAsync(int kullaniciId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsSuperUser()) return Forbid();
            var rows = await _context.Kullanici_Roller.Where(x => x.KullaniciId == kullaniciId && x.RolId == 5).ToListAsync();
            if (rows.Count > 0)
            {
                _context.Kullanici_Roller.RemoveRange(rows);
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "YONETICI_ROL_ALMA", $"Kullanıcı ID:{kullaniciId} kişisinin Sekreterya rolü geri alındı.");
            }
            return RedirectToPage();
        }
        private static string MaskEmailAddress(string? email)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
                return "kayıtlı e-posta";

            var parts = email.Split('@', 2);
            var name = parts[0];
            var domain = parts[1];
            var visible = name.Length <= 2 ? name[..1] : name[..2];
            return $"{visible}***@{domain}";
        }

        private static bool VerifyPasswordValue(string rawPassword, string? storedHash)
        {
            if (string.IsNullOrEmpty(storedHash)) return false;
            return storedHash.StartsWith("$2") && BCrypt.Net.BCrypt.Verify(rawPassword, storedHash);
        }

        public async Task<IActionResult> OnPostSendOwnPasswordCodeAsync(string mevcutSifre)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
                return new JsonResult(new { ok = false, message = "Oturumunuz sona ermiş. Lütfen tekrar giriş yapın." });

            if (HttpContext.Session.GetInt32("OriginalUserId").HasValue)
                return new JsonResult(new { ok = false, message = "Kullanıcı simülasyonu aktifken şifre değiştirilemez." });

            mevcutSifre ??= "";
            if (string.IsNullOrWhiteSpace(mevcutSifre))
                return new JsonResult(new { ok = false, message = "Lütfen mevcut şifrenizi girin." });

            var lockRaw = HttpContext.Session.GetString("PwdCurrentLockUtc");
            if (DateTime.TryParse(lockRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var lockUntil) && DateTime.UtcNow < lockUntil)
                return new JsonResult(new { ok = false, message = "Çok fazla hatalı şifre denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin." });

            var lastSentRaw = HttpContext.Session.GetString("PwdOtpCooldownUtc");
            if (DateTime.TryParse(lastSentRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cooldownUntil) && DateTime.UtcNow < cooldownUntil)
                return new JsonResult(new { ok = false, message = "Yeni doğrulama kodu istemeden önce lütfen 60 saniye bekleyin." });

            var user = await _context.Kullanicilar.FindAsync(userId.Value);
            if (user == null)
                return new JsonResult(new { ok = false, message = "Kullanıcı bulunamadı." });

            if (!VerifyPasswordValue(mevcutSifre, user.SifreHash))
            {
                var failCount = (HttpContext.Session.GetInt32("PwdCurrentFails") ?? 0) + 1;
                if (failCount >= 5)
                {
                    HttpContext.Session.SetInt32("PwdCurrentFails", 0);
                    HttpContext.Session.SetString("PwdCurrentLockUtc", DateTime.UtcNow.AddMinutes(5).ToString("O"));
                }
                else
                {
                    HttpContext.Session.SetInt32("PwdCurrentFails", failCount);
                }
                return new JsonResult(new { ok = false, message = "Mevcut şifreniz hatalı." });
            }
            HttpContext.Session.Remove("PwdCurrentFails");
            HttpContext.Session.Remove("PwdCurrentLockUtc");

            if (string.IsNullOrWhiteSpace(user.Email))
                return new JsonResult(new { ok = false, message = "Hesabınızda kayıtlı bir e-posta adresi bulunamadı." });

            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            HttpContext.Session.SetString("PwdOtpCode", code);
            HttpContext.Session.SetString("PwdOtpExpiresUtc", DateTime.UtcNow.AddMinutes(10).ToString("O"));
            HttpContext.Session.SetString("PwdOtpCooldownUtc", DateTime.UtcNow.AddSeconds(60).ToString("O"));
            HttpContext.Session.SetInt32("PwdOtpAttempts", 0);
            HttpContext.Session.SetInt32("PwdOtpVerifiedUserId", user.Id);

            var adSoyad = $"{user.Ad} {user.Soyad}".Trim();
            var mailResult = await _emailService.SendPasswordResetCodeAsync(user.Email, adSoyad, code, HttpContext.RequestAborted);
            if (!mailResult.Success)
            {
                HttpContext.Session.Remove("PwdOtpCode");
                HttpContext.Session.Remove("PwdOtpExpiresUtc");
                HttpContext.Session.Remove("PwdOtpAttempts");
                HttpContext.Session.Remove("PwdOtpVerifiedUserId");
                return new JsonResult(new { ok = false, message = mailResult.ErrorMessage ?? "Doğrulama e-postası gönderilemedi." });
            }

            var masked = MaskEmailAddress(user.Email);
            return new JsonResult(new
            {
                ok = true,
                maskedEmail = masked,
                devCode = mailResult.DevCodePreview,
                message = string.IsNullOrWhiteSpace(mailResult.DevCodePreview)
                    ? $"{masked} adresine 6 haneli doğrulama kodu gönderildi."
                    : $"SMTP tanımlı olmadığı için test modu aktif. Doğrulama kodunuz: {mailResult.DevCodePreview}"
            });
        }

        public async Task<IActionResult> OnPostVerifyOwnPasswordChangeAsync(string kod, string yeniSifre, string yeniSifreTekrar)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue)
                return new JsonResult(new { ok = false, message = "Oturumunuz sona ermiş. Lütfen tekrar giriş yapın." });

            if (HttpContext.Session.GetInt32("OriginalUserId").HasValue)
                return new JsonResult(new { ok = false, message = "Kullanıcı simülasyonu aktifken şifre değiştirilemez." });

            kod = (kod ?? "").Trim();
            yeniSifre ??= "";
            yeniSifreTekrar ??= "";

            if (kod.Length != 6 || !kod.All(char.IsDigit))
                return new JsonResult(new { ok = false, message = "Lütfen e-posta adresinize gönderilen 6 haneli kodu girin." });

            if (yeniSifre.Length < 8 || yeniSifre.Length > 128 ||
                !yeniSifre.Any(char.IsUpper) || !yeniSifre.Any(char.IsLower) || !yeniSifre.Any(char.IsDigit))
                return new JsonResult(new { ok = false, message = "Yeni şifreniz en az 8 karakter olmalı ve büyük harf, küçük harf ile rakam içermelidir." });

            if (yeniSifre != yeniSifreTekrar)
                return new JsonResult(new { ok = false, message = "Yeni şifre ile tekrarı uyuşmuyor." });

            var otpUserId = HttpContext.Session.GetInt32("PwdOtpVerifiedUserId");
            var savedCode = HttpContext.Session.GetString("PwdOtpCode");
            var expiresRaw = HttpContext.Session.GetString("PwdOtpExpiresUtc");
            var attempts = HttpContext.Session.GetInt32("PwdOtpAttempts") ?? 0;

            if (!otpUserId.HasValue || otpUserId.Value != userId.Value || string.IsNullOrEmpty(savedCode) || string.IsNullOrEmpty(expiresRaw))
                return new JsonResult(new { ok = false, message = "Aktif bir doğrulama kodu bulunamadı. Lütfen yeniden kod isteyin." });

            if (!DateTime.TryParse(expiresRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiresUtc) || DateTime.UtcNow > expiresUtc)
            {
                HttpContext.Session.Remove("PwdOtpCode");
                HttpContext.Session.Remove("PwdOtpExpiresUtc");
                HttpContext.Session.Remove("PwdOtpAttempts");
                HttpContext.Session.Remove("PwdOtpVerifiedUserId");
                return new JsonResult(new { ok = false, message = "Doğrulama kodunun süresi doldu. Lütfen yeni kod gönderin." });
            }

            if (attempts >= 5)
            {
                HttpContext.Session.Remove("PwdOtpCode");
                HttpContext.Session.Remove("PwdOtpExpiresUtc");
                HttpContext.Session.Remove("PwdOtpAttempts");
                HttpContext.Session.Remove("PwdOtpVerifiedUserId");
                return new JsonResult(new { ok = false, message = "Çok fazla hatalı kod denemesi yapıldı. Lütfen yeni kod gönderin." });
            }

            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(kod), Encoding.UTF8.GetBytes(savedCode)))
            {
                attempts++;
                HttpContext.Session.SetInt32("PwdOtpAttempts", attempts);
                if (attempts >= 5)
                {
                    HttpContext.Session.Remove("PwdOtpCode");
                    HttpContext.Session.Remove("PwdOtpExpiresUtc");
                    HttpContext.Session.Remove("PwdOtpAttempts");
                    HttpContext.Session.Remove("PwdOtpVerifiedUserId");
                    return new JsonResult(new { ok = false, message = "5 kez hatalı kod girildi. Lütfen yeni kod gönderin." });
                }
                return new JsonResult(new { ok = false, message = $"Doğrulama kodu hatalı. Kalan deneme hakkı: {5 - attempts}" });
            }

            var user = await _context.Kullanicilar.FindAsync(userId.Value);
            if (user == null)
                return new JsonResult(new { ok = false, message = "Kullanıcı bulunamadı." });

            if (VerifyPasswordValue(yeniSifre, user.SifreHash))
                return new JsonResult(new { ok = false, message = "Yeni şifreniz mevcut şifrenizle aynı olamaz." });

            user.SifreHash = BCrypt.Net.BCrypt.HashPassword(yeniSifre);
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("PwdOtpCode");
            HttpContext.Session.Remove("PwdOtpExpiresUtc");
            HttpContext.Session.Remove("PwdOtpAttempts");
            HttpContext.Session.Remove("PwdOtpVerifiedUserId");

            await _logService.LogYazAsync(user.Id, "SIFRE_DEGISTIRME", "Kullanıcı e-posta doğrulaması ile kendi şifresini güncelledi.", "Kullanicilar", user.Id);
            return new JsonResult(new { ok = true, message = "Şifreniz başarıyla güncellendi. Bir sonraki girişinizde yeni şifrenizi kullanabilirsiniz." });
        }

        public async Task<IActionResult> OnPostSendAdminPasswordCodeAsync(int targetUserId, string adminOnaySifresi)
        {
            var adminUserId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsSuperUser() || !adminUserId.HasValue || HttpContext.Session.GetInt32("OriginalUserId").HasValue)
                return new JsonResult(new { ok = false, message = "Bu işlem için Süper Kullanıcı yetkisi gereklidir." });

            var lockRaw = HttpContext.Session.GetString("AdminPwdLockUtc");
            if (DateTime.TryParse(lockRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var lockUntil) && DateTime.UtcNow < lockUntil)
                return new JsonResult(new { ok = false, message = "Çok fazla hatalı şifre denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin." });

            var lastSentRaw = HttpContext.Session.GetString("AdminPwdCooldownUtc");
            if (DateTime.TryParse(lastSentRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var cooldownUntil) && DateTime.UtcNow < cooldownUntil)
                return new JsonResult(new { ok = false, message = "Yeni kod istemeden önce lütfen 60 saniye bekleyin." });

            adminOnaySifresi ??= "";
            if (string.IsNullOrWhiteSpace(adminOnaySifresi))
                return new JsonResult(new { ok = false, message = "Devam etmek için kendi Süper Kullanıcı şifrenizi girmelisiniz." });

            var adminUser = await _context.Kullanicilar.FindAsync(adminUserId.Value);
            if (adminUser == null || !VerifyPasswordValue(adminOnaySifresi, adminUser.SifreHash))
            {
                var failCount = (HttpContext.Session.GetInt32("AdminPwdFails") ?? 0) + 1;
                if (failCount >= 5)
                {
                    HttpContext.Session.SetInt32("AdminPwdFails", 0);
                    HttpContext.Session.SetString("AdminPwdLockUtc", DateTime.UtcNow.AddMinutes(5).ToString("O"));
                }
                else
                {
                    HttpContext.Session.SetInt32("AdminPwdFails", failCount);
                }
                return new JsonResult(new { ok = false, message = "Girdiğiniz Süper Kullanıcı şifresi hatalı." });
            }
            HttpContext.Session.Remove("AdminPwdFails");
            HttpContext.Session.Remove("AdminPwdLockUtc");

            var targetUser = await _context.Kullanicilar.FindAsync(targetUserId);
            if (targetUser == null)
                return new JsonResult(new { ok = false, message = "Hedef kullanıcı bulunamadı." });

            if (string.IsNullOrWhiteSpace(targetUser.Email))
                return new JsonResult(new { ok = false, message = "Hedef kullanıcının kayıtlı e-posta adresi bulunamadığı için doğrulama kodu gönderilemiyor." });

            var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            HttpContext.Session.SetString("AdminPwdCooldownUtc", DateTime.UtcNow.AddSeconds(60).ToString("O"));

            HttpContext.Session.SetString("AdminPwdOtpCode", code);
            HttpContext.Session.SetString("AdminPwdOtpExpiresUtc", DateTime.UtcNow.AddMinutes(10).ToString("O"));
            HttpContext.Session.SetInt32("AdminPwdOtpAttempts", 0);
            HttpContext.Session.SetInt32("AdminPwdOtpTargetUserId", targetUser.Id);
            HttpContext.Session.SetInt32("AdminPwdOtpAdminUserId", adminUser.Id);

            var targetAdSoyad = $"{targetUser.Ad} {targetUser.Soyad}".Trim();
            var mailResult = await _emailService.SendPasswordResetCodeAsync(targetUser.Email, targetAdSoyad, code, HttpContext.RequestAborted);
            if (!mailResult.Success)
            {
                HttpContext.Session.Remove("AdminPwdOtpCode");
                HttpContext.Session.Remove("AdminPwdOtpExpiresUtc");
                HttpContext.Session.Remove("AdminPwdOtpAttempts");
                HttpContext.Session.Remove("AdminPwdOtpTargetUserId");
                HttpContext.Session.Remove("AdminPwdOtpAdminUserId");
                return new JsonResult(new { ok = false, message = mailResult.ErrorMessage ?? "Kullanıcıya doğrulama e-postası gönderilemedi." });
            }

            var masked = MaskEmailAddress(targetUser.Email);
            return new JsonResult(new
            {
                ok = true,
                maskedEmail = masked,
                devCode = mailResult.DevCodePreview,
                message = string.IsNullOrWhiteSpace(mailResult.DevCodePreview)
                    ? $"Kullanıcının ({masked}) e-posta adresine 6 haneli doğrulama kodu gönderildi."
                    : $"SMTP tanımlı olmadığı için test modu aktif. Kullanıcı ({masked}) için doğrulama kodu: {mailResult.DevCodePreview}"
            });
        }

        public async Task<IActionResult> OnPostVerifyAdminPasswordChangeAsync(int targetUserId, string kod, string yeniSifre, string yeniSifreTekrar)
        {
            var adminUserId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsSuperUser() || !adminUserId.HasValue || HttpContext.Session.GetInt32("OriginalUserId").HasValue)
                return new JsonResult(new { ok = false, message = "Bu işlem için Süper Kullanıcı yetkisi gereklidir." });

            kod = (kod ?? "").Trim();
            yeniSifre ??= "";
            yeniSifreTekrar ??= "";

            if (kod.Length != 6 || !kod.All(char.IsDigit))
                return new JsonResult(new { ok = false, message = "Lütfen kullanıcıya gönderilen 6 haneli doğrulama kodunu girin." });

            if (yeniSifre.Length < 8 || yeniSifre.Length > 128 ||
                 !yeniSifre.Any(char.IsUpper) || !yeniSifre.Any(char.IsLower) || !yeniSifre.Any(char.IsDigit))
                return new JsonResult(new { ok = false, message = "Yeni şifreniz en az 8 karakter olmalı ve büyük harf, küçük harf ile rakam içermelidir." }); ;

            if (yeniSifre != yeniSifreTekrar)
                return new JsonResult(new { ok = false, message = "Yeni şifre ile tekrarı uyuşmuyor." });

            var savedTargetId = HttpContext.Session.GetInt32("AdminPwdOtpTargetUserId");
            var savedAdminId = HttpContext.Session.GetInt32("AdminPwdOtpAdminUserId");
            var savedCode = HttpContext.Session.GetString("AdminPwdOtpCode");
            var expiresRaw = HttpContext.Session.GetString("AdminPwdOtpExpiresUtc");
            var attempts = HttpContext.Session.GetInt32("AdminPwdOtpAttempts") ?? 0;

            if (!savedTargetId.HasValue || savedTargetId.Value != targetUserId ||
                !savedAdminId.HasValue || savedAdminId.Value != adminUserId.Value ||
                string.IsNullOrEmpty(savedCode) || string.IsNullOrEmpty(expiresRaw))
            {
                return new JsonResult(new { ok = false, message = "Bu kullanıcı için aktif bir doğrulama kodu bulunamadı. Lütfen yeniden kod gönderin." });
            }

            if (!DateTime.TryParse(expiresRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiresUtc) || DateTime.UtcNow > expiresUtc)
            {
                HttpContext.Session.Remove("AdminPwdOtpCode");
                HttpContext.Session.Remove("AdminPwdOtpExpiresUtc");
                HttpContext.Session.Remove("AdminPwdOtpAttempts");
                HttpContext.Session.Remove("AdminPwdOtpTargetUserId");
                HttpContext.Session.Remove("AdminPwdOtpAdminUserId");
                return new JsonResult(new { ok = false, message = "Doğrulama kodunun süresi doldu. Lütfen yeni kod gönderin." });
            }

            if (attempts >= 5)
            {
                HttpContext.Session.Remove("AdminPwdOtpCode");
                HttpContext.Session.Remove("AdminPwdOtpExpiresUtc");
                HttpContext.Session.Remove("AdminPwdOtpAttempts");
                HttpContext.Session.Remove("AdminPwdOtpTargetUserId");
                HttpContext.Session.Remove("AdminPwdOtpAdminUserId");
                return new JsonResult(new { ok = false, message = "Çok fazla hatalı kod denemesi yapıldı. Lütfen yeni kod gönderin." });
            }

            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(kod), Encoding.UTF8.GetBytes(savedCode)))
            {
                attempts++;
                HttpContext.Session.SetInt32("AdminPwdOtpAttempts", attempts);
                if (attempts >= 5)
                {
                    HttpContext.Session.Remove("AdminPwdOtpCode");
                    HttpContext.Session.Remove("AdminPwdOtpExpiresUtc");
                    HttpContext.Session.Remove("AdminPwdOtpAttempts");
                    HttpContext.Session.Remove("AdminPwdOtpTargetUserId");
                    HttpContext.Session.Remove("AdminPwdOtpAdminUserId");
                    return new JsonResult(new { ok = false, message = "5 kez hatalı kod girildi. Lütfen yeni kod gönderin." });
                }
                return new JsonResult(new { ok = false, message = $"Doğrulama kodu hatalı. Kalan deneme hakkı: {5 - attempts}" });
            }

            var targetUser = await _context.Kullanicilar.FindAsync(targetUserId);
            if (targetUser == null)
                return new JsonResult(new { ok = false, message = "Hedef kullanıcı bulunamadı." });

            targetUser.SifreHash = BCrypt.Net.BCrypt.HashPassword(yeniSifre);
            targetUser.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("AdminPwdOtpCode");
            HttpContext.Session.Remove("AdminPwdOtpExpiresUtc");
            HttpContext.Session.Remove("AdminPwdOtpAttempts");
            HttpContext.Session.Remove("AdminPwdOtpTargetUserId");
            HttpContext.Session.Remove("AdminPwdOtpAdminUserId");

            await _logService.LogYazAsync(
                adminUserId,
                "YONETICI_SIFRE_DEGISTIRME",
                $"Süper Kullanıcı, {targetUser.Email} (ID:{targetUser.Id}) kullanıcısının şifresini e-posta doğrulaması ile güncelledi.",
                "Kullanicilar",
                targetUser.Id);

            var adSoyad = (targetUser.Ad + " " + targetUser.Soyad).Trim(); return new JsonResult(new { ok = true, message = $"{adSoyad} kullanıcısının şifresi başarıyla güncellendi." });
        }

        private static string? NormalizeYardimciUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            var t = url.Trim();
            if (t.Length > 2000) t = t[..2000];
            if (!t.Contains("://", StringComparison.Ordinal))
                t = "https://" + t;
            if (Uri.TryCreate(t, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                return uri.AbsoluteUri;
            return null;
        }

        private static bool YardimciGirisGecerli(string baslik, string? icerik, string? url)
        {
            if (string.IsNullOrWhiteSpace(baslik)) return false;
            var ic = icerik?.Trim() ?? "";
            var u = url?.Trim() ?? "";
            return ic.Length > 0 || u.Length > 0;
        }

        public async Task<IActionResult> OnGetSekreteryaYardimciEntryAsync(int id)
        {
            if (!CurrentUserIsOversight()) return Unauthorized();
            var d = await _context.Duyurular.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();
            return new JsonResult(new
            {
                id = d.Id,
                baslik = d.Baslik,
                icerik = d.Icerik,
                url = d.Url ?? "",
                kategori = string.IsNullOrWhiteSpace(d.Kategori) ? "DUYURU" : d.Kategori
            });
        }

        public async Task<IActionResult> OnPostSekreteryaAddDuyuruAsync(string baslik, string? icerik, string? url, string? kategori)
        {
            baslik = (baslik ?? "").Trim();
            icerik = (icerik ?? "").Trim();
            var kat = string.Equals(kategori, "FORM", StringComparison.OrdinalIgnoreCase) ? "FORM" : "DUYURU";
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            if (!YardimciGirisGecerli(baslik, icerik, url))
            {
                TempData["SekreteryaMesaj"] = "Başlık zorunludur; ayrıca metin veya bağlantıdan en az biri dolu olmalıdır.";
                return RedirectToPage();
            }
            _context.Duyurular.Add(new Duyuru
            {
                Baslik = baslik.Trim(),
                Icerik = (icerik ?? "").Trim(),
                Url = NormalizeYardimciUrl(url),
                Kategori = kat,
                OlusturmaTarihi = DateTime.Now
            });
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "SEKRETERYA_DUYURU_EKLE", $"{kat} eklendi: {baslik}");
            TempData["SekreteryaMesaj"] = "Kayıt eklendi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSekreteryaUpdateDuyuruAsync(int id, string baslik, string? icerik, string? url, string? kategori)
        {
            baslik = (baslik ?? "").Trim();
            icerik = (icerik ?? "").Trim();
            var kat = string.Equals(kategori, "FORM", StringComparison.OrdinalIgnoreCase) ? "FORM" : "DUYURU";
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            if (!YardimciGirisGecerli(baslik, icerik, url))
            {
                TempData["SekreteryaMesaj"] = "Başlık zorunludur; ayrıca metin veya bağlantıdan en az biri dolu olmalıdır.";
                return RedirectToPage();
            }
            var d = await _context.Duyurular.FindAsync(id);
            if (d == null) return RedirectToPage();
            d.Baslik = baslik.Trim();
            d.Icerik = (icerik ?? "").Trim();
            d.Url = NormalizeYardimciUrl(url);
            d.Kategori = kat;
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "SEKRETERYA_DUYURU_GUNCELLE", $"{kat} güncellendi: {baslik}", "Duyurular", id);
            TempData["SekreteryaMesaj"] = "Kayıt güncellendi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSekreteryaDeleteDuyuruAsync(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();
            var d = await _context.Duyurular.FindAsync(id);
            if (d != null)
            {
                _context.Duyurular.Remove(d);
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "SEKRETERYA_DUYURU_SILME", $"Duyuru silindi. ID: {id}", "Duyurular", id);
                TempData["SekreteryaMesaj"] = "Kayıt silindi.";
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSekreteryaSavePortalIletisimAsync(
    string kurumAdi, string adres, string eposta, string telefon, string faks,
    string? webSiteUrl, string? facebookUrl, string? xUrl, string? linkedInUrl,
    string? instagramUrl, string? youTubeUrl)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();

            var ayar = await _context.PortalIletisimAyarlari.OrderBy(x => x.Id).FirstOrDefaultAsync();
            if (ayar == null)
            {
                ayar = new PortalIletisim();
                _context.PortalIletisimAyarlari.Add(ayar);
            }

            ayar.KurumAdi = (kurumAdi ?? "").Trim();
            ayar.Adres = (adres ?? "").Trim();
            ayar.Eposta = (eposta ?? "").Trim();
            ayar.Telefon = (telefon ?? "").Trim();
            ayar.Faks = (faks ?? "").Trim();
            ayar.WebSiteUrl = NormalizeYardimciUrl(webSiteUrl);
            ayar.FacebookUrl = NormalizeYardimciUrl(facebookUrl);
            ayar.XUrl = NormalizeYardimciUrl(xUrl);
            ayar.LinkedInUrl = NormalizeYardimciUrl(linkedInUrl);
            ayar.InstagramUrl = NormalizeYardimciUrl(instagramUrl);
            ayar.YouTubeUrl = NormalizeYardimciUrl(youTubeUrl);
            ayar.GuncellemeTarihi = DateTime.Now;

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "SEKRETERYA_ILETISIM_GUNCELLE", "Portal iletişim ve sosyal medya bilgileri güncellendi.");
            TempData["SekreteryaMesaj"] = "Portal iletişim ve sosyal medya bilgileri güncellendi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSekreteryaAddKomisyonUyeAsync(int komisyonId, int kullaniciId, int uyelikTuruId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();

            var mevcutKayit = await _context.KomisyonUyeleri
                .FirstOrDefaultAsync(ku => ku.KomisyonId == komisyonId && ku.KullaniciId == kullaniciId);

            if (mevcutKayit != null)
            {
                if (mevcutKayit.AktifMi)
                {
                    TempData["SekreteryaMesaj"] = "Bu kullanıcı zaten bu komisyonda aktif üye.";
                    return RedirectToPage();
                }
                else
                {
                    mevcutKayit.AktifMi = true;
                    mevcutKayit.UyelikTuruId = uyelikTuruId;
                }
            }
            else
            {
                _context.KomisyonUyeleri.Add(new KomisyonUye
                {
                    KomisyonId = komisyonId,
                    KullaniciId = kullaniciId,
                    UyelikTuruId = uyelikTuruId,
                    AktifMi = true
                });
            }
            var kom = await _context.Komisyonlar.FindAsync(komisyonId);
            var ayniFakulteKomisyonlari = await _context.Komisyonlar.AsNoTracking()
                .Where(k => k.FakulteId != null && kom != null && k.FakulteId == kom.FakulteId).ToListAsync();
            var bounds = BuildFakulteBolumsuzBirimTurMinMax(ayniFakulteKomisyonlari);
            var atddikKomisyonuMu = KomisyonAtddikSayilir(kom, bounds);
            var atanacakRolId = atddikKomisyonuMu ? 4 : 3;

            var rolMevcutMu = await _context.Kullanici_Roller.AnyAsync(x => x.KullaniciId == kullaniciId && x.RolId == atanacakRolId);
            if (!rolMevcutMu)
            {
                _context.Kullanici_Roller.Add(new Kullanici_Roller { KullaniciId = kullaniciId, RolId = atanacakRolId });
            }

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "KOMISYON_UYE_EKLE", $"Kullanıcı ID:{kullaniciId}, Komisyon ID:{komisyonId} bünyesine eklendi.");
            TempData["SekreteryaMesaj"] = "Üye başarıyla eklendi / tekrar aktif edildi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSekreteryaRemoveKomisyonUyeAsync(int komisyonUyeId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");

            if (!CurrentUserIsOversight()) return Forbid();

            var row = await _context.KomisyonUyeleri.FindAsync(komisyonUyeId);

            if (row != null)
            {
                var kullaniciId = row.KullaniciId;

                row.AktifMi = false;
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "KOMISYON_UYE_CIKAR", $"Komisyon Üye Kaydı ID:{komisyonUyeId} pasif yapıldı.");
                var baskaAktifKomisyonuVarMi = await _context.KomisyonUyeleri
                    .AnyAsync(ku => ku.KullaniciId == kullaniciId && ku.AktifMi == true);

                if (!baskaAktifKomisyonuVarMi)
                {
                    var silinecekRoller = await _context.Kullanici_Roller
                        .Where(kr => kr.KullaniciId == kullaniciId && (kr.RolId == 3 || kr.RolId == 4))
                        .ToListAsync();

                    if (silinecekRoller.Any())
                    {
                        _context.Kullanici_Roller.RemoveRange(silinecekRoller);
                        await _context.SaveChangesAsync();
                    }
                }
                TempData["SekreteryaMesaj"] = "Üye komisyondan pasife alındı.";
            }

            return RedirectToPage();
        }

        private static string BuildKomisyonExcelEtiketi(
            Komisyon k,
            IReadOnlyDictionary<int, (int MinT1, int MaxT1, int CountT1)> bounds)
        {
            bool atddikMi = KomisyonAtddikSayilir(k, bounds);
            var turAd = atddikMi
                ? "ATDDİK (Üst Komisyon)"
                : (k.KomisyonTur?.TurAdi ?? "Birim Akademik Teşvik Komisyonu");
            var fakAd = k.Fakultesi?.FakultesiAdi ?? "Üniversite Geneli";
            return k.Bolum != null
                ? $"{fakAd} / {k.Bolum.BolumAdi} — {turAd}"
                : $"{fakAd} — {turAd}";
        }

        public async Task<IActionResult> OnGetSekreteryaKomisyonSablonIndirAsync(int? fakulteId)
        {
            if (!CurrentUserIsOversight()) return Forbid();

            if (fakulteId.HasValue && fakulteId.Value > 0)
            {
                bool komVarMi = await _context.Komisyonlar.AnyAsync(k =>
                    k.FakulteId == fakulteId.Value && k.KomisyonTurId == KomisyonTurBirimId && k.BolumId == null);
                if (!komVarMi)
                {
                    _context.Komisyonlar.Add(new Komisyon
                    {
                        KomisyonTurId = KomisyonTurBirimId,
                        FakulteId = fakulteId.Value,
                        BolumId = null,
                        AktifMi = true
                    });
                    await _context.SaveChangesAsync();
                }
            }

            var tumKomisyonlar = await _context.Komisyonlar.AsNoTracking()
                .Include(k => k.KomisyonTur)
                .Include(k => k.Fakultesi)
                .Include(k => k.Bolum)
                .Where(k => k.AktifMi)
                .OrderBy(k => k.FakulteId ?? int.MaxValue)
                .ThenBy(k => k.KomisyonTurId)
                .ThenBy(k => k.Id)
                .ToListAsync();

            var bounds = BuildFakulteBolumsuzBirimTurMinMax(tumKomisyonlar);

            var komisyonlar = (fakulteId.HasValue && fakulteId.Value > 0)
                ? tumKomisyonlar.Where(k => k.FakulteId == fakulteId.Value).ToList()
                : tumKomisyonlar;

            // Yalnızca Admin / Sekreterya / SüperKullanıcı olan teknik hesapları akademisyen listesinden çıkar
            var rolSatirlari = await _context.Kullanici_Roller.AsNoTracking()
                .Select(kr => new { kr.KullaniciId, kr.RolId })
                .ToListAsync();
            var teknikHesapIds = rolSatirlari
                .GroupBy(x => x.KullaniciId)
                .Where(g => g.All(x => x.RolId == 5 || x.RolId == 6)) 
                .Select(g => g.Key)
                .ToHashSet();

            var sessionUserId = HttpContext.Session.GetInt32("UserId");

            var personelQuery = _context.Kullanicilar.AsNoTracking()
                .Include(u => u.Unvan)
                .Include(u => u.Fakultesi)
                .Include(u => u.Bolum)
                .Where(u => u.Aktif && u.Id != sessionUserId);

            if (fakulteId.HasValue && fakulteId.Value > 0)
                personelQuery = personelQuery.Where(u => u.FakultesiId == fakulteId.Value);

            var personeller = (await personelQuery
                .OrderBy(u => u.FakultesiId)
                .ThenBy(u => u.BolumId)
                .ThenBy(u => u.Soyad)
                .ThenBy(u => u.Ad)
                .ToListAsync())
                .Where(u => !teknikHesapIds.Contains(u.Id))
                .ToList();

            var aktifUyelikler = await _context.KomisyonUyeleri.AsNoTracking()
                .Include(ku => ku.Komisyon).ThenInclude(k => k!.KomisyonTur)
                .Include(ku => ku.Komisyon).ThenInclude(k => k!.Fakultesi)
                .Include(ku => ku.Komisyon).ThenInclude(k => k!.Bolum)
                .Include(ku => ku.UyelikTuru)
                .Where(ku => ku.AktifMi)
                .ToListAsync();
            var aktifUyelikMap = aktifUyelikler
                .GroupBy(ku => ku.KullaniciId)
                .ToDictionary(g => g.Key, g => g.First());

            var uyelikTurleri = await _context.KomisyonUyelikTurleri.AsNoTracking()
                .OrderBy(t => t.Id)
                .ToListAsync();

            using var wb = new XLWorkbook();
            var wsAtama = wb.Worksheets.Add("Komisyon_Atamalari");
            var wsKomisyon = wb.Worksheets.Add("Komisyon_Listesi");
            var wsUyelik = wb.Worksheets.Add("Gorev_Turleri");

            wsAtama.Cell(1, 1).Value = "Fakülte";
            wsAtama.Cell(1, 2).Value = "Bölüm";
            wsAtama.Cell(1, 3).Value = "Unvan";
            wsAtama.Cell(1, 4).Value = "Ad Soyad";
            wsAtama.Cell(1, 5).Value = "E-Posta";
            wsAtama.Cell(1, 6).Value = "Komisyon";
            wsAtama.Cell(1, 7).Value = "Görev Seçimi";

            var headerRange = wsAtama.Range("A1:G1");
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#1a365d");
            headerRange.Style.Font.FontColor = XLColor.White;
            wsAtama.SheetView.FreezeRows(1);

            int row = 2;
            foreach (var u in personeller)
            {
                wsAtama.Cell(row, 1).Value = u.Fakultesi?.FakultesiAdi ?? "-";
                wsAtama.Cell(row, 2).Value = u.Bolum?.BolumAdi ?? "-";
                wsAtama.Cell(row, 3).Value = u.Unvan?.UnvanAdi ?? "";
                wsAtama.Cell(row, 4).Value = $"{u.Ad} {u.Soyad}".Trim();
                wsAtama.Cell(row, 5).Value = u.Email;

                if (aktifUyelikMap.TryGetValue(u.Id, out var mevcutUye) && mevcutUye.Komisyon != null)
                {
                    wsAtama.Cell(row, 6).Value = BuildKomisyonExcelEtiketi(mevcutUye.Komisyon, bounds);
                    wsAtama.Cell(row, 7).Value = mevcutUye.UyelikTuru?.TurAdi ?? "";
                    wsAtama.Range(row, 6, row, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#ecfdf5");
                }
                else
                {
                    var varsayilanKom = komisyonlar.FirstOrDefault(k =>
                        k.FakulteId == u.FakultesiId && !KomisyonAtddikSayilir(k, bounds))
                        ?? komisyonlar.FirstOrDefault(k => k.FakulteId == u.FakultesiId);

                    if (varsayilanKom != null)
                        wsAtama.Cell(row, 6).Value = BuildKomisyonExcelEtiketi(varsayilanKom, bounds);

                    wsAtama.Cell(row, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#fffbeb");
                }

                row++;
            }

            if (personeller.Count == 0)
            {
                wsAtama.Cell(2, 1).Value = "Bu fakültede kayıtlı aktif öğretim elemanı bulunamadı.";
            }

            int lastDataRow = Math.Max(2, row - 1);

            wsKomisyon.Cell(1, 1).Value = "Komisyon";
            int kRow = 2;
            foreach (var k in komisyonlar)
            {
                wsKomisyon.Cell(kRow, 1).Value = BuildKomisyonExcelEtiketi(k, bounds);
                kRow++;
            }

            wsUyelik.Cell(1, 1).Value = "Görev";
            int uRow = 2;
            foreach (var t in uyelikTurleri)
            {
                wsUyelik.Cell(uRow, 1).Value = t.TurAdi;
                uRow++;
            }

            if (personeller.Count > 0)
            {
                if (komisyonlar.Count > 0)
                {
                    var komSource = wsKomisyon.Range(2, 1, 1 + komisyonlar.Count, 1);
                    wsAtama.Range(2, 6, lastDataRow, 6).CreateDataValidation().List(komSource, true);
                }
                if (uyelikTurleri.Count > 0)
                {
                    var uyeSource = wsUyelik.Range(2, 1, 1 + uyelikTurleri.Count, 1);
                    wsAtama.Range(2, 7, lastDataRow, 7).CreateDataValidation().List(uyeSource, true);
                }
            }

            wsAtama.Range(1, 1, lastDataRow, 7).SetAutoFilter();
            wsAtama.Columns(1, 5).AdjustToContents();
            wsAtama.Column(6).Width = 46;
            wsAtama.Column(7).Width = 22;

            wsKomisyon.Hide();
            wsUyelik.Hide();

            var fakAdDosya = "Tum_Fakulteler";
            if (fakulteId.HasValue && fakulteId.Value > 0)
            {
                var fak = await _context.Fakulteler.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fakulteId.Value);
                if (!string.IsNullOrWhiteSpace(fak?.FakultesiAdi))
                    fakAdDosya = Regex.Replace(fak.FakultesiAdi, @"[^a-zA-Z0-9ğüşıöçĞÜŞİÖÇ]+", "_").Trim('_');
            }

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"ATOSIS_Komisyon_{fakAdDosya}_{DateTime.Now:yyyyMMdd}.xlsx");
        }

        public async Task<IActionResult> OnPostSekreteryaImportKomisyonExcelAsync(IFormFile? excelFile)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!CurrentUserIsOversight()) return Forbid();

            if (excelFile == null || excelFile.Length == 0)
            {
                TempData["HataMesaji"] = "Lütfen doldurulmuş bir Excel (.xlsx) dosyası seçin.";
                return RedirectToPage();
            }

            if (!excelFile.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                TempData["HataMesaji"] = "Yalnızca .xlsx uzantılı Excel dosyaları yüklenebilir.";
                return RedirectToPage();
            }

            if (excelFile.Length > 10 * 1024 * 1024)
            {
                TempData["HataMesaji"] = "Excel dosyası 10 MB boyutundan büyük olamaz.";
                return RedirectToPage();
            }

            var komisyonlar = await _context.Komisyonlar.AsNoTracking()
                .Include(k => k.KomisyonTur)
                .Include(k => k.Fakultesi)
                .Include(k => k.Bolum)
                .Where(k => k.AktifMi)
                .ToListAsync();
            var bounds = BuildFakulteBolumsuzBirimTurMinMax(komisyonlar);

            var komisyonByEtiket = komisyonlar
                .GroupBy(k => BuildKomisyonExcelEtiketi(k, bounds), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var kullanicilar = await _context.Kullanicilar.AsNoTracking()
                .Where(u => u.Aktif)
                .ToListAsync();
            var kullaniciByEmail = kullanicilar
                .Where(u => !string.IsNullOrWhiteSpace(u.Email))
                .GroupBy(u => u.Email.Trim().ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First());

            var uyelikTurleri = await _context.KomisyonUyelikTurleri.AsNoTracking().ToListAsync();
            var tumMevcutUyelikler = await _context.KomisyonUyeleri.ToListAsync();
            var tumRoller = await _context.Kullanici_Roller.ToListAsync();

            int eklenen = 0;
            int guncellenen = 0;
            var hatalar = new List<string>();

            try
            {
                using var ms = new MemoryStream();
                await excelFile.CopyToAsync(ms);
                if (ms.Length < 4)
                {
                    TempData["HataMesaji"] = "Geçersiz Excel dosyası.";
                    return RedirectToPage();
                }
                ms.Position = 0;
                var sig = new byte[4];
                _ = ms.Read(sig, 0, 4);
                if (sig[0] != 0x50 || sig[1] != 0x4B || sig[2] != 0x03 || sig[3] != 0x04)
                {
                    TempData["HataMesaji"] = "Yüklenen dosya geçerli bir .xlsx içeriğine sahip değil.";
                    return RedirectToPage();
                }
                ms.Position = 0;

                using var wb = new XLWorkbook(ms);
                var ws = wb.Worksheets.FirstOrDefault(s => s.Name.Equals("Komisyon_Atamalari", StringComparison.OrdinalIgnoreCase))
                         ?? wb.Worksheet(1);

                var tr = CultureInfo.GetCultureInfo("tr-TR");
                var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
                if (lastRow > 2000)
                {
                    TempData["HataMesaji"] = "Tek seferde en fazla 2000 satır içe aktarılabilir.";
                    return RedirectToPage();
                }

                for (int r = 2; r <= lastRow; r++)
                {
                    var adSoyad = ws.Cell(r, 4).GetString().Trim();
                    var eposta = ws.Cell(r, 5).GetString().Trim();
                    var komText = ws.Cell(r, 6).GetString().Trim();
                    var gorevText = ws.Cell(r, 7).GetString().Trim();

                    if (string.IsNullOrWhiteSpace(gorevText))
                        continue;

                    if (!komisyonByEtiket.TryGetValue(komText, out var kom))
                    {
                        hatalar.Add($"Satır {r} ({adSoyad}): Geçerli komisyon seçilmedi.");
                        continue;
                    }

                    Kullanici? hedefKullanici = null;
                    if (!string.IsNullOrWhiteSpace(eposta) && kullaniciByEmail.TryGetValue(eposta.ToLowerInvariant(), out var uByMail))
                    {
                        hedefKullanici = uByMail;
                    }
                    else if (!string.IsNullOrWhiteSpace(adSoyad))
                    {
                        var aranan = adSoyad.ToUpper(tr);
                        hedefKullanici = kullanicilar.FirstOrDefault(u =>
                            $"{u.Ad} {u.Soyad}".Trim().ToUpper(tr) == aranan);
                    }

                    if (hedefKullanici == null)
                    {
                        hatalar.Add($"Satır {r}: Personel bulunamadı ({adSoyad} / {eposta}).");
                        continue;
                    }

                    var eslesenTur = uyelikTurleri.FirstOrDefault(t =>
                        t.TurAdi.Equals(gorevText, StringComparison.OrdinalIgnoreCase) ||
                        (gorevText.Contains("Başkan", StringComparison.OrdinalIgnoreCase) && t.Id == KomisyonUyelikBaskanId) ||
                        (gorevText.Contains("Üye", StringComparison.OrdinalIgnoreCase) && t.Id == KomisyonUyelikUyeId));

                    if (eslesenTur == null)
                    {
                        hatalar.Add($"Satır {r} ({adSoyad}): Geçerli görev seçilmedi ({gorevText}).");
                        continue;
                    }

                    var baskaKomisyonAktifMi = tumMevcutUyelikler.Any(ku =>
                        ku.KullaniciId == hedefKullanici.Id && ku.AktifMi && ku.KomisyonId != kom.Id);
                    if (baskaKomisyonAktifMi)
                    {
                        hatalar.Add($"Satır {r}: {hedefKullanici.Ad} {hedefKullanici.Soyad} başka bir komisyonda zaten aktif görevli.");
                        continue;
                    }

                    var ayniKomisyonKaydi = tumMevcutUyelikler.FirstOrDefault(ku =>
                        ku.KomisyonId == kom.Id && ku.KullaniciId == hedefKullanici.Id);

                    if (ayniKomisyonKaydi != null)
                    {
                        if (ayniKomisyonKaydi.AktifMi && ayniKomisyonKaydi.UyelikTuruId == eslesenTur.Id)
                            continue;

                        ayniKomisyonKaydi.AktifMi = true;
                        ayniKomisyonKaydi.UyelikTuruId = eslesenTur.Id;
                        guncellenen++;
                    }
                    else
                    {
                        var yeniKayit = new KomisyonUye
                        {
                            KomisyonId = kom.Id,
                            KullaniciId = hedefKullanici.Id,
                            UyelikTuruId = eslesenTur.Id,
                            AktifMi = true
                        };
                        _context.KomisyonUyeleri.Add(yeniKayit);
                        tumMevcutUyelikler.Add(yeniKayit);
                        eklenen++;
                    }

                    bool atddikMi = KomisyonAtddikSayilir(kom, bounds);
                    int atanacakRolId = atddikMi ? 4 : 3;
                    if (!tumRoller.Any(kr => kr.KullaniciId == hedefKullanici.Id && kr.RolId == atanacakRolId))
                    {
                        var yeniRol = new Kullanici_Roller { KullaniciId = hedefKullanici.Id, RolId = atanacakRolId };
                        _context.Kullanici_Roller.Add(yeniRol);
                        tumRoller.Add(yeniRol);
                    }
                }

                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "KOMISYON_EXCEL_IMPORT",
                    $"Excel ile komisyon ataması yapıldı. Eklenen: {eklenen}, Güncellenen: {guncellenen}, Uyarı: {hatalar.Count}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Komisyon Excel yükleme hatası");
                TempData["HataMesaji"] = "Excel dosyası okunurken hata oluştu. Lütfen sistemden indirdiğiniz şablonu kullanın.";
                return RedirectToPage();
            }

            var ozet = $"Excel işlendi: <b>{eklenen}</b> yeni üye eklendi, <b>{guncellenen}</b> kayıt güncellendi.";
            if (hatalar.Count > 0)
            {
                var ilkHatalar = string.Join("<br>", hatalar.Take(6).Select(System.Net.WebUtility.HtmlEncode));
                if (hatalar.Count > 6) ilkHatalar += $"<br>… ve {hatalar.Count - 6} satır daha.";
                TempData["BasariMesaji"] = $"{ozet}<br><br><small class='text-danger'><b>Atlanan Satırlar:</b><br>{ilkHatalar}</small>";
            }
            else
            {
                TempData["BasariMesaji"] = ozet;
            }

            return RedirectToPage();
        }

        
        public async Task<IActionResult> OnPostBaskanBirimUyeEkleAsync(int kullaniciId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");
            if (CurrentUserIsOversight()) return Forbid();

            var komisyonId = await ResolveBirimBaskanYonetilebilirKomisyonIdAsync(userId.Value);
            if (!komisyonId.HasValue)
            {
                TempData["BaskanBirimMesaj"] = "Bu işlem yalnızca birim komisyon başkanına açıktır.";
                return RedirectToPage();
            }

            var kom = await _context.Komisyonlar.AsNoTracking().FirstOrDefaultAsync(k => k.Id == komisyonId.Value);
            if (kom == null) return RedirectToPage();

            var yeniUye = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == kullaniciId);
            if (yeniUye == null)
            {
                TempData["BaskanBirimMesaj"] = "Kullanıcı bulunamadı.";
                return RedirectToPage();
            }
            if (kom.FakulteId.HasValue && yeniUye.FakultesiId != kom.FakulteId)
            {
                TempData["BaskanBirimMesaj"] = "Seçilen öğretim üyesi bu birim komisyonunun fakültesine ait değil.";
                return RedirectToPage();
            }
            if (kom.BolumId.HasValue && yeniUye.BolumId != kom.BolumId)
            {
                TempData["BaskanBirimMesaj"] = "Seçilen öğretim üyesi bu birim komisyonunun bölümüne ait değil.";
                return RedirectToPage();
            }
            if (kullaniciId == userId.Value)
            {
                TempData["BaskanBirimMesaj"] = "Kendinizi bu panelden üye olarak ekleyemezsiniz.";
                return RedirectToPage();
            }

            var mevcutKayit = await _context.KomisyonUyeleri
                .FirstOrDefaultAsync(ku => ku.KomisyonId == komisyonId.Value && ku.KullaniciId == kullaniciId);

            if (mevcutKayit != null)
            {
                if (mevcutKayit.AktifMi)
                {
                    TempData["BaskanBirimMesaj"] = "Bu kullanıcı zaten bu komisyonda aktif üye.";
                    return RedirectToPage();
                }
                mevcutKayit.AktifMi = true;
                mevcutKayit.UyelikTuruId = KomisyonUyelikUyeId;
            }
            else
            {
                _context.KomisyonUyeleri.Add(new KomisyonUye
                {
                    KomisyonId = komisyonId.Value,
                    KullaniciId = kullaniciId,
                    UyelikTuruId = KomisyonUyelikUyeId,
                    AktifMi = true
                });
            }

            var rolMevcutMu = await _context.Kullanici_Roller.AnyAsync(x => x.KullaniciId == kullaniciId && x.RolId == 3);
            if (!rolMevcutMu)
                _context.Kullanici_Roller.Add(new Kullanici_Roller { KullaniciId = kullaniciId, RolId = 3 });

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "BIRIM_KOMISYON_UYE_EKLE", $"Birim Başkanı, Kullanıcı ID:{kullaniciId} kişisini komisyona ekledi.", "KomisyonUyeleri", kullaniciId);
            TempData["BaskanBirimMesaj"] = "Komisyon üyesi eklendi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostBaskanBirimUyeCikarAsync(int komisyonUyeId)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");
            if (CurrentUserIsOversight()) return Forbid();

            var komisyonId = await ResolveBirimBaskanYonetilebilirKomisyonIdAsync(userId.Value);
            if (!komisyonId.HasValue) return Forbid();

            var row = await _context.KomisyonUyeleri
                .FirstOrDefaultAsync(ku => ku.Id == komisyonUyeId && ku.KomisyonId == komisyonId.Value);
            if (row == null)
            {
                TempData["BaskanBirimMesaj"] = "Kayıt bulunamadı.";
                return RedirectToPage();
            }
            if (row.UyelikTuruId == KomisyonUyelikBaskanId)
            {
                TempData["BaskanBirimMesaj"] = "Komisyon başkanı bu panelden kaldırılamaz.";
                return RedirectToPage();
            }

            var removedUserId = row.KullaniciId;
            row.AktifMi = false;
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "BIRIM_KOMISYON_UYE_CIKAR", $"Birim Başkanı, Üye ID:{komisyonUyeId} kişisini komisyondan çıkardı.", "KomisyonUyeleri", komisyonUyeId);

            var baskaAktifKomisyonuVarMi = await _context.KomisyonUyeleri
                .AnyAsync(ku => ku.KullaniciId == removedUserId && ku.AktifMi);

            if (!baskaAktifKomisyonuVarMi)
            {
                var silinecekRoller = await _context.Kullanici_Roller
                    .Where(kr => kr.KullaniciId == removedUserId && (kr.RolId == 3 || kr.RolId == 4))
                    .ToListAsync();

                if (silinecekRoller.Any())
                {
                    _context.Kullanici_Roller.RemoveRange(silinecekRoller);
                    await _context.SaveChangesAsync();
                }
            }

            TempData["BaskanBirimMesaj"] = "Üye komisyondan çıkarıldı.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnGetSekreteryaKomisyonKararlariAsync(int fakulteId, string tur)
        {
            if (!CurrentUserIsOversight()) return Unauthorized();
            var atddik = string.Equals(tur, "atddik", StringComparison.OrdinalIgnoreCase);

            var fakulteKomisyonlari = await _context.Komisyonlar.AsNoTracking()
                .Where(k => k.FakulteId == fakulteId)
                .ToListAsync();
            var komIds = KomisyonIdleriFakulteSekreterya(fakulteKomisyonlari, atddik);
            if (komIds.Count == 0)
            {
                return new JsonResult(new
                {
                    ok = true,
                    rows = Array.Empty<object>(),
                    message = atddik
                        ? "Bu fakülte için ATDDİK (fakülte düzeyi) komisyon kaydı bulunamadı."
                        : "Bu fakülte için birim (bölüm) komisyon kaydı bulunamadı."
                });
            }

            var basvurular = await _context.Basvurular.AsNoTracking()
                .Include(b => b.Kullanici)
                .Include(b => b.Durum)
                .Include(b => b.AkademikDonem)
                .Where(b => b.Kullanici != null && b.Kullanici.FakultesiId == fakulteId)
                .OrderByDescending(b => b.OlusturulmaTarihi)
                .ThenByDescending(b => b.Id)
                .ToListAsync();

            var basvuruIds = basvurular.Select(b => b.Id).ToList();
            var kararlar = await _context.KomisyonDegerlendirmeleri
                .AsNoTracking()
                .Include(k => k.KomisyonUye!).ThenInclude(ku => ku.Kullanici).ThenInclude(u => u!.Unvan)
                .Where(k => basvuruIds.Contains(k.BasvuruId) && k.KomisyonUye != null && komIds.Contains(k.KomisyonUye.KomisyonId))
                .ToListAsync();

            var byBasvuru = kararlar.GroupBy(k => k.BasvuruId).ToDictionary(g => g.Key, g => g.ToList());

            var rows = new List<object>();
            foreach (var b in basvurular)
            {
                byBasvuru.TryGetValue(b.Id, out var list);
                list ??= new List<KomisyonDegerlendirme>();

                var uyeList = list
                    .Where(k => k.KomisyonUye != null && (atddik || k.KomisyonUye.UyelikTuruId == 2))
                    .OrderBy(k => k.KomisyonUye!.UyelikTuruId)
                    .ThenBy(k => k.KomisyonUyeId)
                    .ToList();
                var uyeParts = uyeList.Select(k =>
                {
                    var ad = WebUtility.HtmlEncode($"{k.KomisyonUye!.Kullanici?.Ad} {k.KomisyonUye.Kullanici?.Soyad}".Trim());
                    return $"{ad}: {WebUtility.HtmlEncode(KararMetni(k.KararId))}";
                }).ToList();
                var uyeHtml = uyeParts.Count == 0 ? "" : string.Join("<br/>", uyeParts);

                var baskanTxt = "—";
                if (!atddik)
                {
                    var bk = list
                        .Where(k => k.KomisyonUye != null && k.KomisyonUye.UyelikTuruId == 1)
                        .OrderByDescending(k => k.DegerlendirmeTarihi)
                        .FirstOrDefault();
                    if (bk != null)
                    {
                        var ad = $"{bk.KomisyonUye!.Kullanici?.Ad} {bk.KomisyonUye.Kullanici?.Soyad}".Trim();
                        baskanTxt = $"{ad}: {KararMetni(bk.KararId)}";
                    }
                }

                var basvuruNo = !string.IsNullOrEmpty(b.BasvuruKod) ? "#" + b.BasvuruKod : "#" + b.Id.ToString("D6");
                rows.Add(new
                {
                    basvuruNo,
                    basvuruSahibi = b.Kullanici != null ? $"{b.Kullanici.Ad} {b.Kullanici.Soyad}" : "-",
                    donem = b.AkademikDonem?.DonemAdi ?? "-",
                    uyeKararlari = uyeHtml,
                    baskanKarari = baskanTxt,
                    sonDurum = b.Durum?.DurumAciklamasi ?? "-",
                    beyanPuan = FormatScoreInvariant(b.BeyanEdilenPuan),
                    onaylananPuan = b.OnaylananPuan.HasValue ? FormatScoreInvariant(b.OnaylananPuan) : "—"
                });
            }

            return new JsonResult(new { ok = true, rows });
        }

        public async Task<IActionResult> OnGetSekreteryaKullaniciBasvuruGecmisiAsync(int kullaniciId)
        {
            if (!CurrentUserIsOversight()) return Unauthorized();
            var kullanici = await _context.Kullanicilar.AsNoTracking()
                .Include(u => u.Unvan)
                .FirstOrDefaultAsync(u => u.Id == kullaniciId);
            if (kullanici == null) return NotFound();

            var basvurular = await _context.Basvurular.AsNoTracking()
                .Include(b => b.Durum)
                .Include(b => b.AkademikDonem)
                .Where(b => b.KullaniciId == kullaniciId)
                .OrderByDescending(b => b.OlusturulmaTarihi)
                .ThenByDescending(b => b.Id)
                .ToListAsync();

            var ids = basvurular.Select(b => b.Id).ToList();
            var tumNotlar = await _context.BasvuruDegerlendirmeNotlari.AsNoTracking()
                .Where(n => ids.Contains(n.BasvuruId))
                .OrderByDescending(n => n.IslemTarihi)
                .ToListAsync();

            var oylar = await _context.KomisyonDegerlendirmeleri.AsNoTracking()
                .Include(k => k.KomisyonUye).ThenInclude(ku => ku!.Komisyon)
                .Include(k => k.KomisyonUye).ThenInclude(ku => ku!.Kullanici)
                .Where(k => ids.Contains(k.BasvuruId))
                .ToListAsync();

            var tumKomisyonlar = await _context.Komisyonlar.AsNoTracking().ToListAsync();
            var komisyonBounds = BuildFakulteBolumsuzBirimTurMinMax(tumKomisyonlar);

            var basvuruDtos = basvurular.Select(b =>
            {
                var oyB = oylar.Where(x => x.BasvuruId == b.Id).ToList();
                string BirimOzet()
                {
                    var parts = oyB
                        .Where(x => KomisyonBirimSayilir(x.KomisyonUye?.Komisyon, komisyonBounds))
                        .Select(x =>
                        {
                            var ad = $"{x.KomisyonUye!.Kullanici?.Ad} {x.KomisyonUye.Kullanici?.Soyad}".Trim();
                            return $"{ad}: {KararMetni(x.KararId)}";
                        });
                    return string.Join(" | ", parts);
                }

                string AtddikOzet()
                {
                    var parts = oyB
                        .Where(x => KomisyonAtddikSayilir(x.KomisyonUye?.Komisyon, komisyonBounds))
                        .Select(x =>
                        {
                            var ad = $"{x.KomisyonUye!.Kullanici?.Ad} {x.KomisyonUye.Kullanici?.Soyad}".Trim();
                            return $"{ad}: {KararMetni(x.KararId)}";
                        });
                    return string.Join(" | ", parts);
                }

                var notlar = tumNotlar
                    .Where(n => n.BasvuruId == b.Id && !IsGizlenenSistemNotu(n.Aciklama))
                    .Take(20)
                    .Select(n => new
                    {
                        mesaj = n.Aciklama,
                        tarih = n.IslemTarihi.ToString("dd.MM.yyyy HH:mm")
                    })
                    .ToList();
                return new
                {
                    basvuruNo = !string.IsNullOrEmpty(b.BasvuruKod) ? "#" + b.BasvuruKod : "#" + b.Id.ToString("D6"),
                    donem = b.AkademikDonem?.DonemAdi ?? "-",
                    tarih = b.OlusturulmaTarihi?.ToString("dd.MM.yyyy HH:mm") ?? "-",
                    durum = b.Durum?.DurumAciklamasi ?? "-",
                    beyanPuan = FormatScoreInvariant(b.BeyanEdilenPuan),
                    onaylananPuan = b.OnaylananPuan.HasValue ? FormatScoreInvariant(b.OnaylananPuan) : "—",
                    sonKararAciklama = b.SonKararAciklama ?? "",
                    birimOylari = BirimOzet(),
                    atddikOylari = AtddikOzet(),
                    notlar
                };
            }).ToList();

            return new JsonResult(new
            {
                ok = true,
                adSoyad = $"{kullanici.Ad} {kullanici.Soyad}".Trim(),
                unvan = kullanici.Unvan?.UnvanAdi ?? "-",
                basvurular = basvuruDtos
            });
        }

        private static string KararMetni(int kararId) => kararId switch
        {
            3 => "Onay",
            4 => "Red",
            5 => "Revize",
            _ => "Belirsiz"
        };
        private static bool IsGizlenenSistemNotu(string? aciklama)
        {
            if (string.IsNullOrEmpty(aciklama)) return false;
            var t = aciklama;
            return t.Contains("Belgeler üzerindeki revize notlarını inceleyiniz", StringComparison.OrdinalIgnoreCase)
                   || t.Contains("ıslak imzalı belgelerin yüklenmesiyle nihai olarak tamamlanmıştır", StringComparison.OrdinalIgnoreCase);
        }

        public async Task<IActionResult> OnGetApplicationDetailsAsync(int id)
        {
            try
            {
                var userId = HttpContext.Session.GetInt32("UserId");
                var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
                var userRole = HttpContext.Session.GetString("SelectedRolAdi") ?? "";

                bool isOversight = selectedRolId == 5 || selectedRolId == 6 || selectedRolId == 2;
                bool isAtddik = selectedRolId == 4;
                bool isBirim = selectedRolId == 3;
                bool isCommission = isBirim || isAtddik || isOversight;
                await LoadSurecTakvimiAsync();

                var basvuru = await _context.Basvurular
                    .Include(b => b.Kullanici).ThenInclude(k => k != null ? k.Unvan : null)
                    .Include(b => b.AkademikDonem)
                    .Include(b => b.Durum)
                    .FirstOrDefaultAsync(b => b.Id == id);

                if (basvuru == null) return NotFound();
                if (!userId.HasValue) return Unauthorized();
                if (!isCommission && basvuru.KullaniciId != userId.Value) return Forbid();

                KomisyonUye? aktifKomisyonUyeligi = null;
                if ((isBirim || isAtddik) && !isOversight)
                {
                    aktifKomisyonUyeligi = await ResolveActiveKomisyonUyeligiAsync(userId.Value, isAtddik);
                    if (basvuru.KullaniciId != userId.Value)
                    {
                        if (aktifKomisyonUyeligi == null) return Forbid();
                        if (isBirim)
                        {
                            var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                            if (currentUser?.FakultesiId != basvuru.Kullanici?.FakultesiId) return Forbid();
                            if (aktifKomisyonUyeligi.Komisyon?.FakulteId.HasValue == true && basvuru.Kullanici?.FakultesiId != aktifKomisyonUyeligi.Komisyon.FakulteId)
                                return Forbid();
                            if (aktifKomisyonUyeligi.Komisyon?.BolumId.HasValue == true && basvuru.Kullanici?.BolumId != aktifKomisyonUyeligi.Komisyon.BolumId)
                                return Forbid();
                        }
                    }
                }
                bool isStandardUser = !isCommission;

                var itirazNotuRaw = await _context.BasvuruDegerlendirmeNotlari
                    .Where(n => n.BasvuruId == id && n.DurumId == 7)
                    .OrderByDescending(n => n.IslemTarihi)
                    .Select(n => n.Aciklama)
                    .FirstOrDefaultAsync();
                // System.Net.WebUtility kullanarak veriyi decode ediyoruz
                string itirazGerekcesi = System.Net.WebUtility.HtmlDecode(itirazNotuRaw?.Replace("PERSONEL İTİRAZI: ", "") ?? "");

                string? uyeKararMetni = null;
                if (aktifKomisyonUyeligi != null)
                {
                    var uyeKarar = await _context.KomisyonDegerlendirmeleri
                        .AsNoTracking()
                        .FirstOrDefaultAsync(k => k.BasvuruId == id && k.KomisyonUyeId == aktifKomisyonUyeligi.Id);

                    if (uyeKarar != null)
                    {
                        uyeKararMetni = uyeKarar.KararId switch { 3 => "Onay", 4 => "Red", 5 => "Revize", _ => null };
                    }
                }

                var dosyalarRaw = await _context.BasvuruDosyalari
                    .AsNoTracking()
                    .Where(d => d.BasvurularId == id)
                    .Select(d => new { d.Id, d.DosyaYolu, d.DosyaAdi, d.BasvuruFaaliyetId })
                    .ToListAsync();

                var faaliyetlerRaw = await _context.BasvuruFaaliyetleri
                    .AsNoTracking()
                    .Where(f => f.BasvurularId == id)
                    .OrderBy(f => f.Id)
                    .ToListAsync();

                var gorunurRevizeMesajlari = await _context.BasvuruRevizeMesajlari
                    .AsNoTracking()
                    .Where(m => m.BasvuruId == id
                             && (m.GonderenKullaniciId == userId.Value || m.AliciKullaniciId == userId.Value)
                             && (!isCommission || !m.TaslakMi))
                    .OrderBy(m => m.OlusturulmaTarihi)
                    .ToListAsync();

                var mesajTarafIds = gorunurRevizeMesajlari
                    .SelectMany(m => new[] { m.GonderenKullaniciId, m.AliciKullaniciId })
                    .Distinct()
                    .ToList();

                var mesajAdMap = await _context.Kullanicilar
                    .AsNoTracking()
                    .Where(k => mesajTarafIds.Contains(k.Id))
                    .ToDictionaryAsync(k => k.Id, k => $"{k.Ad} {k.Soyad}".Trim());

                var tumNotlarRaw = await _context.BasvuruDegerlendirmeNotlari
                    .Where(n => n.BasvuruId == id)
                    .OrderByDescending(n => n.IslemTarihi)
                    .ToListAsync();

                var filteredNotlar = tumNotlarRaw
                    .Where(n => !IsGizlenenSistemNotu(n.Aciklama))
                    .Select(n => new { Mesaj = n.Aciklama, Tarih = n.IslemTarihi.ToString("dd.MM.yyyy HH:mm"), DurumId = n.DurumId })
                    .ToList();

                var istatistik = await _context.KomisyonDegerlendirmeleri
                    .Include(k => k.KomisyonUye)
                    .Where(k => k.BasvuruId == id && k.KomisyonUye != null && k.KomisyonUye.AktifMi == true)
                    .Where(k => aktifKomisyonUyeligi != null && k.KomisyonUye.KomisyonId == aktifKomisyonUyeligi.KomisyonId)
                    .GroupBy(k => k.KararId)
                    .Select(g => new { KararId = g.Key, Adet = g.Count() })
                    .ToListAsync();
                bool isStaff = !isStandardUser;
                bool preliminaryOpen = AktifTakvim != null &&
                                       DateTime.Now >= AktifTakvim.OnSonucIlanBaslangic &&
                                       DateTime.Now <= AktifTakvim.OnSonucIlanBitis;
                bool finalOpen = AktifTakvim != null &&
                                 DateTime.Now >= AktifTakvim.KesinSonucIlanTarihi;

                bool isAtddikFinal = basvuru.SonKararAciklama != null && basvuru.SonKararAciklama.Contains("(ATDDİK)");
                bool isAppealFinal = (basvuru.SonKararAciklama != null && basvuru.SonKararAciklama.Contains("İTİRAZ")) || basvuru.DurumId == 7;

                string gosterilecekDurum = basvuru.Durum?.DurumAciklamasi ?? "Bilinmiyor";
                bool detaylariGoster = isStaff;

                var uyeFaaliyetDegerlendirmeleri = (isCommission && userId.HasValue && (selectedRolId == 3 || selectedRolId == 4))
                    ? await _context.BasvuruFaaliyetDegerlendirmeleri
                        .AsNoTracking()
                        .Where(d => d.BasvurularId == id && d.KullaniciId == userId.Value && d.RolId == selectedRolId)
                        .ToDictionaryAsync(d => d.BasvuruFaaliyetId)
                    : new Dictionary<int, BasvuruFaaliyetDegerlendirme>();
                
                // <-- BURAYA EKLEYİN -->
                var basvuranRevizeKayitlari = (!isCommission && basvuru.DurumId == 5)
                    ? await _context.BasvuruFaaliyetDegerlendirmeleri
                        .AsNoTracking()
                        .Where(d => d.BasvurularId == id && (d.Durum == "Revize" || !string.IsNullOrEmpty(d.RevizeNotu)))
                        .OrderBy(d => d.Tarih)
                        .ToListAsync()
                    : new List<BasvuruFaaliyetDegerlendirme>();

                var revizeUyeAdMap = basvuranRevizeKayitlari.Any()
                    ? await _context.Kullanicilar
                        .AsNoTracking()
                        .Where(u => basvuranRevizeKayitlari.Select(r => r.KullaniciId).Distinct().Contains(u.Id))
                        .ToDictionaryAsync(u => u.Id, u => (u.Ad + " " + u.Soyad).Trim())
                    : new Dictionary<int, string>();

                decimal gosterilecekPuanValue;
                if (isCommission && (selectedRolId == 3 || selectedRolId == 4))
                {
                    var uyeKatToplam = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                    foreach (var item in faaliyetlerRaw)
                    {
                        uyeFaaliyetDegerlendirmeleri.TryGetValue(item.Id, out var uyeOy);
                        if (uyeOy?.Durum == "Reddedildi") continue;
                        decimal p = uyeOy?.OnayPuan ?? item.BeyanPuan;
                        var kat = string.IsNullOrWhiteSpace(item.KategoriKodu) ? "GENEL" : item.KategoriKodu;
                        uyeKatToplam[kat] = (uyeKatToplam.TryGetValue(kat, out var cur) ? cur : 0m) + p;
                    }
                    gosterilecekPuanValue = faaliyetlerRaw.Count > 0
                        ? Math.Min(100m, uyeKatToplam.Values.Sum(v => Math.Min(30m, v)))
                        : (basvuru.BeyanEdilenPuan ?? 0m);
                }
                else
                {
                    gosterilecekPuanValue = (basvuru.OnaylananPuan.HasValue && basvuru.OnaylananPuan.Value > 0)
                        ? basvuru.OnaylananPuan.Value
                        : (basvuru.BeyanEdilenPuan ?? 0m);
                }
                bool hasAnyRevision = await _context.BasvuruDegerlendirmeNotlari.AnyAsync(n => n.BasvuruId == id && n.DurumId == 5);
                bool hasAtddikRevision = await _context.BasvuruDegerlendirmeNotlari.AnyAsync(n => n.BasvuruId == id && n.DurumId == 5 && n.Aciklama.Contains("(ATDDİK)"));

                if (!isStaff)
                {
                    if (basvuru.DurumId == 5)
                    {
                        gosterilecekDurum = "Revize İstendi";
                        detaylariGoster = true;
                    }
                    
                    else if (basvuru.DurumId == 1 || basvuru.DurumId == 2 || (basvuru.DurumId == 3 && !isAtddikFinal))
                    {
                        gosterilecekDurum = "Birim Komisyonu Değerlendirme Sürecinde";
                        detaylariGoster = false;
                    }
                    
                    else if (basvuru.DurumId == 6 && !isAtddikFinal)
                    {
                        gosterilecekDurum = "ATDDİK'e sevk edildi";
                        detaylariGoster = false;
                    }
                    else if (basvuru.DurumId == 3 || basvuru.DurumId == 4)
                    {
                        if (finalOpen) { gosterilecekDurum = (basvuru.DurumId == 3) ? "Onaylandı (Kesin)" : "Reddedildi (Kesin)"; detaylariGoster = true; }
                        else if (isAtddikFinal && preliminaryOpen) { gosterilecekDurum = (basvuru.DurumId == 3) ? "Onaylandı" : "Reddedildi"; detaylariGoster = true; }
                        else if (isAppealFinal) { gosterilecekDurum = "ATDDİK İtiraz İnceleme Sürecinde"; detaylariGoster = false; }
                        else { gosterilecekDurum = "ATDDİK'e sevk edildi"; detaylariGoster = false; }
                    }
                    else if (basvuru.DurumId == 7) { gosterilecekDurum = "İtiraz İnceleme Sürecinde"; detaylariGoster = true; }
                }
                var dosyalar = dosyalarRaw.Select(d =>
                {
                    var ozelKomisyonNotlari = gorunurRevizeMesajlari
                        .Where(m => m.GonderenRol == "KOMISYON" && m.BasvuruFaaliyetId == d.BasvuruFaaliyetId)
                        .Select(m => $"[{m.OlusturulmaTarihi:dd.MM.yyyy HH:mm:ss}] ({mesajAdMap.GetValueOrDefault(m.GonderenKullaniciId, "Komisyon")}): {m.Mesaj}");
                    return new
                    {
                        d.Id,
                        DosyaYolu = $"/Index?handler=DownloadFile&id={d.Id}",
                        d.DosyaAdi,
                        RevizeNotu = detaylariGoster ? string.Join("\n", ozelKomisyonNotlari) : null,
                        d.BasvuruFaaliyetId
                    };
                }).ToList();

                bool hasBirimDegerlendirmeIstisna = await HasActiveExceptionAsync(basvuru.KullaniciId, "BIRIM_DEGERLENDIRME");
                bool hasAtddikDegerlendirmeIstisna = await HasActiveExceptionAsync(basvuru.KullaniciId, "ATDDIK_DEGERLENDIRME");
                return new JsonResult(new
                {
                    Id = basvuru.Id,
                    AdSoyad = (basvuru.Kullanici != null ? (basvuru.Kullanici.Ad + " " + basvuru.Kullanici.Soyad) : "Bilinmiyor"),
                    Unvan = basvuru.Kullanici?.Unvan?.UnvanAdi ?? "-",
                    Donem = basvuru.AkademikDonem?.DonemAdi ?? "-",
                    BeyanPuan = FormatScoreInvariant(basvuru.BeyanEdilenPuan),
                    OnaylananPuan = FormatScoreInvariant(gosterilecekPuanValue),
                    IsPointRevised = (basvuru.OnaylananPuan.HasValue && basvuru.OnaylananPuan > 0 && Math.Abs(basvuru.OnaylananPuan.Value - (basvuru.BeyanEdilenPuan ?? 0)) > 0.0001m),
                    Tarih = basvuru.OlusturulmaTarihi?.ToString("dd.MM.yyyy HH:mm") ?? "-",
                    Durum = gosterilecekDurum,
                    DurumId = basvuru.DurumId,
                    HasBirimIstisna = hasBirimDegerlendirmeIstisna,
                    HasAtddikIstisna = hasAtddikDegerlendirmeIstisna,
                    ItirazGerekcesi = itirazGerekcesi,
                    Dosyalar = dosyalar,
                    Faaliyetler = faaliyetlerRaw.Select(f =>
                    {
                        var d = dosyalar.FirstOrDefault(x => x.BasvuruFaaliyetId == f.Id);
                        uyeFaaliyetDegerlendirmeleri.TryGetValue(f.Id, out var kisiselOy);
                        var buFaaliyetRevizeleri = basvuranRevizeKayitlari
                            .Where(r => r.BasvuruFaaliyetId == f.Id)
                            .ToList();

                        string gorunenDurum;
                        decimal? gorunenOnayPuan;
                        string? gorunenRevizeNotu = null;
                        string? gorunenRevizeCevabi = null;

                        if (!detaylariGoster)
                        {
                            gorunenDurum = "İnceleniyor";
                            gorunenOnayPuan = null;
                        }
                        else if (isCommission && (selectedRolId == 3 || selectedRolId == 4))
                        {
                            gorunenDurum = kisiselOy?.Durum ?? "Beklemede";
                            gorunenOnayPuan = kisiselOy?.OnayPuan;
                            gorunenRevizeNotu = kisiselOy?.RevizeNotu;
                            gorunenRevizeCevabi = !string.IsNullOrWhiteSpace(kisiselOy?.RevizeCevabi)
                                ? string.Join("\n", kisiselOy.RevizeCevabi.Replace("\r\n", "\n").Split('\n').Where(line => !line.TrimStart().StartsWith("[TASLAK]")))
                                : null;
                        }
                        else
                        {
                            bool faaliyetRevizede = basvuru.DurumId == 5 &&
                                (buFaaliyetRevizeleri.Any(r => r.Durum == "Revize") || f.Durum == "Revize");
                            gorunenDurum = faaliyetRevizede ? "Revize" : f.Durum;
                            gorunenOnayPuan = f.OnayPuan;
                            gorunenRevizeNotu = buFaaliyetRevizeleri.Any()
                                ? string.Join("\n", buFaaliyetRevizeleri.Select(r => r.RevizeNotu).Where(s => !string.IsNullOrWhiteSpace(s)))
                                : f.RevizeNotu;
                            gorunenRevizeCevabi = buFaaliyetRevizeleri.Any()
                                ? string.Join("\n", buFaaliyetRevizeleri.Select(r => r.RevizeCevabi).Where(s => !string.IsNullOrWhiteSpace(s)))
                                : f.RevizeCevabi;
                        }

                        var revizeGruplari = (!isCommission && detaylariGoster)
                            ? buFaaliyetRevizeleri.Select(r => new
                            {
                                HedefKullaniciId = r.KullaniciId,
                                HedefAdSoyad = revizeUyeAdMap.TryGetValue(r.KullaniciId, out var ad) ? ad : "Komisyon Üyesi",
                                RevizeNotu = r.RevizeNotu,
                                RevizeCevabi = r.RevizeCevabi
                            }).ToList()
                            : null;

                        return new
                        {
                            f.Id,
                            f.KategoriKodu,
                            f.MaddeKodu,
                            f.FaaliyetAdi,
                            f.Detay,
                            f.Yil,
                            f.KisiSayisi,
                            f.YazarSirasi,
                            f.BeyanPuan,
                            OnayPuan = gorunenOnayPuan,
                            Durum = gorunenDurum,
                            RevizeNotu = gorunenRevizeNotu,
                            RevizeCevabi = gorunenRevizeCevabi,
                            RevizeGruplari = revizeGruplari,

                            f.YoksisKaynakli,
                            DosyaId = d?.Id,
                            DosyaYolu = d != null ? $"/Index?handler=DownloadFile&id={d.Id}" : null,
                            DosyaAdi = d?.DosyaAdi
                        };
                    }).ToList(),
                    Gecmis = filteredNotlar,
                    UyeKarari = uyeKararMetni,
                    Aciklama = detaylariGoster ? (!string.IsNullOrEmpty(basvuru.SonKararAciklama) ? basvuru.SonKararAciklama : (tumNotlarRaw.FirstOrDefault(n => n.DurumId == 5)?.Aciklama ?? "")) : "Sonuçlar ilan tarihinde açıklanacaktır.",
                    OylamaOzeti = new
                    {
                        Onay = istatistik.FirstOrDefault(x => x.KararId == 3)?.Adet ?? 0,
                        Red = istatistik.FirstOrDefault(x => x.KararId == 4)?.Adet ?? 0,
                        Revize = (selectedRolId == 4 || basvuru.DurumId == 6 || isAtddikFinal)
                            ? basvuru.AtddikRevizeSayisi
                            : basvuru.BirimRevizeSayisi
                    }
                });
            }
            catch (Exception ex)
            {
                // Session'dan ismi alalım
                string fullName = HttpContext.Session.GetString("UserName") ?? "Bilinmeyen Kullanıcı";
                int? currentId = HttpContext.Session.GetInt32("UserId");

                await _logService.HataLogYazAsync(ex);
                await _context.SaveChangesAsync();
                return BadRequest("Detaylar yüklenirken bir hata oluştu.");
            }
        }
        private async Task LoadRealDashboardDataAsync(int userId)
        {
            await LoadSurecTakvimiAsync();
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            var selectedRolAdi = HttpContext.Session.GetString("SelectedRolAdi") ?? "";

            IsAtddikRole = (selectedRolId == 4);
            IsSekreteryaRole = (selectedRolId == 5 || selectedRolAdi.Contains("Sekreterya", StringComparison.OrdinalIgnoreCase));
            IsYetkiliRole = (selectedRolId == 2 || selectedRolAdi.Contains("Yetkili", StringComparison.OrdinalIgnoreCase));
            IsSuperUser = (selectedRolId == 6 || selectedRolAdi.Contains("Süper", StringComparison.OrdinalIgnoreCase));
            IsOversightRole = IsSekreteryaRole || IsSuperUser || IsYetkiliRole;
            IsKomisyonRole = selectedRolAdi.Contains("Komisyon") || selectedRolAdi.Contains("Birim") || selectedRolAdi.Contains("Yönetici") || IsOversightRole;

            var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            int? userFacultyId = currentUser?.FakultesiId;

            IQueryable<Basvuru> query = _context.Basvurular
                 .Include(b => b.Kullanici)
                 .Include(b => b.Durum)
                 .Include(b => b.AkademikDonem);

            if (IsOversightRole)
            {
                var dFilter = HttpContext.Session.GetInt32("SekreteryaDonemFilter");
                if (dFilter.HasValue && dFilter.Value > 0)
                    query = query.Where(b => b.DonemId == dFilter.Value);
            }

            bool isKomisyonBaskani = false;
            int? currentKomisyonUyeId = null;
            var nowIstisna = DateTime.Now;
            var birimIstisnaUserIds = await _context.BireyselSureIstisnalari
                .AsNoTracking()
                .Where(x => x.IslemTuru == "BIRIM_DEGERLENDIRME" && x.AktifMi && x.BaslangicTarihi <= nowIstisna && x.BitisTarihi >= nowIstisna)
                .Select(x => x.KullaniciId)
                .Distinct()
                .ToListAsync();
            var atddikIstisnaUserIds = await _context.BireyselSureIstisnalari
                .AsNoTracking()
                .Where(x => x.IslemTuru == "ATDDIK_DEGERLENDIRME" && x.AktifMi && x.BaslangicTarihi <= nowIstisna && x.BitisTarihi >= nowIstisna)
                .Select(x => x.KullaniciId)
                .Distinct()
                .ToListAsync();

            if (IsAtddikRole && !IsOversightRole)
            {
                var atddikUye = await ResolveActiveKomisyonUyeligiAsync(userId, atddikRoluMu: true);
                if (atddikUye != null) { currentKomisyonUyeId = atddikUye.Id; CurrentKomisyonId = atddikUye.KomisyonId; }

                var allowedStatuses = new List<int>();
                if (IsAtddikIncelemeAcik) { allowedStatuses.Add(6); }
                if (IsItirazDegerlendirmeAcik) { allowedStatuses.Add(7); }

                query = query.Where(b =>
                    allowedStatuses.Contains(b.DurumId) ||
                    (atddikIstisnaUserIds.Contains(b.KullaniciId) && (b.DurumId == 6 || b.DurumId == 7)) ||
                    ((b.DurumId == 3 || b.DurumId == 4 || b.DurumId == 5) &&
                     _context.KomisyonDegerlendirmeleri.Any(kd => kd.BasvuruId == b.Id && kd.KomisyonUyeId == currentKomisyonUyeId))
                );
            }
            else if (IsKomisyonRole && !IsAtddikRole && !IsOversightRole)
            {
                var birimUye = await ResolveActiveKomisyonUyeligiAsync(userId, atddikRoluMu: false);
                if (birimUye != null) { currentKomisyonUyeId = birimUye.Id; CurrentKomisyonId = birimUye.KomisyonId; isKomisyonBaskani = (birimUye.UyelikTuruId == 1); }
                query = query.Where(b => b.Kullanici != null && b.Kullanici.FakultesiId == userFacultyId);

                var birimNormalStatuses = new[] { 1, 2, 3, 4, 5 };
                if (IsBirimIncelemeAcik || IsBirimEvrakTeslimAcik)
                {
                    query = query.Where(b => birimNormalStatuses.Contains(b.DurumId));
                }
                else
                {
                    query = query.Where(b => birimIstisnaUserIds.Contains(b.KullaniciId) && birimNormalStatuses.Contains(b.DurumId));
                }
            }
            else if (!IsOversightRole)
            {
                query = query.Where(b => b.KullaniciId == userId);
            }

            var dbBasvurular = await query
                .OrderByDescending(b => b.OlusturulmaTarihi ?? DateTime.MinValue)
                .ThenByDescending(b => b.Id)
                .ToListAsync();

            var kendiKararSet = new HashSet<int>();
            if ((IsKomisyonRole || IsAtddikRole) && currentKomisyonUyeId.HasValue && !IsOversightRole)
                kendiKararSet = new HashSet<int>(await _context.KomisyonDegerlendirmeleri.Where(k => k.KomisyonUyeId == currentKomisyonUyeId.Value).Select(k => k.BasvuruId).ToListAsync());

            var atddikRevizeIds = await _context.BasvuruDegerlendirmeNotlari.AsNoTracking().Where(n => n.DurumId == 5 && n.Aciklama.Contains("(ATDDİK)")).Select(n => n.BasvuruId).Distinct().ToListAsync();
            var revizeGecmisiOlanlar = await _context.BasvuruDegerlendirmeNotlari.AsNoTracking().Where(n => n.DurumId == 5).Select(n => n.BasvuruId).Distinct().ToListAsync();

            BasvuruListesi = dbBasvurular.Select(b =>
            {
                var gorunenDurumId = b.DurumId;
                string gorunenDurumAdi;

                bool isStandardUser = !IsKomisyonRole && !IsAtddikRole && !IsOversightRole;
                bool preliminaryOpen = AktifTakvim != null && DateTime.Now >= AktifTakvim.OnSonucIlanBaslangic && DateTime.Now <= AktifTakvim.OnSonucIlanBitis;
                bool finalOpen = AktifTakvim != null && DateTime.Now >= AktifTakvim.KesinSonucIlanTarihi;
                bool isAtddikNihai = b.SonKararAciklama != null && b.SonKararAciklama.Contains("(ATDDİK)");
                bool isAppealOutcome = b.SonKararAciklama != null && b.SonKararAciklama.Contains("İTİRAZ");

                bool hasVoted = kendiKararSet.Contains(b.Id);

                bool isBirimResubmit = b.DurumId == 1 && revizeGecmisiOlanlar.Contains(b.Id) && !atddikRevizeIds.Contains(b.Id);
                bool isAtddikResubmit = (b.DurumId == 6 || b.DurumId == 7) && atddikRevizeIds.Contains(b.Id);
                bool resubmitMevcut = isBirimResubmit || isAtddikResubmit;

                if (IsAtddikRole && !IsOversightRole)
                {
                    if (b.DurumId == 3 || b.DurumId == 4 || b.DurumId == 5) { gorunenDurumId = b.DurumId; gorunenDurumAdi = b.Durum?.DurumAciklamasi ?? "-"; }
                    else if (b.DurumId == 7) { gorunenDurumId = 7; gorunenDurumAdi = "İtiraz Edildi"; }
                    else if (hasVoted) { gorunenDurumId = 2; gorunenDurumAdi = "İncelemede"; }
                    else if (b.DurumId == 1 || b.DurumId == 2 || b.DurumId == 6) { gorunenDurumId = 1; gorunenDurumAdi = "Yeni Başvuru"; }
                    else { gorunenDurumAdi = b.Durum?.DurumAciklamasi ?? "-"; }
                }
                else if (IsKomisyonRole && !IsAtddikRole && !IsOversightRole)
                {
                    if (isAtddikNihai && (b.DurumId == 3 || b.DurumId == 4))
                    {
                        gorunenDurumAdi = b.Durum?.DurumAciklamasi ?? "-";
                    }
                    else if (b.DurumId == 6 || b.DurumId == 7 || (b.DurumId == 5 && isAtddikNihai))
                    {
                        gorunenDurumAdi = "ATDDİK'e sevk edildi";
                        gorunenDurumId = 6; 
                    }
                    else if (b.DurumId == 3)
                    {
                        gorunenDurumAdi = "Birim komisyon süreci tamamlandı";
                    }
                    else if (b.DurumId == 5)
                    {
                        gorunenDurumAdi = "Revize İstendi";
                    }
                    else if (hasVoted)
                    {
                        gorunenDurumId = 2;
                        gorunenDurumAdi = "İncelemede";
                    }
                    else
                    {
                        gorunenDurumId = 1;
                        gorunenDurumAdi = "Yeni Başvuru";
                    }
                }
                else if (isStandardUser)
                {                  
                    if (b.DurumId == 5) gorunenDurumAdi = "Revize İstendi";
               
                    else if (b.DurumId == 1 || b.DurumId == 2 || (b.DurumId == 3 && !isAtddikNihai))
                    {
                        gorunenDurumAdi = "Birim Komisyonu Değerlendirme Sürecinde";
                        gorunenDurumId = 2; 
                    }

                    else if (b.DurumId == 6 && !isAtddikNihai)
                    {
                        gorunenDurumAdi = "ATDDİK'e sevk edildi";
                    }

                    else if (b.DurumId == 3 || b.DurumId == 4)
                    {
                        if (finalOpen) gorunenDurumAdi = (b.DurumId == 3) ? "Onaylandı (Kesin)" : "Reddedildi (Kesin)";
                        else if (isAtddikNihai && preliminaryOpen) gorunenDurumAdi = (b.DurumId == 3) ? "Onaylandı" : "Reddedildi";
                        else if (isAppealOutcome) { gorunenDurumAdi = "ATDDİK İtiraz İncelemede"; gorunenDurumId = 7; }
                        else { gorunenDurumAdi = "ATDDİK'e sevk edildi"; gorunenDurumId = 6; }
                    }
                    else if (b.DurumId == 7) { gorunenDurumAdi = "İtiraz İnceleme Sürecinde"; gorunenDurumId = 7; }
                    else { gorunenDurumAdi = b.Durum?.DurumAciklamasi ?? "Süreçte"; }
                }
                else { gorunenDurumAdi = b.Durum?.DurumAciklamasi ?? "-"; }

                bool hasDegerlendirmeIstisnasi = false;
                if (IsAtddikRole && !IsOversightRole)
                    hasDegerlendirmeIstisnasi = atddikIstisnaUserIds.Contains(b.KullaniciId);
                else if (IsKomisyonRole && !IsAtddikRole && !IsOversightRole)
                    hasDegerlendirmeIstisnasi = birimIstisnaUserIds.Contains(b.KullaniciId);

                return new BasvuruOzetDto
                {
                    Id = b.Id,
                    BasvuruNo = !string.IsNullOrEmpty(b.BasvuruKod) ? "#" + b.BasvuruKod : "#" + b.Id.ToString("D6"),
                    BasvuruSahibi = b.Kullanici != null ? b.Kullanici.Ad + " " + b.Kullanici.Soyad : "Bilinmiyor",
                    Donem = b.AkademikDonem?.DonemAdi ?? "-",
                    Tarih = b.OlusturulmaTarihi?.ToString("dd.MM.yyyy HH:mm") ?? "-",
                    Durum = gorunenDurumAdi,
                    DurumId = gorunenDurumId,
                    BeyanPuan = (b.OnaylananPuan.HasValue && b.OnaylananPuan.Value > 0 ? b.OnaylananPuan.Value : (b.BeyanEdilenPuan ?? 0)).ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                    SonKararAciklama = b.SonKararAciklama,
                    IsRevisedReturn = resubmitMevcut,
                    HasDegerlendirmeIstisnasi = hasDegerlendirmeIstisnasi
                };
            }).ToList();

            bool IsAtddikNihai(BasvuruOzetDto b) => b.SonKararAciklama != null && b.SonKararAciklama.Contains("(ATDDİK)");

            if (IsOversightRole) 
            {
                DashboardData = new DashboardStatsDto
                {
                    ToplamBasvuru = BasvuruListesi.Count,
                    YeniBasvuruSayisi = BasvuruListesi.Count(x => x.DurumId == 1),
                    OnaylananBasvuru = BasvuruListesi.Count(x => x.DurumId == 3 && IsAtddikNihai(x)),
                    ReddedilenBasvuru = BasvuruListesi.Count(x => x.DurumId == 4 && IsAtddikNihai(x)),
                    RevizeBasvuru = BasvuruListesi.Count(x => x.DurumId == 5),
                    BekleyenBasvuru = BasvuruListesi.Count(x => x.DurumId == 2 || x.DurumId == 6),
                    ItirazSayisi = BasvuruListesi.Count(x => x.DurumId == 7)
                };
            }
            else if (IsAtddikRole) 
            {
                DashboardData = new DashboardStatsDto
                {
                    ToplamBasvuru = BasvuruListesi.Count,
                    YeniBasvuruSayisi = 0,
                    OnaylananBasvuru = BasvuruListesi.Count(x => x.DurumId == 3),
                    ReddedilenBasvuru = BasvuruListesi.Count(x => x.DurumId == 4),
                    RevizeBasvuru = BasvuruListesi.Count(x => x.DurumId == 5),
                    BekleyenBasvuru = BasvuruListesi.Count(x => x.DurumId == 1 || x.DurumId == 2),

                    ItirazSayisi = BasvuruListesi.Count(x => x.DurumId == 7)
                };
            }
            else if (IsKomisyonRole) 
            {
                DashboardData = new DashboardStatsDto
                {
                    ToplamBasvuru = BasvuruListesi.Count,
                    YeniBasvuruSayisi = BasvuruListesi.Count(x => x.DurumId == 1),
                    OnaylananBasvuru = BasvuruListesi.Count(x => (x.DurumId == 3 || x.DurumId == 4) && IsAtddikNihai(x)),
                    ReddedilenBasvuru = 0,
                    RevizeBasvuru = BasvuruListesi.Count(x => x.DurumId == 5),
                    BekleyenBasvuru = BasvuruListesi.Count(x => x.DurumId == 2),
                    ItirazSayisi = BasvuruListesi.Count(x => x.DurumId == 7)
                };
            }
            else 
            {
                DashboardData = new DashboardStatsDto
                {
                    ToplamBasvuru = BasvuruListesi.Count,
                    YeniBasvuruSayisi = 0,
                    OnaylananBasvuru = BasvuruListesi.Count(x => x.DurumId == 3),
                    ReddedilenBasvuru = BasvuruListesi.Count(x => x.DurumId == 4),
                    RevizeBasvuru = BasvuruListesi.Count(x => x.DurumId == 5),
                    BekleyenBasvuru = BasvuruListesi.Count(x =>
             x.DurumId == 1 ||
             x.DurumId == 2 ||
             x.DurumId == 6 ||
             x.DurumId == 7),
                    ItirazSayisi = 0
                };
            }

            this.IsKomisyonBaskani = isKomisyonBaskani;
        }

        private async Task KaydetTekDosyaAsync(IFormFile dosya, Basvuru basvuru, string dosyaTuru, int? basvuruFaaliyetId = null)
        {
            var privateUploads = Path.Combine(_environment.ContentRootPath, "PrivateUploads");
            if (!Directory.Exists(privateUploads))
                Directory.CreateDirectory(privateUploads);

            var dosyaAdi = Path.GetFileName(dosya.FileName);
            var ext = Path.GetExtension(dosyaAdi).ToLowerInvariant();
            var benzersizDosyaAdi = $"{Guid.NewGuid():N}{ext}";
            var fizikselYol = Path.Combine(privateUploads, benzersizDosyaAdi);

            using (var stream = new FileStream(fizikselYol, FileMode.CreateNew))
            {
                await dosya.CopyToAsync(stream);
            }

            var yeniDosyaKaydi = new BasvuruDosya
            {
                BasvurularId = basvuru.Id,
                DosyaYolu = "private://" + benzersizDosyaAdi,
                DosyaAdi = dosyaAdi,
                DosyaTuru = dosyaTuru,
                YuklemeTarihi = DateTime.Now,
                BasvuruFaaliyetId = basvuruFaaliyetId
            };

            await _context.BasvuruDosyalari.AddAsync(yeniDosyaKaydi);
        }

        public async Task<IActionResult> OnGetDownloadFileAsync(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            if (!userId.HasValue) return Unauthorized();

            var dosya = await _context.BasvuruDosyalari
                .AsNoTracking()
                .Include(d => d.Basvuru).ThenInclude(b => b != null ? b.Kullanici : null)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (dosya?.Basvuru == null) return NotFound();

            bool isOwner = dosya.Basvuru.KullaniciId == userId.Value;
            bool isOversight = CurrentUserIsOversight();
            bool isAuthorizedCommission = false;

            if (!isOwner && !isOversight)
            {
                if (selectedRolId == 4)
                    isAuthorizedCommission = await ResolveActiveKomisyonUyeligiAsync(userId.Value, true) != null;
                else if (selectedRolId == 3)
                {
                    var uyelik = await ResolveActiveKomisyonUyeligiAsync(userId.Value, false);
                    var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                    isAuthorizedCommission = uyelik != null && currentUser?.FakultesiId == dosya.Basvuru.Kullanici?.FakultesiId;
                }
            }

            if (!isOwner && !isOversight && !isAuthorizedCommission)
                return Forbid();

            string safeFileName = Path.GetFileName(
                (dosya.DosyaYolu ?? "")
                    .Replace("private://", "", StringComparison.OrdinalIgnoreCase)
                    .Replace("/uploads/", "", StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(safeFileName)) return NotFound();

            var privateBase = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "PrivateUploads"));
            var fullPath = Path.GetFullPath(Path.Combine(privateBase, safeFileName));
            if (!fullPath.StartsWith(privateBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return Forbid();
            if (!System.IO.File.Exists(fullPath))
                return NotFound();

            var ext = Path.GetExtension(fullPath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            var gorunenAd = Path.GetFileName(string.IsNullOrWhiteSpace(dosya.DosyaAdi) ? safeFileName : dosya.DosyaAdi);
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox;";
            Response.Headers["Content-Disposition"] = $"inline; filename*=UTF-8''{Uri.EscapeDataString(gorunenAd)}";
            return PhysicalFile(fullPath, contentType);
        }

        private class FaaliyetSubmitItemDto
        {
            public string Uid { get; set; } = "";
            public string KategoriKodu { get; set; } = "";
            public string MaddeKodu { get; set; } = "";
            public string Ad { get; set; } = "";
            public string Tarih { get; set; } = "";
            public string? Detay { get; set; }
            public decimal TekKisiPuan { get; set; }
            public int KisiSayisi { get; set; } = 1;
            public int YazarSirasi { get; set; } = 1;
            public bool YoksisKaynakli { get; set; }
        }

        public async Task<IActionResult> OnPostCreateApplicationAsync(
            List<IFormFile>? yuklenenDosyalar,
            IFormFile? aydinlatmaMetni,
            IFormFile? beyanFormu,
            string? beyanPuan,
            bool beyanOnay,
            string? faaliyetlerJson)
        {
            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");
            await LoadSurecTakvimiAsync();
            if (!IsBasvuruAcik && !await HasActiveExceptionAsync(userId.Value, "BASVURU"))
            {
                HataMesaji = "⚠ Başvuru süresi dolmuştur.";
                await OnGetAsync();
                return Page();
            }
            List<FaaliyetSubmitItemDto> faaliyetler = new();
            if (!string.IsNullOrWhiteSpace(faaliyetlerJson))
            {
                if (faaliyetlerJson.Length > 500_000)
                {
                    HataMesaji = "⚠ Başvuru verisi izin verilen boyutu aşıyor.";
                    await OnGetAsync();
                    return Page();
                }

                try
                {
                    faaliyetler = JsonSerializer.Deserialize<List<FaaliyetSubmitItemDto>>(faaliyetlerJson, _jsonOptions)
                                  ?? new List<FaaliyetSubmitItemDto>();
                }
                catch
                {
                    HataMesaji = "⚠ Faaliyet listesi okunamadı. Lütfen sayfayı yenileyip tekrar deneyiniz.";
                    await OnGetAsync();
                    return Page();
                }

                if (faaliyetler.Count > 200)
                {
                    HataMesaji = "⚠ Tek başvuruda en fazla 200 faaliyet eklenebilir.";
                    await OnGetAsync();
                    return Page();
                }
            }

            if (faaliyetler.Count == 0 && (yuklenenDosyalar == null || yuklenenDosyalar.Count == 0))
            {
                HataMesaji = "⚠ Lütfen en az bir faaliyet ve kanıt dosyası ekleyiniz.";
                await OnGetAsync();
                return Page();
            }

            // Her faaliyetin kendi kanıt dosyasını doğrula
            var faaliyetDosyalari = new Dictionary<string, IFormFile>();
            foreach (var f in faaliyetler)
            {
                var file = Request.Form.Files.GetFile($"kanitDosyasi_{f.Uid}");
                if (file == null || !IsValidFile(file))
                {
                    HataMesaji = $"⚠ '{f.Ad}' faaliyeti için geçerli bir kanıt dosyası (PDF, JPG veya PNG, maks. 10MB) yüklemelisiniz.";
                    await OnGetAsync();
                    return Page();
                }
                faaliyetDosyalari[f.Uid] = file;
            }

            // Ek genel dosyalar varsa doğrula
            // Ek genel dosyalar varsa doğrula
            if (yuklenenDosyalar != null)
            {
                if (yuklenenDosyalar.Count > 30)
                {
                    HataMesaji = "⚠ Tek seferde en fazla 30 adet ek kanıt dosyası yükleyebilirsiniz.";
                    await OnGetAsync();
                    return Page();
                }
                foreach (var dosya in yuklenenDosyalar)
                {
                    if (!IsValidFile(dosya))
                    {
                        HataMesaji = "⚠ Ek kanıt dosyalarından biri geçersiz (maks. 10MB, yalnızca PDF/JPG/PNG)!";
                        await OnGetAsync();
                        return Page();
                    }
                }
            }

            // 2. AYDINLATMA METNİ KONTROLÜ (Tekli PDF)
            if (aydinlatmaMetni == null || !IsValidFile(aydinlatmaMetni) || Path.GetExtension(aydinlatmaMetni.FileName).ToLowerInvariant() != ".pdf")
            {
                HataMesaji = "⚠ Aydınlatma Metni geçersiz! Lütfen sadece 10MB'dan küçük ve PDF formatında bir dosya yükleyiniz.";
                await OnGetAsync();
                return Page();
            }

            // 3. BEYAN FORMU KONTROLÜ (Tekli PDF)
            if (beyanFormu == null || !IsValidFile(beyanFormu) || Path.GetExtension(beyanFormu.FileName).ToLowerInvariant() != ".pdf")
            {
                HataMesaji = "⚠ Başvuru Beyan Formu geçersiz! Lütfen sadece 10MB'dan küçük ve PDF formatında bir dosya yükleyiniz.";
                await OnGetAsync();
                return Page();
            }

            // 4. BEYAN ONAY KONTROLÜ
            var checkboxGelen = Request.Form["beyanOnay"].ToString();
            bool gercektenOnayli = (checkboxGelen == "true" || checkboxGelen == "on" || beyanOnay);
            if (!gercektenOnayli)
            {
                HataMesaji = "⚠ Lütfen beyan doğruluğunu onaylayan kutucuğu işaretleyiniz.";
                await OnGetAsync();
                return Page();
            }

            // Sunucu tarafında kategori tavanlı (30) ve genel tavanlı (100) puanı hesapla
            decimal beyanPuanParsed = 0m;
            if (faaliyetler.Count > 0)
            {
                var katToplam = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in faaliyetler)
                {
                    int n = Math.Max(1, f.KisiSayisi);
                    int sira = Math.Clamp(f.YazarSirasi, 1, n);
                    decimal oran = sira == 1 ? 1m : sira == 2 ? 0.75m : sira == 3 ? 0.50m : 1m / n;
                    decimal satirPuani = Math.Round(Math.Clamp(f.TekKisiPuan, 0m, 100m) * oran, 2, MidpointRounding.AwayFromZero);

                    var kat = string.IsNullOrWhiteSpace(f.KategoriKodu) ? "GENEL" : f.KategoriKodu;
                    katToplam[kat] = (katToplam.TryGetValue(kat, out var cur) ? cur : 0m) + satirPuani;
                }
                beyanPuanParsed = Math.Min(100m, katToplam.Values.Sum(v => Math.Min(30m, v)));
            }
            else if (!TryParseDecimalFlexible(beyanPuan, out beyanPuanParsed) || beyanPuanParsed < 0m || beyanPuanParsed > 100m)
            {
                HataMesaji = "⚠ Beyan puanı 0 ile 100 arasında geçerli bir sayı olmalıdır.";
                await OnGetAsync();
                return Page();
            }

            try
            {
                var guncelAktifDonem = await _context.AkademikDonemler.FirstOrDefaultAsync(d => d.AktifMi);
                var yeniDurum = await _context.BasvuruDurumTanimlari.OrderBy(d => d.Id).FirstOrDefaultAsync();

                string randomKod = RandomNumberGenerator.GetInt32(10000, 100000).ToString() + RandomNumberGenerator.GetInt32(10000, 100000).ToString();

                var yeniBasvuru = new Basvuru
                {
                    KullaniciId = userId.Value,
                    DonemId = guncelAktifDonem?.Id ?? 1,
                    DurumId = yeniDurum?.Id ?? 1,
                    BeyanEdilenPuan = beyanPuanParsed,
                    BeyanOnay = gercektenOnayli,
                    OnaylananPuan = 0,
                    BasvuruKod = randomKod,
                    OlusturulmaTarihi = DateTime.Now
                };

                _context.Basvurular.Add(yeniBasvuru);
                await _context.SaveChangesAsync();

                foreach (var f in faaliyetler)
                {
                    int n = Math.Max(1, f.KisiSayisi);
                    int sira = Math.Clamp(f.YazarSirasi, 1, n);
                    decimal oran = sira == 1 ? 1m : sira == 2 ? 0.75m : sira == 3 ? 0.50m : 1m / n;
                    decimal satirPuani = Math.Round(Math.Clamp(f.TekKisiPuan, 0m, 100m) * oran, 2, MidpointRounding.AwayFromZero);

                    int.TryParse(new string((f.Tarih ?? "").Where(char.IsDigit).Take(4).ToArray()), out int yilVal);

                    var entity = new BasvuruFaaliyet
                    {
                        BasvurularId = yeniBasvuru.Id,
                        KategoriKodu = f.KategoriKodu,
                        MaddeKodu = f.MaddeKodu,
                        FaaliyetAdi = f.Ad.Length > 500 ? f.Ad[..500] : f.Ad,
                        Detay = f.Detay != null && f.Detay.Length > 1500 ? f.Detay[..1500] : f.Detay,
                        Yil = yilVal,
                        KisiSayisi = n,
                        YazarSirasi = sira,
                        BeyanPuan = satirPuani,
                        Durum = "Beklemede",
                        YoksisKaynakli = f.YoksisKaynakli,
                        OlusturulmaTarihi = DateTime.Now
                    };

                    _context.BasvuruFaaliyetleri.Add(entity);
                    await _context.SaveChangesAsync();

                    if (faaliyetDosyalari.TryGetValue(f.Uid, out var kanitFile))
                    {
                        await KaydetTekDosyaAsync(kanitFile, yeniBasvuru, "KANIT", entity.Id);
                    }
                }

                if (yuklenenDosyalar != null)
                {
                    foreach (var dosya in yuklenenDosyalar)
                    {
                        await KaydetTekDosyaAsync(dosya, yeniBasvuru, "KANIT");
                    }
                }

                await KaydetTekDosyaAsync(aydinlatmaMetni, yeniBasvuru, "AYDINLATMA");
                await KaydetTekDosyaAsync(beyanFormu, yeniBasvuru, "BEYAN_FORMU");

                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "BASVURU_OLUSTURMA", $"Kullanıcı {beyanPuanParsed} puan ve {faaliyetler.Count} faaliyet ile yeni başvuru yaptı. Kod: {randomKod}", "Basvurular", yeniBasvuru.Id);

                await _bildirimService.BildirBasvuruOlusturulduAsync(yeniBasvuru);
                TempData["BasvuruBasarili"] = true;
                return RedirectToPage();
            }
            catch (Exception ex)
            {
                // Session'dan ismi alalım
                string fullName = HttpContext.Session.GetString("UserName") ?? "Bilinmeyen Kullanıcı";
                int? currentId = HttpContext.Session.GetInt32("UserId");

                await _logService.HataLogYazAsync(ex);
                await _context.SaveChangesAsync();
                TempData["HataMesaji"] = "Başvuru kaydedilirken beklenmeyen bir hata oluştu.";
                return RedirectToPage();
            }
        }

        public async Task<IActionResult> OnPostReviseApplicationAsync(int basvuruId, List<IFormFile> yeniDosyalar, string? yeniPuan)
        {
            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");

            var basvuru = await _context.Basvurular
                .Include(b => b.Kullanici)
                .FirstOrDefaultAsync(b => b.Id == basvuruId && b.KullaniciId == userId.Value);

            if (basvuru == null) return NotFound();

            await LoadSurecTakvimiAsync();
            bool kisiselDosyaIzni = await HasActiveExceptionAsync(userId.Value, "DOSYA_YUKLEME")
                     || await HasActiveExceptionAsync(userId.Value, "BASVURU");
            bool kisiselRevizeIzni = kisiselDosyaIzni
                                  || await HasActiveExceptionAsync(userId.Value, "BIRIM_DEGERLENDIRME")
                                  || await HasActiveExceptionAsync(userId.Value, "ATDDIK_DEGERLENDIRME");

            if (basvuru.DurumId == 5 && !IsBasvuruAcik && !IsBirimIncelemeAcik && !IsAtddikIncelemeAcik && !kisiselRevizeIzni)
            {
                TempData["HataMesaji"] = "Dosya yükleme süreniz dolmuştur. Yetkili kişiden ek süre talep ediniz.";
                return RedirectToPage();
            }
            if (basvuru.DurumId == 1 && !IsBasvuruAcik && !kisiselDosyaIzni)
            {
                TempData["HataMesaji"] = "Başvuru düzenleme süreniz dolmuştur.";
                return RedirectToPage();
            }

            var taslakMesajlar = await _context.BasvuruRevizeMesajlari
                .Where(m => m.BasvuruId == basvuruId && m.GonderenKullaniciId == userId.Value && m.TaslakMi)
                .ToListAsync();

            foreach (var tm in taslakMesajlar)
            {
                tm.TaslakMi = false;
                tm.OlusturulmaTarihi = DateTime.Now;
            }
            var taslakKisiselCevaplar = await _context.BasvuruFaaliyetDegerlendirmeleri
                .Where(d => d.BasvurularId == basvuruId && d.RevizeCevabi != null && d.RevizeCevabi.Contains("[TASLAK]"))
                .ToListAsync();
            if (taslakKisiselCevaplar.Any())
            {
                var gonderimZamani2 = $"[{DateTime.Now:dd.MM.yyyy HH:mm:ss}]";
                foreach (var k in taslakKisiselCevaplar)
                {
                    k.RevizeCevabi = k.RevizeCevabi!.Replace("[TASLAK]", gonderimZamani2);
                }
            }

            var bekleyenRevizeOylar = await _context.BasvuruFaaliyetDegerlendirmeleri
                .Where(d => d.BasvurularId == basvuruId && d.Durum == "Revize")
                .ToListAsync();
            foreach (var r in bekleyenRevizeOylar)
            {
                r.Durum = "Beklemede";
                r.OnayPuan = null;
            }
            var sonRevizeNotu = await _context.BasvuruDegerlendirmeNotlari
                .Where(n => n.BasvuruId == basvuruId && n.DurumId == 5)
                .OrderByDescending(n => n.IslemTarihi)
                .FirstOrDefaultAsync();

            bool isAtddikRevision = false;

            if (sonRevizeNotu != null)
            {
                if (sonRevizeNotu.Aciklama.Contains("(ATDDİK)"))
                    isAtddikRevision = true;
                else if (sonRevizeNotu.Aciklama.Contains("(Birim Komisyonu)"))
                    isAtddikRevision = false;
            }
            else if (!string.IsNullOrEmpty(basvuru.SonKararAciklama) && basvuru.SonKararAciklama.Contains("(ATDDİK)"))
            {
                isAtddikRevision = true;
            }

            if (isAtddikRevision)
            {
                basvuru.DurumId = 6;
                basvuru.SonKararAciklama = "(ATDDİK) Kullanıcı revize işlemini tamamladı.";

                _context.BasvuruDegerlendirmeNotlari.Add(new BasvuruDegerlendirmeNotu
                {
                    BasvuruId = basvuruId,
                    Aciklama = "DÜZELTME YAPILDI: Kullanıcı ATDDİK revize talebini karşıladı. Başvuru doğrudan ATDDİK ekranına geri gönderildi.",
                    IslemTarihi = DateTime.Now,
                    DurumId = 6
                });
            }
            else
            {
                basvuru.DurumId = 1;
                basvuru.SonKararAciklama = "Kullanıcı revize işlemini tamamladı.";

                _context.BasvuruDegerlendirmeNotlari.Add(new BasvuruDegerlendirmeNotu
                {
                    BasvuruId = basvuruId,
                    Aciklama = "DÜZELTME YAPILDI: Kullanıcı Birim Komisyonu revize talebini karşıladı. Başvuru Birim Komisyonuna geri gönderildi.",
                    IslemTarihi = DateTime.Now,
                    DurumId = 1
                });
            }

            var silinecekOylar = _context.KomisyonDegerlendirmeleri
                .Where(kd => kd.BasvuruId == basvuruId && (kd.KararId == 4 || kd.KararId == 5));
            _context.KomisyonDegerlendirmeleri.RemoveRange(silinecekOylar);

            if (!string.IsNullOrWhiteSpace(yeniPuan))
            {
                if (!TryParseDecimalFlexible(yeniPuan, out var yeniPuanParsed) || yeniPuanParsed < 0m || yeniPuanParsed > 100m)
                {
                    TempData["HataMesaji"] = "⚠ Beyan puanı 0 ile 100 arasında geçerli bir sayı olmalıdır.";
                    return RedirectToPage();
                }
                basvuru.BeyanEdilenPuan = yeniPuanParsed;
                basvuru.OnaylananPuan = 0;
            }
            // site.js'den gelen replaceFile_123 gibi dosyaları yakala
            // --- 1. ADIM: GÜVENLİK ÖN KONTROLÜ (Metodun en başında yapılması gerekir) ---
            // Form ile gelen TÜM dosyaları (yeni eklenenler ve değiştirilenler) tek tek güvenlikten geçir
            foreach (var file in Request.Form.Files)
            {
                if (!IsValidFile(file))
                {
                    TempData["HataMesaji"] = "⚠ Güvenlik uyarısı: Yüklediğiniz dosyalardan biri geçersiz formatta, çok büyük (>10MB) veya tehlikeli uzantı içeriyor!";
                    return RedirectToPage();
                }
            }

            // --- 2. ADIM: DOSYA DEĞİŞTİRME MANTIĞI (Senin verdiğin kodun güvenli hali) ---
            foreach (var file in Request.Form.Files)
            {
                if (file.Name.StartsWith("replaceFile_"))
                {
                    string idStr = file.Name.Replace("replaceFile_", "");
                    if (int.TryParse(idStr, out int oldFileId))
                    {
                        var oldFile = await _context.BasvuruDosyalari.FindAsync(oldFileId);
                        if (oldFile != null && oldFile.BasvurularId == basvuru.Id)
                        {
                            var eskiDosyaTuru = string.IsNullOrEmpty(oldFile.DosyaTuru) ? "KANIT" : oldFile.DosyaTuru;
                            // Artık dosyanın güvenli olduğundan yukarıdaki 1. adım sayesinde eminiz.
                            _context.BasvuruDosyalari.Remove(oldFile);

                            var bagliFaaliyetId = oldFile.BasvuruFaaliyetId;

                            // Yeni dosyayı faaliyete bağlı şekilde kaydet
                            await KaydetTekDosyaAsync(file, basvuru, eskiDosyaTuru, bagliFaaliyetId);

                            if (bagliFaaliyetId.HasValue)
                            {
                                var ilgiliFaaliyet = await _context.BasvuruFaaliyetleri.FindAsync(bagliFaaliyetId.Value);
                                if (ilgiliFaaliyet != null)
                                    ilgiliFaaliyet.Durum = "Beklemede";

                                var revizeOylar = await _context.BasvuruFaaliyetDegerlendirmeleri
                                    .Where(x => x.BasvuruFaaliyetId == bagliFaaliyetId.Value && x.Durum == "Revize")
                                    .ToListAsync();
                                foreach (var ro in revizeOylar)
                                {
                                    ro.Durum = "Beklemede";
                                    ro.OnayPuan = null;
                                }
                            }

                            // Kaydedilen son dosyayı bul ve ismine işaret koy
                            var newlyAdded = await _context.BasvuruDosyalari
                                .Where(d => d.BasvurularId == basvuru.Id)
                                .OrderByDescending(d => d.Id)
                                .FirstOrDefaultAsync();

                            if (newlyAdded != null)
                            {
                                newlyAdded.DosyaAdi = "[GÜNCELLENDİ] " + newlyAdded.DosyaAdi;
                            }
                        }
                    }
                }
            }

            if (yeniDosyalar != null && yeniDosyalar.Count > 0)
            {
                foreach (var dosya in yeniDosyalar)
                {
                    await KaydetTekDosyaAsync(dosya, basvuru, "KANIT");
                }
            }
            basvuru.OlusturulmaTarihi = DateTime.Now;
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "BASVURU_REVIZE", $"Kullanıcı revize talebini karşıladı. Yeni Puan: {yeniPuan}", "Basvurular", basvuruId);
            await _bildirimService.BildirRevizeTamamlandiAsync(basvuru, isAtddikRevision);
            TempData["BasariMesaji"] = isAtddikRevision
                ? "Başvurunuz güncellendi ve doğrudan ATDDİK incelemesine geri gönderildi."
                : "Başvurunuz güncellendi ve Birim Komisyonuna geri gönderildi.";

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteFileAsync(int dosyaId)
        {
            if (CurrentUserIsOversight()) return new JsonResult(new { success = false, message = "Yetkisiz." });
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return new JsonResult(new { success = false });

            var dosya = await _context.Set<BasvuruDosya>().FindAsync(dosyaId);
            if (dosya == null) return new JsonResult(new { success = false });

            var basvuru = await _context.Basvurular.FindAsync(dosya.BasvurularId);
            if (basvuru == null || basvuru.KullaniciId != userId.Value || (basvuru.DurumId != 1 && basvuru.DurumId != 5))
            {
                return new JsonResult(new { success = false, message = "Bu aşamada dosya silinemez." });
            }

            await LoadSurecTakvimiAsync();
            if (!IsBasvuruAcik && !await HasActiveExceptionAsync(userId.Value, "DOSYA_YUKLEME") && !await HasActiveExceptionAsync(userId.Value, "BASVURU"))
            {
                return new JsonResult(new { success = false, message = "Dosya düzenleme süresi dolmuştur." });
            }

            _context.Set<BasvuruDosya>().Remove(dosya);
            await _context.SaveChangesAsync();

            var silinecekAd = Path.GetFileName((dosya.DosyaYolu ?? "").Replace("private://", "", StringComparison.OrdinalIgnoreCase).Replace("/uploads/", "", StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(silinecekAd))
            {
                var privateBase = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "PrivateUploads"));
                var silinecekYol = Path.GetFullPath(Path.Combine(privateBase, silinecekAd));
                if (silinecekYol.StartsWith(privateBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(silinecekYol))
                {
                    System.IO.File.Delete(silinecekYol);
                }
            }

            await _logService.LogYazAsync(userId, "DOSYA_SILME", $"Dosya silindi: {dosya.DosyaAdi}", "BasvuruDosyalari", dosyaId);
            return new JsonResult(new { success = true });
        }

        private void ApplyAtddikNihaiKararNotu(Basvuru basvuru, int basvuruId, int finalDurumId, string? aciklama)
        {
            basvuru.SonKararTarihi = DateTime.Now;
            string finalAciklama = aciklama ?? "";
            if (string.IsNullOrWhiteSpace(finalAciklama))
            {
                if (finalDurumId == 5) finalAciklama = "ATDDİK tarafından belgeleriniz üzerinde revize talep edilmiştir.";
                else if (finalDurumId == 3) finalAciklama = "Başvurunuz ATDDİK tarafından nihai olarak onaylanmıştır.";
                else if (finalDurumId == 4) finalAciklama = "Başvurunuz ATDDİK tarafından reddedilmiştir.";
            }

            basvuru.SonKararAciklama = "(ATDDİK) " + finalAciklama;

            _context.BasvuruDegerlendirmeNotlari.Add(new BasvuruDegerlendirmeNotu
            {
                BasvuruId = basvuruId,
                Aciklama = "(ATDDİK) " + finalAciklama,
                IslemTarihi = DateTime.Now,
                DurumId = finalDurumId
            });
        }

        public async Task<IActionResult> OnPostUpdateStatusAsync(int basvuruId, int yeniDurumId, string? aciklama)
        {
            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            aciklama = aciklama?.Trim();

            await LoadSurecTakvimiAsync();

            var userId = HttpContext.Session.GetInt32("UserId");
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;

            if (!userId.HasValue) return RedirectToPage("/Login");
            if (selectedRolId != 3 && selectedRolId != 4) return Forbid();
            if (yeniDurumId != 3 && yeniDurumId != 4 && yeniDurumId != 5)
            {
                TempData["HataMesaji"] = "Geçersiz karar seçimi.";
                return RedirectToPage();
            }

            var basvuru = await _context.Basvurular
                .Include(b => b.Kullanici)
                .FirstOrDefaultAsync(b => b.Id == basvuruId);

            if (basvuru == null) return RedirectToPage();

            if (basvuru.KullaniciId == userId.Value)
            {
                TempData["HataMesaji"] = "Kendi başvurunuzu değerlendiremezsiniz.";
                return RedirectToPage();
            }

            // --- 4. ADIM: IDOR (YETKİ KONTROLÜ) GÜVENLİĞİ ---
            // Eğer kullanıcı ATDDİK değilse (yani Birim Komisyonu üyesiyse)
            if (selectedRolId != 4 && !IsOversightRole)
            {
                // Giriş yapan komisyon üyesinin bilgilerini çek
                var currentUser = await _context.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

                // Güvenlik Kontrolü: Başvuru sahibinin fakültesi ile komisyon üyesinin fakültesi aynı mı?
                if (basvuru.Kullanici.FakultesiId != currentUser?.FakultesiId)
                {
                    // Log servisine bu şüpheli hareketi kaydet
                    await _logService.LogYazAsync(userId, "GÜVENLİK_İHLALİ_DENEMESİ",
                        $"Kullanıcı ID:{userId}, yetkisi olmayan {basvuruId} nolu başvuruya müdahale etmeye çalıştı!", "Basvurular", basvuruId);

                    TempData["HataMesaji"] = "⚠ Güvenlik İhlali: Sadece kendi biriminize ait başvuruları değerlendirebilirsiniz!";
                    return RedirectToPage();
                }
            }
            // ------------------------------------------------

            if (selectedRolId == 4 && basvuru.DurumId != 6 && basvuru.DurumId != 7)
            {
                TempData["HataMesaji"] = "Bu başvuru ATDDİK değerlendirme aşamasında değil.";
                return RedirectToPage();
            }
            if (selectedRolId == 3 && basvuru.DurumId != 1 && basvuru.DurumId != 2)
            {
                TempData["HataMesaji"] = "Bu başvuru Birim Komisyonu değerlendirme aşamasında değil.";
                return RedirectToPage();
            }

            if (basvuru.DurumId == 5)
            {
                TempData["HataMesaji"] = "Bu başvuru şu an revize aşamasındadır. Aday güncel dosyalarını yükleyene kadar yeni bir karar verilemez.";
                return RedirectToPage();
            }


            if (selectedRolId == 4)
            {
                bool hasAtddikIstisna = await HasActiveExceptionAsync(basvuru.KullaniciId, "ATDDIK_DEGERLENDIRME");
                if (basvuru.DurumId == 7 && !IsItirazDegerlendirmeAcik && !hasAtddikIstisna)
                {
                    TempData["HataMesaji"] = "Şu an İtiraz Değerlendirme süreci kapalıdır.";
                    return RedirectToPage();
                }
                if (basvuru.DurumId == 6 && !IsAtddikIncelemeAcik && !hasAtddikIstisna)
                {
                    TempData["HataMesaji"] = "Şu an ATDDİK İlk İnceleme süreci kapalıdır.";
                    return RedirectToPage();
                }
                if (!IsAtddikIncelemeAcik && !IsItirazDegerlendirmeAcik && !hasAtddikIstisna)
                {
                    TempData["HataMesaji"] = "Şu an ATDDİK değerlendirme süreci içerisinde değilsiniz.";
                    return RedirectToPage();
                }
            }
            else
            {
                bool hasBirimIstisna = await HasActiveExceptionAsync(basvuru.KullaniciId, "BIRIM_DEGERLENDIRME");
                if (!IsBirimIncelemeAcik && !hasBirimIstisna)
                {
                    TempData["HataMesaji"] = "Şu an Birim Komisyonu inceleme süreci içerisinde değilsiniz.";
                    return RedirectToPage();
                }
            }

            if (selectedRolId == 4)
            {
                if (yeniDurumId == 4 && string.IsNullOrWhiteSpace(aciklama))
                {
                    TempData["HataMesaji"] = "ATDDİK red kararı için açıklama yazılması zorunludur.";
                    return RedirectToPage();
                }

                var atddikKomisyonUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: true);
                if (atddikKomisyonUye == null) return RedirectToPage();

                var mevcutAtddikOy = await _context.KomisyonDegerlendirmeleri
                    .FirstOrDefaultAsync(k => k.BasvuruId == basvuruId && k.KomisyonUyeId == atddikKomisyonUye.Id);
                if (mevcutAtddikOy != null) return RedirectToPage();

                _context.KomisyonDegerlendirmeleri.Add(new KomisyonDegerlendirme
                {
                    BasvuruId = basvuruId,
                    KomisyonUyeId = atddikKomisyonUye.Id,
                    KararId = yeniDurumId,
                    Aciklama = aciklama,
                    DegerlendirmeTarihi = DateTime.Now
                });

                basvuru.OlusturulmaTarihi = DateTime.Now;
                await _context.SaveChangesAsync();

                var atddikUyeIdleri = await _context.KomisyonUyeleri
                    .Where(ku => ku.KomisyonId == atddikKomisyonUye.KomisyonId && ku.AktifMi == true)
                    .Select(ku => ku.Id)
                    .ToListAsync();

                var atddikUyeSayisi = atddikUyeIdleri.Count;
                var verilenOy = await _context.KomisyonDegerlendirmeleri
                    .CountAsync(kd => kd.BasvuruId == basvuruId && atddikUyeIdleri.Contains(kd.KomisyonUyeId));

                if (yeniDurumId == 5)
                {
                    string currentUserName = HttpContext.Session.GetString("UserName") ?? "Bilinmeyen Üye";
                    string finalNote = $"(ATDDİK) {currentUserName}: {aciklama}";

                    basvuru.DurumId = 5;
                    basvuru.AtddikRevizeSayisi += 1;
                    ApplyAtddikNihaiKararNotu(basvuru, basvuruId, 5, finalNote);
                }
                else if (verilenOy < atddikUyeSayisi)
                {
                    basvuru.DurumId = (basvuru.DurumId == 7) ? 7 : 6;
                }
                else
                {
                    var tumOylar = await _context.KomisyonDegerlendirmeleri
                        .Where(kd => kd.BasvuruId == basvuruId && atddikUyeIdleri.Contains(kd.KomisyonUyeId))
                        .ToListAsync();
                    var onaySayisi = tumOylar.Count(o => o.KararId == 3);
                    var redSayisi = tumOylar.Count(o => o.KararId == 4);
                    var revizeSayisi = tumOylar.Count(o => o.KararId == 5);

                    if (redSayisi > 0 && redSayisi >= onaySayisi && redSayisi >= revizeSayisi)
                        basvuru.DurumId = 4;
                    else if (revizeSayisi > 0)
                    {
                        basvuru.DurumId = 5;
                        basvuru.AtddikRevizeSayisi += 1;
                    }
                    else
                        basvuru.DurumId = 3;

                    ApplyAtddikNihaiKararNotu(basvuru, basvuruId, basvuru.DurumId, aciklama);
                }

                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "KOMISYON_OYLAMA",
                    $"ATDDİK üyesi oylamasını yaptı. Karar: {yeniDurumId}, Not: {aciklama}",
                    "Basvurular", basvuruId);
                if (yeniDurumId == 5 || verilenOy >= atddikUyeSayisi)
                    await _bildirimService.BildirAtddikSonucAsync(basvuru, basvuru.DurumId);

                return RedirectToPage();
            }

            var komisyonUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: false);
            if (komisyonUye == null) return RedirectToPage();

            if (yeniDurumId == 4)
            {
                TempData["HataMesaji"] = "Birim komisyonu reddetme kararı veremez.";
                return RedirectToPage();
            }

            var mevcutKarar = await _context.KomisyonDegerlendirmeleri
                .FirstOrDefaultAsync(k => k.BasvuruId == basvuruId && k.KomisyonUyeId == komisyonUye.Id);

            if (mevcutKarar != null) return RedirectToPage();

            _context.KomisyonDegerlendirmeleri.Add(new KomisyonDegerlendirme
            {
                BasvuruId = basvuruId,
                KomisyonUyeId = komisyonUye.Id,
                KararId = yeniDurumId,
                Aciklama = aciklama,
                DegerlendirmeTarihi = DateTime.Now
            });

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "KOMISYON_OYLAMA",
                $"Birim Komisyonu üyesi oylamasını yaptı. Karar: {yeniDurumId}, Not: {aciklama}",
                "Basvurular", basvuruId);

            var birimUyeIdleri = await _context.KomisyonUyeleri
                .Where(ku => ku.KomisyonId == komisyonUye.KomisyonId && ku.AktifMi == true) // Sadece aktif üyeleri say
                .Select(ku => ku.Id)
                .ToListAsync();

            var toplamKomisyonUyeSayisi = birimUyeIdleri.Count;

            var verilmisOySayisi = await _context.KomisyonDegerlendirmeleri
                .CountAsync(kd => kd.BasvuruId == basvuruId && birimUyeIdleri.Contains(kd.KomisyonUyeId));

            if (yeniDurumId == 5)
            {
                basvuru.DurumId = 5;
                basvuru.BirimRevizeSayisi += 1;
            }
            else if (verilmisOySayisi < toplamKomisyonUyeSayisi)
            {
                basvuru.DurumId = 2;
            }
            else
            {
                var tumOylar = await _context.KomisyonDegerlendirmeleri
                    .Where(kd => kd.BasvuruId == basvuruId && birimUyeIdleri.Contains(kd.KomisyonUyeId))
                    .ToListAsync();

                var onaySayisi = tumOylar.Count(o => o.KararId == 3);
                var redSayisi = tumOylar.Count(o => o.KararId == 4);
                var revizeSayisi = tumOylar.Count(o => o.KararId == 5);

                if (redSayisi > 0 && redSayisi >= onaySayisi && redSayisi >= revizeSayisi)
                    basvuru.DurumId = 4;
                else if (revizeSayisi > 0)
                {
                    basvuru.DurumId = 5;
                    basvuru.BirimRevizeSayisi += 1;
                }
                else
                    basvuru.DurumId = 3;
            }

            

            if (!string.IsNullOrWhiteSpace(aciklama))
            {
                string currentUserName = HttpContext.Session.GetString("UserName") ?? "Bilinmeyen Üye";
                string prefix = (yeniDurumId == 5) ? "(Birim Komisyonu) " : "";
                string finalNote = $"{prefix}{currentUserName}: {aciklama}";

                if (yeniDurumId == 5) basvuru.SonKararAciklama = finalNote;
                _context.BasvuruDegerlendirmeNotlari.Add(new BasvuruDegerlendirmeNotu
                {
                    BasvuruId = basvuruId,
                    Aciklama = finalNote,
                    IslemTarihi = DateTime.Now,
                    DurumId = basvuru.DurumId
                });
            }

            basvuru.OlusturulmaTarihi = DateTime.Now;
            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "BIRIM_KARAR_UYGULANDI",
                $"Birim komisyonu kararı uygulandı. Yeni durum: {basvuru.DurumId}",
                "Basvurular", basvuruId);

            if (yeniDurumId == 5 || verilmisOySayisi >= toplamKomisyonUyeSayisi)
                await _bildirimService.BildirBirimKomisyonSonucAsync(basvuru, basvuru.DurumId);

            return RedirectToPage();
        }



        public async Task<IActionResult> OnPostFinalizeApplicationAsync(
             int basvuruId,
             IFormFile? form2,
             IFormFile? form3,
             IFormFile? form4)
        {
            await LoadSurecTakvimiAsync();

            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");

            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            if (selectedRolId == 4)
            {
                TempData["HataMesaji"] = "Bu işlemi yalnızca Birim Komisyonu üyeleri gerçekleştirebilir.";
                return RedirectToPage();
            }

            var komisyonUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: false);
            if (komisyonUye == null)
            {
                TempData["HataMesaji"] = "Bu işlemi gerçekleştirmek için yetkiniz bulunmuyor.";
                return RedirectToPage();
            }

            var basvuru = await _context.Basvurular
                .Include(b => b.Kullanici)
                .FirstOrDefaultAsync(b => b.Id == basvuruId);
            if (basvuru == null)
            {
                TempData["HataMesaji"] = "Başvuru kaydı bulunamadı.";
                return RedirectToPage();
            }

            if (!IsBirimEvrakTeslimAcik && !await HasActiveExceptionAsync(basvuru.KullaniciId, "BIRIM_DEGERLENDIRME"))
            {
                TempData["HataMesaji"] = "İşlem Başarısız: Evrak teslim süresi (Komisyona Gönderme Tarihi) dışındasınız.";
                return RedirectToPage();
            }

            if (komisyonUye.Komisyon?.FakulteId != null && basvuru.Kullanici?.FakultesiId != komisyonUye.Komisyon.FakulteId)
            {
                TempData["HataMesaji"] = "Yalnızca kendi biriminize ait başvuruların formlarını yükleyebilirsiniz.";
                return RedirectToPage();
            }

            if (basvuru.DurumId != 3)
            {
                TempData["HataMesaji"] = "Sadece 'Onay' durumundaki başvurular için karar formları yüklenebilir.";
                return RedirectToPage();
            }

            var mevcutFormSayisi = await _context.BasvuruDosyalari
                .Where(d => d.BasvurularId == basvuruId &&
                            (d.DosyaTuru == "FINAL_FORM_2" || d.DosyaTuru == "FINAL_FORM_3" || d.DosyaTuru == "FINAL_FORM_4"))
                .Select(d => d.DosyaTuru)
                .Distinct()
                .CountAsync();
            if (mevcutFormSayisi >= 3)
            {
                TempData["Mesaj"] = "Bu başvurunun formları zaten yüklenmiştir; Birim Komisyonu Başkanının onayı beklenmektedir.";
                return RedirectToPage();
            }

            if (!IsValidFile(form2) || !IsValidFile(form3) || !IsValidFile(form4) ||
                Path.GetExtension(form2!.FileName).ToLowerInvariant() != ".pdf" ||
                Path.GetExtension(form3!.FileName).ToLowerInvariant() != ".pdf" ||
                Path.GetExtension(form4!.FileName).ToLowerInvariant() != ".pdf")
            {
                TempData["HataMesaji"] = "⚠ Yüklenen resmi belgeler geçerli birer PDF olmalıdır (Maks. 10MB).";
                return RedirectToPage();
            }
            try
            {
                await KaydetTekDosyaAsync(form2, basvuru, "FINAL_FORM_2");
                await KaydetTekDosyaAsync(form3, basvuru, "FINAL_FORM_3");
                await KaydetTekDosyaAsync(form4, basvuru, "FINAL_FORM_4");

                // Başvuru henüz ATDDİK'e (6) gitmez; DurumId=3 olarak Başkan onayına bekler
                basvuru.OlusturulmaTarihi = DateTime.Now;
                await _context.SaveChangesAsync();
                await _logService.LogYazAsync(userId, "BIRIM_FORMLAR_YUKLENDI", "Islak imzalı Form 2-3-4 yüklendi ve Başkan onayına sunuldu.", "Basvurular", basvuruId);

                TempData["BasariMesaji"] = "İmzalı formlar sisteme yüklendi. Başvuru, ATDDİK'e sevk edilmek üzere Birim Komisyonu Başkanının onayına sunuldu.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FinalizeApplication sırasında hata.");
                TempData["HataMesaji"] = "Sistem hatası: Belgeler kaydedilirken bir sorun oluştu.";
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostApproveDispatchToAtddikAsync(int basvuruId)
        {
            await LoadSurecTakvimiAsync();

            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");

            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            if (selectedRolId == 4)
            {
                TempData["HataMesaji"] = "ATDDİK'e sevk işlemini yalnızca Birim Komisyonu Başkanı gerçekleştirebilir.";
                return RedirectToPage();
            }

            var komisyonUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: false);
            if (komisyonUye == null || komisyonUye.UyelikTuruId != KomisyonUyelikBaskanId)
            {
                TempData["HataMesaji"] = "ATDDİK'e sevk işlemini yalnızca Birim Komisyonu Başkanı gerçekleştirebilir.";
                return RedirectToPage();
            }

            var basvuru = await _context.Basvurular
                .Include(b => b.Kullanici)
                .FirstOrDefaultAsync(b => b.Id == basvuruId);
            if (basvuru == null)
            {
                TempData["HataMesaji"] = "Başvuru kaydı bulunamadı.";
                return RedirectToPage();
            }

            if (!IsBirimEvrakTeslimAcik && !await HasActiveExceptionAsync(basvuru.KullaniciId, "BIRIM_DEGERLENDIRME"))
            {
                TempData["HataMesaji"] = "İşlem Başarısız: Evrak teslim süresi (Komisyona Gönderme Tarihi) dışındasınız.";
                return RedirectToPage();
            }

            if (komisyonUye.Komisyon?.FakulteId != null && basvuru.Kullanici?.FakultesiId != komisyonUye.Komisyon.FakulteId)
            {
                TempData["HataMesaji"] = "Yalnızca kendi biriminize ait başvuruları ATDDİK'e sevk edebilirsiniz.";
                return RedirectToPage();
            }

            if (basvuru.DurumId != 3)
            {
                TempData["HataMesaji"] = "Bu başvuru ATDDİK'e sevk edilmeye uygun durumda değil.";
                return RedirectToPage();
            }

            var formSayisi = await _context.BasvuruDosyalari
                .Where(d => d.BasvurularId == basvuruId &&
                            (d.DosyaTuru == "FINAL_FORM_2" || d.DosyaTuru == "FINAL_FORM_3" || d.DosyaTuru == "FINAL_FORM_4"))
                .Select(d => d.DosyaTuru)
                .Distinct()
                .CountAsync();
            if (formSayisi < 3)
            {
                TempData["HataMesaji"] = "ATDDİK'e sevk etmeden önce Form 2, Form 3 ve Form 4 yüklenmiş olmalıdır.";
                return RedirectToPage();
            }

            basvuru.DurumId = 6;
            basvuru.OlusturulmaTarihi = DateTime.Now;
            await _context.SaveChangesAsync();
            await _bildirimService.BildirAtddikYeniBasvuruAsync(basvuru);
            await _logService.LogYazAsync(userId, "BASVURU_NIHAI_ONAY", "Birim Komisyonu Başkanı onayıyla başvuru ATDDİK'e sevk edildi.", "Basvurular", basvuruId);

            TempData["BasariMesaji"] = "Başvuru Başkan onayı ile ATDDİK incelemesine sevk edildi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostApproveMultipleDispatchToAtddikAsync(string? basvuruIds)
        {
            await LoadSurecTakvimiAsync();

            if (CurrentUserIsOversight()) return RedirectToPage("/Index");
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return RedirectToPage("/Login");

            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            if (selectedRolId == 4)
            {
                TempData["HataMesaji"] = "Toplu sevk işlemini yalnızca Birim Komisyonu Başkanı gerçekleştirebilir.";
                return RedirectToPage();
            }

            var komisyonUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: false);
            if (komisyonUye == null || komisyonUye.UyelikTuruId != KomisyonUyelikBaskanId)
            {
                TempData["HataMesaji"] = "Toplu sevk işlemini yalnızca Birim Komisyonu Başkanı gerçekleştirebilir.";
                return RedirectToPage();
            }

            var idList = (basvuruIds ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var id) ? id : 0)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (idList.Count == 0)
            {
                TempData["HataMesaji"] = "Lütfen toplu sevk edilecek en az bir başvuru seçiniz.";
                return RedirectToPage();
            }

            var formluIds = new HashSet<int>(
                await _context.BasvuruDosyalari.AsNoTracking()
                    .Where(d => idList.Contains(d.BasvurularId) &&
                                (d.DosyaTuru == "FINAL_FORM_2" || d.DosyaTuru == "FINAL_FORM_3" || d.DosyaTuru == "FINAL_FORM_4"))
                    .GroupBy(d => d.BasvurularId)
                    .Where(g => g.Select(x => x.DosyaTuru).Distinct().Count() >= 3)
                    .Select(g => g.Key)
                    .ToListAsync()
            );

            var query = _context.Basvurular
                .Include(b => b.Kullanici)
                .Where(b => idList.Contains(b.Id) && b.DurumId == 3 && formluIds.Contains(b.Id));

            if (komisyonUye.Komisyon?.FakulteId != null)
            {
                var fakId = komisyonUye.Komisyon.FakulteId.Value;
                query = query.Where(b => b.Kullanici != null && b.Kullanici.FakultesiId == fakId);
            }

            var basvurular = await query.ToListAsync();
            if (basvurular.Count == 0)
            {
                TempData["HataMesaji"] = "Sevk edilebilecek uygun (formları yüklenmiş) başvuru bulunamadı.";
                return RedirectToPage();
            }

            if (!IsBirimEvrakTeslimAcik)
            {
                var simdiIstisna = DateTime.Now;
                var birimIstisnaUsers = new HashSet<int>(await _context.BireyselSureIstisnalari
                    .AsNoTracking()
                    .Where(x => x.IslemTuru == "BIRIM_DEGERLENDIRME" && x.AktifMi && x.BaslangicTarihi <= simdiIstisna && x.BitisTarihi >= simdiIstisna)
                    .Select(x => x.KullaniciId)
                    .ToListAsync());

                basvurular = basvurular.Where(b => birimIstisnaUsers.Contains(b.KullaniciId)).ToList();
                if (basvurular.Count == 0)
                {
                    TempData["HataMesaji"] = "İşlem Başarısız: Evrak teslim süresi (Komisyona Gönderme Tarihi) dışındasınız.";
                    return RedirectToPage();
                }
            }

            var simdi = DateTime.Now;
            foreach (var b in basvurular)
            {
                b.DurumId = 6;
                b.OlusturulmaTarihi = simdi;
            }
            await _context.SaveChangesAsync();

            foreach (var b in basvurular)
            {
                await _bildirimService.BildirAtddikYeniBasvuruAsync(b);
                await _logService.LogYazAsync(userId, "BASVURU_TOPLU_NIHAI_ONAY", "Birim Komisyonu Başkanı onayıyla toplu olarak ATDDİK'e sevk edildi.", "Basvurular", b.Id);
            }

            TempData["BasariMesaji"] = $"{basvurular.Count} adet başvuru Başkan onayı ile toplu olarak ATDDİK incelemesine sevk edildi.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostLogout()
        {
            // 1. Kullanıcı ID'sini session'dan alıyoruz
            var userId = HttpContext.Session.GetInt32("UserId");

            // 2. Eğer kullanıcı giriş yapmışsa (ID varsa) log yazıyoruz
            if (userId.HasValue)
            {
                await _logService.LogYazAsync(userId.Value, "CIKIS", "Kullanıcı güvenli çıkış yaptı.");
            }

            // 3. Bilgileri siliyoruz ve Login'e atıyoruz
            // 3. Bilgileri siliyoruz ve Login'e atıyoruz
            HttpContext.Session.Clear();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Login");
        }

        public async Task<IActionResult> OnGetNotificationsAsync()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return Unauthorized();

            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;

            // 1. TEMEL GÜVENLİK: Sadece bu kullanıcıya (UserId) ait olan satırları getir.
            IQueryable<Bildirim> query = _context.Bildirimler.AsNoTracking()
                .Where(b => b.KullaniciId == userId.Value
                         && (b.HedefRolId == null || b.HedefRolId == selectedRolId));

            // 2. ROL BAZLI TİP FİLTRELEME: 
            // Mehmet'in veritabanında 10 bildirimi olabilir ama o an hangi roldeyse sadece o role uygun "Tip"leri görmeli.

            if (selectedRolId == 1) // STANDART KULLANICI (Öğretim Elemanı)
            {
                // Standart kullanıcı SADECE kendi başvurusunun durum güncellemelerini görür.
                // Asla "YENI_BASVURU_BIRIM" veya "ITIRAZ_GELDI" gibi komisyon bildirimlerini görmez.
                query = query.Where(b =>
                    b.Tip == "BASVURU_OLUSTURULDU" ||
                    b.Tip == "BIRIM_SONUC" ||
                    b.Tip == "ATDDIK_SONUC" ||
                    b.Tip == "ATDDIK_SEVK" ||
                    b.Tip == "REVIZE_ISTENDI"); // Kişisel süreç bildirimleri
            }
            else if (selectedRolId == 3) // BİRİM KOMİSYON ÜYESİ
            {
                // Komisyon üyesi roldeyken SADECE incelemesi gereken işleri görür.
                query = query.Where(b =>
                    b.Tip == "YENI_BASVURU_BIRIM" ||
                    b.Tip == "REVIZE_TAMAMLANDI_BIRIM");
            }
            else if (selectedRolId == 4) // ATDDİK ÜYESİ
            {
                // ATDDİK üyesi roldeyken SADECE kendine gelen üst kurul işlerini görür.
                query = query.Where(b =>
                    b.Tip == "YENI_BASVURU_ATDDIK" ||
                    b.Tip == "REVIZE_TAMAMLANDI_ATDDIK" ||
                    b.Tip == "ITIRAZ_GELDI");
            }
            else if (IsOversightRole) // ADMIN / SEKRETERYA
            {
                // Admin her şeyi görebilir veya sadece sistem mesajlarını görebilir. 
                // Mevcut yapıda kalsın veya ihtiyaç duyulursa buraya da özel tipler eklenebilir.
            }

            var notifications = await query
                .OrderByDescending(b => b.OlusturmaTarihi)
                .Take(50)
                .Select(b => new
                {
                    id = b.Id,
                    baslik = b.Baslik,
                    mesaj = b.Mesaj,
                    okunduMu = b.OkunduMu,
                    tarih = b.OlusturmaTarihi,
                    hedefView = b.HedefView,
                    basvuruId = b.BasvuruId
                })
                .ToListAsync();

            var unreadCount = await query
                .CountAsync(b => !b.OkunduMu);

            return new JsonResult(new { success = true, unreadCount, notifications });
        }
        public async Task<IActionResult> OnPostMarkNotificationReadAsync(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return Unauthorized();

            var bildirim = await _context.Bildirimler
                .FirstOrDefaultAsync(b => b.Id == id && b.KullaniciId == userId.Value);
            if (bildirim == null) return NotFound();

            bildirim.OkunduMu = true;
            await _context.SaveChangesAsync();
            return new JsonResult(new { success = true });
        }

        public async Task<IActionResult> OnPostMarkAllNotificationsReadAsync()
        {
            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return Unauthorized();

            var okunmamis = await _context.Bildirimler
                .Where(b => b.KullaniciId == userId.Value && !b.OkunduMu)
                .ToListAsync();
            foreach (var b in okunmamis) b.OkunduMu = true;
            await _context.SaveChangesAsync();
            return new JsonResult(new { success = true });
        }

        public async Task<IActionResult> OnPostSwitchRoleAsync([FromBody] SwitchRoleRequest request)
        {


            var userId = HttpContext.Session.GetInt32("UserId");
            if (!userId.HasValue) return StatusCode(StatusCodes.Status401Unauthorized);
            var userRole = await _context.Kullanici_Roller.Include(kr => kr.Rol).FirstOrDefaultAsync(kr => kr.KullaniciId == userId.Value && kr.RolId == request.RolId);
            if (userRole == null) return StatusCode(StatusCodes.Status403Forbidden);
            HttpContext.Session.SetInt32("SelectedRolId", userRole.RolId);
            HttpContext.Session.SetString("SelectedRolAdi", userRole.Rol.RolAdi);
            await HttpContext.Session.CommitAsync();
            await _logService.LogYazAsync(userId, "ROL_DEGISTIRME", $"Kullanıcı {request.RolId} nolu role geçiş yaptı.");
            return new JsonResult(new { success = true });
        }

        public async Task<IActionResult> OnPostUpdateAtddikReviewAsync(int basvuruId, string onayPuan, string? genelNot = null)
        {
            genelNot = (genelNot ?? "").Trim();
            var userId = HttpContext.Session.GetInt32("UserId");
            if (CurrentUserIsSekreterya() && !CurrentUserIsSuperUser())
                return new JsonResult(new { success = false, message = "Yetkisiz işlem." });
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId") ?? 0;
            if (!userId.HasValue || selectedRolId != 4)
                return new JsonResult(new { success = false, message = "Bu işlem yalnızca ATDDİK üyelerine açıktır." });

            var atddikUye = await ResolveActiveKomisyonUyeligiAsync(userId.Value, atddikRoluMu: true);
            if (atddikUye == null)
                return new JsonResult(new { success = false, message = "Aktif ATDDİK üyeliğiniz bulunamadı." });

            await LoadSurecTakvimiAsync();
            var basvuru = await _context.Basvurular.FindAsync(basvuruId);
            if (basvuru == null) return new JsonResult(new { success = false, message = "Başvuru bulunamadı." });

            if (basvuru.KullaniciId == userId.Value)
                return new JsonResult(new { success = false, message = "Kendi başvurunuzun puanını güncelleyemezsiniz." });

            if (basvuru.DurumId != 6 && basvuru.DurumId != 7)
                return new JsonResult(new { success = false, message = "Sadece ATDDİK incelemesindeki başvuruların puanı güncellenebilir." });

            if (!IsAtddikIncelemeAcik && !IsItirazDegerlendirmeAcik && !await HasActiveExceptionAsync(basvuru.KullaniciId, "ATDDIK_DEGERLENDIRME"))
                return new JsonResult(new { success = false, message = "ATDDİK değerlendirme takvimi dışında puan güncellenemez." });

            if (!TryParseDecimalFlexible(onayPuan, out var onayPuanParsed) || onayPuanParsed < 0m || onayPuanParsed > 100m)
                return new JsonResult(new { success = false, message = "Puan 0 ile 100 arasında olmalıdır." });

            basvuru.OnaylananPuan = onayPuanParsed;
            basvuru.OlusturulmaTarihi = DateTime.Now;

            // ✅ DÜZELTME 1: logMesaj değişkeni artık kullanılıyor
            string logMesaj = string.IsNullOrEmpty(genelNot)
                ? $"ATDDİK tarafından nihai puan {onayPuanParsed.ToString("F2", CultureInfo.InvariantCulture)} olarak güncellendi."
                : $"(ATDDİK) {genelNot} - Yeni Puan: {onayPuanParsed.ToString("F2", CultureInfo.InvariantCulture)}";

            var not = new BasvuruDegerlendirmeNotu
            {
                BasvuruId = basvuruId,
                Aciklama = logMesaj, // ✅ DÜZELTME 2: logMesaj kullanıldı
                IslemTarihi = DateTime.Now,
                DurumId = basvuru.DurumId
            };

            _context.BasvuruDegerlendirmeNotlari.Add(not);

            await _context.SaveChangesAsync();
            await _logService.LogYazAsync(userId, "ATDDIK_PUAN_REVIZE", logMesaj, "Basvurular", basvuruId); // ✅ DÜZELTME 3: logMesaj kullanıldı
            return new JsonResult(new { success = true });
        }
        public class RolDto { public int RolId { get; set; } public string RolAdi { get; set; } }
        public class SwitchRoleRequest { public int RolId { get; set; } }
        public class DashboardStatsDto
        {
            public int ToplamBasvuru { get; set; }
            public int BekleyenBasvuru { get; set; }
            public int OnaylananBasvuru { get; set; }
            public int ReddedilenBasvuru { get; set; }
            public int RevizeBasvuru { get; set; }
            public int YeniBasvuruSayisi { get; set; }

            public int ItirazSayisi { get; set; }
        }
        public class BasvuruOzetDto
        {
            public bool HasDegerlendirmeIstisnasi { get; set; }
            public int Id { get; set; }
            public string BasvuruNo { get; set; }
            public string? BasvuruSahibi { get; set; }
            public int DonemId { get; set; }
            public string Donem { get; set; }
            public string Tarih { get; set; }
            public string Durum { get; set; }
            public int DurumId { get; set; }
            public bool HasUyeKarari { get; set; }
            public string BeyanPuan { get; set; }
            public bool IsRevisedReturn { get; set; }
            public string? SonKararAciklama { get; set; }
        }
        public class DosyaDto { public int Id { get; set; } public string DosyaYolu { get; set; } public string DosyaAdi { get; set; } }
        public class SidebarMenuItem { public string Title { get; set; } public string Action { get; set; } public string DomId { get; set; } public bool IsActive { get; set; } }

        public class DonemOzetDto
        {
            public int Id { get; set; }
            public string DonemAdi { get; set; } = "";
            public int BasvuruSayisi { get; set; }
        }

        public class SekreteryaKullaniciSatirDto
        {
            public int Id { get; set; }
            public string AdSoyad { get; set; } = "";
            public string Email { get; set; } = "";
            public string Unvan { get; set; } = "";
            public string Fakulte { get; set; } = "";
            public string Bolum { get; set; } = "";
            public bool Aktif { get; set; }
            public string RollerMetni { get; set; } = "";
            public bool SekreteryaRoluVar { get; set; }
            public bool BasvuruYapmisMi { get; set; }
        }

        public class DonemMiniDto
        {
            public int Id { get; set; }
            public string Ad { get; set; } = "";
        }

        public class SekreteryaFakulteKararOzetDto
        {
            public int FakulteId { get; set; }
            public string FakulteAdi { get; set; } = "";
            public bool HasBirimKomisyon { get; set; }
            public bool HasAtddikKomisyon { get; set; }
        }

        public class KomisyonKararSatiriDto
        {
            public bool HasDegerlendirmeIstisnasi { get; set; }
            public int BasvuruId { get; set; }
            public string BasvuruNo { get; set; } = string.Empty;
            public string BasvuruSahibi { get; set; } = string.Empty;
            public string Durum { get; set; } = string.Empty;
            public int DurumId { get; set; }
            public bool FormlarYuklendiMi { get; set; }
            public string UyeKararlariHtml { get; set; } = string.Empty;
            public string BaskanKarari { get; set; } = string.Empty;
        }
        private async Task LoadKomisyonKararlariAsync()
        {
            if ((!IsKomisyonRole && !IsAtddikRole) || IsOversightRole)
            {
                KomisyonKararlari = new List<KomisyonKararSatiriDto>();
                return;
            }

            var userId = HttpContext.Session.GetInt32("UserId");
            var basvuruIds = BasvuruListesi.Select(b => b.Id).ToList();
            var allCommissions = await _context.Komisyonlar.AsNoTracking().ToListAsync();
            var bounds = BuildFakulteBolumsuzBirimTurMinMax(allCommissions);

            var kararlar = await _context.KomisyonDegerlendirmeleri
                .Include(k => k.KomisyonUye).ThenInclude(ku => ku.Komisyon)
                .Include(k => k.KomisyonUye).ThenInclude(ku => ku.Kullanici).ThenInclude(u => u.Unvan)
                .Where(k => basvuruIds.Contains(k.BasvuruId) && k.KomisyonUye.AktifMi == true)
                .ToListAsync();

            var finalFormYukluSet = new HashSet<int>(
                await _context.BasvuruDosyalari.AsNoTracking()
                    .Where(d => basvuruIds.Contains(d.BasvurularId) &&
                                (d.DosyaTuru == "FINAL_FORM_2" || d.DosyaTuru == "FINAL_FORM_3" || d.DosyaTuru == "FINAL_FORM_4"))
                    .GroupBy(d => d.BasvurularId)
                    .Where(g => g.Select(x => x.DosyaTuru).Distinct().Count() >= 3)
                    .Select(g => g.Key)
                    .ToListAsync()
            );

            var kararGruplari = kararlar.GroupBy(k => k.BasvuruId).ToDictionary(g => g.Key, g => g.ToList());

            KomisyonKararlari = BasvuruListesi.Select(b =>
            {
                kararGruplari.TryGetValue(b.Id, out var tumKararlar);
                tumKararlar ??= new List<KomisyonDegerlendirme>();

                // Bu başvuru için mevcut komisyona ait verilen oyları al
                var oKomisyonunOylari = tumKararlar.Where(k => k.KomisyonUye != null && k.KomisyonUye.KomisyonId == CurrentKomisyonId).ToList();

                // Mevcut komisyonun tüm AKTİF üyelerini (Normal Üyeler - Tür 2) getir
                var komisyonunTumNormalUyeleri = KomisyonUyeleriListesi
                    .Where(ku => ku.KomisyonId == CurrentKomisyonId && ku.UyelikTuruId == 2 && ku.AktifMi == true)
                    .ToList();

                // Mevcut komisyonun AKTİF başkanını (Tür 1) getir
                var komisyonunBaskani = KomisyonUyeleriListesi
                    .FirstOrDefault(ku => ku.KomisyonId == CurrentKomisyonId && ku.UyelikTuruId == 1 && ku.AktifMi == true);

                // Oylama istatistikleri (Durum rozeti için gerekli)
                int toplamUyeSayisi = KomisyonUyeleriListesi.Count(ku => ku.KomisyonId == CurrentKomisyonId && ku.AktifMi == true);
                int verilenOySayisi = oKomisyonunOylari.Count;
                bool oylamaTamamlandi = toplamUyeSayisi > 0 && verilenOySayisi >= toplamUyeSayisi;

                bool hasUserVoted = oKomisyonunOylari.Any(k => k.KomisyonUye?.KullaniciId == userId);

                string sonDurumMetni = "";
                int viewDurumId = b.DurumId;
                bool formlarYuklendiMi = finalFormYukluSet.Contains(b.Id);

                // --- SON DURUM ROZET MANTIĞI ---
                if (IsAtddikRole)
                {
                    if (b.DurumId == 3)
                        sonDurumMetni = "<span class='badge bg-success py-2 px-3'><i class='bi bi-check-circle-fill me-1'></i> Onaylandı (Nihai)</span>";
                    else if (b.DurumId == 4)
                        sonDurumMetni = "<span class='badge bg-danger py-2 px-3'><i class='bi bi-x-circle-fill me-1'></i> Reddedildi (Nihai)</span>";
                    else if (b.DurumId == 5)
                        sonDurumMetni = "<span class='badge bg-warning text-dark py-2 px-3'><i class='bi bi-pencil-square me-1'></i> Revize İstendi</span>";
                    else if (b.DurumId == 6 || b.DurumId == 7)
                    {
                        if (!oylamaTamamlandi)
                            sonDurumMetni = $"<span class='badge bg-secondary py-2 px-3'><i class='bi bi-people-fill me-1'></i> Oylama Sürüyor ({verilenOySayisi}/{toplamUyeSayisi})</span>";
                        else
                            sonDurumMetni = "<span class='badge bg-info text-dark py-2 px-3'>Karar Hesaplanıyor</span>";
                    }
                    else
                        sonDurumMetni = "<span class='badge bg-light text-dark py-2 px-3'>Beklemede</span>";
                }
                else
                {
                    bool isAtddikNihai = !string.IsNullOrEmpty(b.SonKararAciklama) && b.SonKararAciklama.Contains("(ATDDİK)");
                    bool isAtddikRevise = b.DurumId == 5 && isAtddikNihai;

                    if (isAtddikNihai && (b.DurumId == 3 || b.DurumId == 4))
                    {
                        sonDurumMetni = b.DurumId == 3
                            ? "<span class='text-success fw-bold'>Onaylandı (ATDDİK)</span>"
                            : "<span class='text-danger fw-bold'>Reddedildi (ATDDİK)</span>";
                        viewDurumId = 6;
                    }
                    else if (b.DurumId == 6 || b.DurumId == 7 || isAtddikRevise)
                    {
                        sonDurumMetni = "<span class='badge bg-info text-dark py-2 px-3'><i class='bi bi-send-check'></i> ATDDİK'e sevk edildi</span>";
                        viewDurumId = 6;
                    }
                    else if (!oylamaTamamlandi)
                    {
                        sonDurumMetni = $"<span class='badge bg-secondary py-2 px-3'><i class='bi bi-people-fill me-1'></i> Oylama Devam Ediyor ({verilenOySayisi}/{toplamUyeSayisi})</span>";
                        viewDurumId = 2;
                    }
                    else if (b.DurumId == 3)
                    {
                        sonDurumMetni = formlarYuklendiMi
                            ? "<span class='badge bg-primary py-2 px-3'><i class='bi bi-file-earmark-check me-1'></i> Formlar Yüklendi · Başkan Onayı Bekliyor</span>"
                            : "<span class='text-primary fw-bold'><i class='bi bi-check-all'></i> Oylama Tamamlandı</span>";
                    }
                    else if (b.DurumId == 5)
                    {
                        sonDurumMetni = "<span class='text-warning fw-bold'>Revize İstendi</span>";
                    }
                    else
                    {
                        sonDurumMetni = hasUserVoted ? "Oylamanız Tamamlandı" : "Oylama Bekleniyor";
                    }
                }

                // --- ÜYE KARARLARI LİSTESİ (İSİM: KARAR VEYA İSİM: -) ---
             
                var uyeKararlarHtmlList = komisyonunTumNormalUyeleri.Select(uye =>
                {
                    var oy = oKomisyonunOylari.FirstOrDefault(k => k.KomisyonUyeId == uye.Id);
                    string kararMetni = "-"; // Varsayılan: Oy yoksa tire
                    if (oy != null)
                    {
                        kararMetni = oy.KararId switch { 3 => "Onay", 4 => "Red", 5 => "Revize", _ => "-" };
                    }
                    return $"{WebUtility.HtmlEncode($"{uye.Kullanici.Ad} {uye.Kullanici.Soyad}".Trim())}: {kararMetni}";
                }).ToList();
                // --- BAŞKAN KARARI (İSİM: KARAR VEYA İSİM: -) ---
                string baskanMetni = "—"; // Komisyonda baskan tanımı yoksa
                if (komisyonunBaskani != null)
                {
                    var baskanOyu = oKomisyonunOylari.FirstOrDefault(k => k.KomisyonUyeId == komisyonunBaskani.Id);
                    string baskanKararMetni = "-"; // Oy yoksa tire
                    if (baskanOyu != null)
                    {
                        baskanKararMetni = baskanOyu.KararId switch { 3 => "Onay", 4 => "Red", 5 => "Revize", _ => "-" };
                    }
                    baskanMetni = $"{komisyonunBaskani.Kullanici.Ad} {komisyonunBaskani.Kullanici.Soyad}: {baskanKararMetni}";
                }

                return new KomisyonKararSatiriDto
                {
                    BasvuruId = b.Id,
                    BasvuruNo = b.BasvuruNo,
                    BasvuruSahibi = b.BasvuruSahibi ?? "-",
                    Durum = sonDurumMetni,
                    DurumId = viewDurumId,
                    FormlarYuklendiMi = formlarYuklendiMi,
                    UyeKararlariHtml = uyeKararlarHtmlList.Count == 0 ? "<span class='text-muted small'>Üye Atanmamış</span>" : string.Join("<br/>", uyeKararlarHtmlList),
                    BaskanKarari = baskanMetni,
                    HasDegerlendirmeIstisnasi = b.HasDegerlendirmeIstisnasi
                };
            }).ToList();
        }

        public async Task<IActionResult> OnPostImpersonateAsync(int targetUserId)
        {
            var selectedRolId = HttpContext.Session.GetInt32("SelectedRolId");
            if (selectedRolId != 6 || HttpContext.Session.GetInt32("OriginalUserId").HasValue) return Forbid(); // Sadece gerçek SuperUser yapabilir

            var isTargetSuperUser = await _context.Kullanici_Roller.AnyAsync(kr => kr.KullaniciId == targetUserId && kr.RolId == 6);
            if (isTargetSuperUser)
            {
                TempData["HataMesaji"] = "Başka bir Süper Kullanıcı hesabına simülasyon yapılamaz.";
                return RedirectToPage();
            }

            var user = await _context.Kullanicilar
                .Include(u => u.Unvan)
                .FirstOrDefaultAsync(u => u.Id == targetUserId && u.Aktif);

            if (user != null)
            {
                // Gerçek SuperUser ID'sini yedekle (Geri dönmek istersen diye)
                HttpContext.Session.SetInt32("OriginalUserId", HttpContext.Session.GetInt32("UserId") ?? 0);

                // Kimliğine bürün
                HttpContext.Session.SetInt32("UserId", user.Id);
                HttpContext.Session.SetString("UserName", $"{user.Ad} {user.Soyad}");
                HttpContext.Session.SetString("UserUnvan", user.Unvan?.UnvanAdi ?? "");
                HttpContext.Session.SetInt32("FakultesiId", user.FakultesiId ?? 0);
                HttpContext.Session.SetInt32("BolumId", user.BolumId ?? 0);

                // Hedef kullanıcının rollerinden birini seç
                var role = await _context.Kullanici_Roller
                    .Include(kr => kr.Rol)
                    .FirstOrDefaultAsync(kr => kr.KullaniciId == user.Id);
                if (role != null)
                {
                    HttpContext.Session.SetInt32("SelectedRolId", role.RolId);
                    HttpContext.Session.SetString("SelectedRolAdi", role.Rol?.RolAdi ?? "");
                }
                else
                {
                    HttpContext.Session.Remove("SelectedRolId");
                    HttpContext.Session.Remove("SelectedRolAdi");
                }
                await _logService.LogYazAsync(
                     HttpContext.Session.GetInt32("OriginalUserId"),
                     "KULLANICI_SIMULASYON",
                     $"Süper Kullanıcı, {user.Email} (ID:{user.Id}) hesabına geçiş yaptı.",
                     "Kullanicilar",
                     user.Id);

                await HttpContext.Session.CommitAsync();

                return RedirectToPage("/Index");
            }
            return RedirectToPage();
        }
        
        private bool IsValidFile(IFormFile? file)
        {
            if (file == null || file.Length == 0) return false;

            // 1. Dosya boyutu kontrolü (Örn: 10MB)
            long maxFileSize = 10 * 1024 * 1024;
            if (file.Length > maxFileSize) return false;

            // 2. İzin verilen uzantılar
            var allowedExtensions = new[] { ".pdf", ".jpg", ".jpeg", ".png" };
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            if (string.IsNullOrEmpty(extension) || !allowedExtensions.Contains(extension))
                return false;

            // 3. Tehlikeli Çift Uzantı Kontrolü (.pdf.exe engelleme)
            var fileName = Path.GetFileName(file.FileName).ToLowerInvariant();
            string[] dangerExtensions = { "exe", "php", "js", "asp", "aspx", "cshtml", "config", "sh", "bat", "msi" };
            var parts = fileName.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 1 && parts.Skip(1).Any(p => dangerExtensions.Contains(p)))
                return false;

            // 4. MIME Tipi Doğrulaması
            // 4. MIME Tipi ve Dosya İmzası (Magic Bytes) Doğrulaması
            var allowedMimeTypes = new[] { "application/pdf", "image/jpeg", "image/png" };
            if (!allowedMimeTypes.Contains((file.ContentType ?? "").ToLowerInvariant()))
                return false;

            byte[] header = new byte[8];
            using var stream = file.OpenReadStream();
            int read = stream.Read(header, 0, header.Length);
            if (read < 4) return false;

            return extension switch
            {
                ".pdf" => header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46, // %PDF
                ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => read == 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                                    && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                _ => false
            };
        }

        private async Task<int> GetAktifDonemFaaliyetYiliAsync()
        {
            var aktifDonem = await _context.AkademikDonemler.AsNoTracking()
                .OrderByDescending(d => d.Id)
                .FirstOrDefaultAsync(d => d.AktifMi)
                ?? await _context.AkademikDonemler.AsNoTracking()
                .OrderByDescending(d => d.Id)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrWhiteSpace(aktifDonem?.DonemAdi))
            {
                var yilMatch = Regex.Match(aktifDonem.DonemAdi, @"(?<!\d)(?:19|20)\d{2}(?!\d)");
                if (yilMatch.Success && int.TryParse(yilMatch.Value, out int donemYili))
                    return donemYili;
            }

            return DateTime.Now.Year;
        }

        private static bool FaaliyetYiliEslesiyorMu(string? tarih, int hedefYil)
        {
            if (string.IsNullOrWhiteSpace(tarih)) return false;
            var matches = Regex.Matches(tarih, @"(?<!\d)(?:19|20)\d{2}(?!\d)");
            foreach (Match m in matches)
            {
                if (int.TryParse(m.Value, out int yil) && yil == hedefYil)
                    return true;
            }
            return false;
        }

        public async Task<IActionResult> OnPostFetchYoksisDataAsync(
                    [FromForm] string? yoksisForceRefresh,
                    [FromForm] string? maddeKodu)
        {
            var sessionUserId = HttpContext.Session.GetInt32("UserId");
            if (sessionUserId == null)
                return new JsonResult(new { success = false, message = "Oturum bulunamadı. Lütfen yeniden giriş yapın." });

            try
            {
                var kullanici = await _context.Kullanicilar.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == sessionUserId.Value);

                var trimmed = $"{kullanici?.Ad} {kullanici?.Soyad}".Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    trimmed = (HttpContext.Session.GetString("UserName") ?? "").Trim();

                if (string.IsNullOrWhiteSpace(trimmed))
                    return new JsonResult(new { success = false, message = "Oturum açan kullanıcının Ad Soyad bilgisi bulunamadı." });

                var aramaKey = NormalizeYoksisAramaMetni(trimmed);
                if (aramaKey.Length < 3)
                    return new JsonResult(new { success = false, message = "Kullanıcı Ad Soyad bilgisi en az 3 karakter olmalıdır." });

                var hedefYil = await GetAktifDonemFaaliyetYiliAsync();

                var forceRefresh = string.Equals(yoksisForceRefresh, "true", StringComparison.OrdinalIgnoreCase)
                    || yoksisForceRefresh == "1";

                if (!forceRefresh)
                {
                    var cached = await _context.YoksisAktarimKayitlari.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.KullaniciId == sessionUserId.Value && x.AramaMetni == aramaKey);
                    if (cached != null && !string.IsNullOrEmpty(cached.FaaliyetlerJson))
                    {
                        var list = JsonSerializer.Deserialize<List<YoksisFaaliyetDto>>(cached.FaaliyetlerJson, _jsonOptions)
                                   ?? new List<YoksisFaaliyetDto>();

                        var filtreliOnbellek = list
                            .Where(x => FaaliyetYiliEslesiyorMu(x.Tarih, hedefYil))
                            .Where(x => string.IsNullOrWhiteSpace(maddeKodu) || string.Equals(x.MaddeKodu, maddeKodu, StringComparison.OrdinalIgnoreCase))
                            .ToList();

                        return new JsonResult(new
                        {
                            success = true,
                            fromCache = true,
                            arastirmaciAdi = cached.ArastirmaciAdi,
                            data = filtreliOnbellek
                        });
                    }
                }

                int unvanId;
                if (kullanici?.UnvanId is int uid)
                    unvanId = uid;
                else
                {
                    unvanId = await _context.Unvanlar.OrderBy(u => u.Id).Select(u => u.Id).FirstOrDefaultAsync();
                    if (unvanId == 0)
                        return new JsonResult(new { success = false, message = "Ünvan tanımı bulunamadı; lütfen profilinizde ünvan seçin." });
                }

                var sonuc = await _yoksisService.YoksisVerileriniGetirAsync(trimmed, "Giresun Üniversitesi", unvanId);

                if (!sonuc.Success)
                    return new JsonResult(new { success = false, message = sonuc.ErrorMessage });

                var json = JsonSerializer.Serialize(sonuc.Faaliyetler, _jsonOptions);
                var now = DateTime.UtcNow;
                var row = await _context.YoksisAktarimKayitlari
                    .FirstOrDefaultAsync(x => x.KullaniciId == sessionUserId.Value && x.AramaMetni == aramaKey);
                if (row == null)
                {
                    _context.YoksisAktarimKayitlari.Add(new YoksisAktarimKaydi
                    {
                        KullaniciId = sessionUserId.Value,
                        AramaMetni = aramaKey,
                        ArastirmaciAdi = sonuc.ArastirmaciAdi,
                        FaaliyetlerJson = json,
                        OlusturulmaTarihi = now,
                        GuncellenmeTarihi = now
                    });
                }
                else
                {
                    row.ArastirmaciAdi = sonuc.ArastirmaciAdi;
                    row.FaaliyetlerJson = json;
                    row.GuncellenmeTarihi = now;
                }
                await _context.SaveChangesAsync();

                var filtreliSonuc = sonuc.Faaliyetler
                    .Where(x => FaaliyetYiliEslesiyorMu(x.Tarih, hedefYil))
                    .Where(x => string.IsNullOrWhiteSpace(maddeKodu) || string.Equals(x.MaddeKodu, maddeKodu, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                return new JsonResult(new
                {
                    success = true,
                    fromCache = false,
                    arastirmaciAdi = sonuc.ArastirmaciAdi,
                    data = filtreliSonuc
                });
            }
            catch (Exception ex)
            {
                string fullName = HttpContext.Session.GetString("UserName") ?? "Bilinmeyen Kullanıcı";
                int? currentId = HttpContext.Session.GetInt32("UserId");

                await _logService.HataLogYazAsync(ex);
                await _context.SaveChangesAsync();
                return BadRequest("Detaylar yüklenirken bir hata oluştu.");
            }
        }
    }
}