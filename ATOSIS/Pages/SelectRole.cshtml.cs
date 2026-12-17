using ATOSIS.Data;
using ATOSIS.Extensions;
using ATOSIS.Services; // LogService için eklendi
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ATOSIS.Pages
{
    public class RoleInfo
    {
        public int RolId { get; set; }
        public string RolAdi { get; set; }
        public string Aciklama { get; set; }
    }

    public class SelectRoleModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly ILogger<SelectRoleModel> _logger;
        private readonly ILogService _logService; // Log servisi eklendi

        // Constructor'a ILogService eklendi
        public SelectRoleModel(AppDbContext context, ILogger<SelectRoleModel> logger, ILogService logService)
        {
            _context = context;
            _logger = logger;
            _logService = logService;
        }

        public int UserId { get; set; }
        public string UserEmail { get; set; }
        public List<RoleInfo> UserRoles { get; set; } = new List<RoleInfo>();
        public string ErrorMessage { get; set; }
        [BindProperty]
        public int SelectedRolId { get; set; }

        public IActionResult OnGet()
        {
            _logger.LogInformation("SelectRole OnGet çağrıldı");

            if (!TempData.ContainsKey("UserId") || !TempData.ContainsKey("UserRoles"))
            {
                _logger.LogWarning("TempData'da UserId veya UserRoles bulunamadı, Login'e yönlendiriliyor");
                return RedirectToPage("/Login");
            }
            UserId = (int)TempData["UserId"];
            TempData.Keep("UserId");

            UserEmail = (string)TempData["UserEmail"];
            TempData.Keep("UserEmail");

            var rolesFromTempData = TempData.GetObject<List<object>>("UserRoles");
            TempData.Keep("UserRoles");

            UserRoles = rolesFromTempData.Select(r => new RoleInfo
            {
                RolId = (int)((dynamic)r).RolId,
                RolAdi = (string)((dynamic)r).RolAdi,
            }).ToList();

            _logger.LogInformation("Kullanıcı {UserId} için {Count} rol bulundu", UserId, UserRoles.Count);

            if (!UserRoles.Any())
            {
                return RedirectToPage("/Login", new { ErrorMessage = "Seçilebilecek rol bulunamadı." });
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            _logger.LogInformation("=== SelectRole OnPost BAŞLADI ===");
            _logger.LogInformation("SelectedRolId: {RolId}", SelectedRolId);

            if (SelectedRolId <= 0)
            {
                TempData["Error"] = "Lütfen bir rol seçiniz.";
                _logger.LogWarning("Geçersiz SelectedRolId: {RolId}", SelectedRolId);
                return RedirectToPage();
            }

            if (!TempData.ContainsKey("UserId") || !TempData.ContainsKey("UserRoles"))
            {
                _logger.LogWarning("TempData'da veri yok, Login'e yönlendiriliyor");
                _logger.LogWarning("TempData Keys: {Keys}", string.Join(", ", TempData.Keys));
                return RedirectToPage("/Login");
            }
            int userId = (int)TempData["UserId"];
            string userEmail = (string)TempData["UserEmail"];
            var rolesFromTempData = TempData.GetObject<List<object>>("UserRoles");

            _logger.LogInformation("TempData'dan okundu - UserId: {UserId}, Email: {Email}", userId, userEmail);

            string selectedRolAdi =
                rolesFromTempData
                    .Select(r => new { RolId = (int)((dynamic)r).RolId, RolAdi = (string)((dynamic)r).RolAdi })
                    .FirstOrDefault(r => r.RolId == SelectedRolId)?.RolAdi;

            if (selectedRolAdi == null)
            {
                TempData["Error"] = "Geçersiz rol seçimi yapıldı.";
                _logger.LogWarning("RolAdi bulunamadı - SelectedRolId: {RolId}", SelectedRolId);
                return RedirectToPage();
            }

            _logger.LogInformation("Seçilen rol: {RolAdi} (ID: {RolId})", selectedRolAdi, SelectedRolId);

            var user = await _context.Kullanicilar
                .Include(u => u.Unvan)
                .Include(u => u.Fakultesi)
                .Include(u => u.Bolum)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null || !user.Aktif || !await _context.Kullanici_Roller.AnyAsync(kr => kr.KullaniciId == user.Id && kr.RolId == SelectedRolId))
            {
                TempData["Error"] = "Kullanıcı bilgisi bulunamadı, hesap pasif durumda veya rol yetkiniz yok.";
                _logger.LogError("Kullanıcı/Rol doğrulaması başarısız - UserId: {UserId}, RolId: {RolId}", userId, SelectedRolId);
                return RedirectToPage();
            }

            user.SonGiris = DateTime.Now;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Kullanıcı son giriş zamanı güncellendi: {Email}", userEmail);

            HttpContext.Session.Clear();
            _logger.LogInformation("Session temizlendi");

            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("UserName", user.Ad + " " + user.Soyad);
            HttpContext.Session.SetString("UserUnvan", user.Unvan?.UnvanAdi ?? "");
            HttpContext.Session.SetInt32("FakultesiId", user.FakultesiId ?? 0);
            HttpContext.Session.SetInt32("BolumId", user.BolumId ?? 0);
            HttpContext.Session.SetInt32("SelectedRolId", SelectedRolId);
            HttpContext.Session.SetString("SelectedRolAdi", selectedRolAdi);

            _logger.LogInformation("Session'a yazıldı");

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{user.Ad} {user.Soyad}".Trim()),
                new Claim(ClaimTypes.Email, user.Email ?? userEmail ?? ""),
                new Claim(ClaimTypes.Role, SelectedRolId.ToString()),
                new Claim("PwdStamp", (user.UpdatedAt?.Ticks ?? 0).ToString())
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(4) });

            await HttpContext.Session.CommitAsync();

            _logger.LogInformation("Session commit edildi");

            // --- GİRİŞ LOGU BURAYA EKLENDİ ---
            await _logService.LogYazAsync(user.Id, "GIRIS_BASARILI", $"Kullanıcı '{selectedRolAdi}' rolünü seçerek sisteme giriş yaptı.");
            // --------------------------------

            var testUserId = HttpContext.Session.GetInt32("UserId");
            var testRolId = HttpContext.Session.GetInt32("SelectedRolId");
            _logger.LogInformation("Session kontrol - UserId: {UserId}, SelectedRolId: {RolId}",
                testUserId?.ToString() ?? "NULL",
                testRolId?.ToString() ?? "NULL");

            TempData.Remove("UserId");
            TempData.Remove("UserEmail");
            TempData.Remove("UserRoles");

            TempData["SessionUserId"] = user.Id;
            TempData["SessionRolId"] = SelectedRolId;
            TempData["SessionRolAdi"] = selectedRolAdi;

            _logger.LogInformation("=== Index'e yönlendiriliyor ===");

            TempData["FreshLoginDashboard"] = true;
            return RedirectToPage("/Index");
        }
    }
}