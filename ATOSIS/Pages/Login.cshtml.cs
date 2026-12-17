using ATOSIS.Data;
using ATOSIS.Extensions;
using ATOSIS.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;

namespace ATOSIS.Pages
{
    [EnableRateLimiting("AuthStrict")]
    public class LoginModel : PageModel
    {
        private const string SessionFailedCountKey = "LoginFailedCount";
        private const string SessionCaptchaKey = "LoginCaptchaCode";

        private readonly AppDbContext _context;
        private readonly ILogService _logService;
        private readonly ILogger<LoginModel> _logger;

        public LoginModel(AppDbContext context, ILogger<LoginModel> logger, ILogService logService)
        {
            _context = context;
            _logger = logger;
            _logService = logService;
        }

        [BindProperty]
        [Required(ErrorMessage = "Kullanıcı adı gereklidir")]
        public string Email { get; set; }

        [BindProperty]
        [Required(ErrorMessage = "Şifre gereklidir")]
        public string Password { get; set; }

        [BindProperty]
        public string? CaptchaInput { get; set; }

        public bool ShowCaptcha { get; set; }

        public string ErrorMessage { get; set; }

        public IActionResult OnGet()
        {
            if (User.Identity.IsAuthenticated)
            {
                Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
                Response.Headers["Pragma"] = "no-cache";
                Response.Headers["Expires"] = "0";

                return RedirectToPage("/Index");
            }

            int failedCount = HttpContext.Session.GetInt32(SessionFailedCountKey) ?? 0;
            ShowCaptcha = failedCount >= 1;

            return Page();
        }

        public async Task<IActionResult> OnGetCaptchaAsync()
        {
            string code = GenerateAndStoreCaptchaCode();
            await HttpContext.Session.CommitAsync();

            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";

            string svg = BuildCaptchaSvg(code);
            return Content(svg, "image/svg+xml", Encoding.UTF8);
        }

        private string GenerateAndStoreCaptchaCode(int length = 5)
        {
            const string upperChars = "ABDEFGHJMNQRTUY";
            const string lowerChars = "abdefghmnqrt";
            const string digitChars = "23456789";
            const string allChars = upperChars + lowerChars + digitChars;

            var chars = new char[length];
            chars[0] = upperChars[RandomNumberGenerator.GetInt32(upperChars.Length)];
            chars[1] = lowerChars[RandomNumberGenerator.GetInt32(lowerChars.Length)];
            chars[2] = digitChars[RandomNumberGenerator.GetInt32(digitChars.Length)];

            for (int i = 3; i < length; i++)
            {
                chars[i] = allChars[RandomNumberGenerator.GetInt32(allChars.Length)];
            }

            // Karakter sıralamasını karıştır
            for (int i = chars.Length - 1; i > 0; i--)
            {
                int j = RandomNumberGenerator.GetInt32(i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }

            string code = new string(chars);
            HttpContext.Session.SetString(SessionCaptchaKey, code);
            return code;
        }

        private static string BuildCaptchaSvg(string code)
        {
            string[] colors = { "#1a365d", "#274c82", "#1e293b", "#0f4c81", "#334155" };
            var sb = new StringBuilder();
            sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='170' height='44' viewBox='0 0 170 44'>");
            sb.Append("<rect width='170' height='44' rx='8' fill='#f8fafc'/>");

            for (int i = 0; i < 4; i++)
            {
                int x1 = RandomNumberGenerator.GetInt32(0, 40);
                int y1 = RandomNumberGenerator.GetInt32(4, 40);
                int x2 = RandomNumberGenerator.GetInt32(120, 170);
                int y2 = RandomNumberGenerator.GetInt32(4, 40);
                sb.Append($"<line x1='{x1}' y1='{y1}' x2='{x2}' y2='{y2}' stroke='#cbd5e1' stroke-width='1.3'/>");
            }

            for (int i = 0; i < 14; i++)
            {
                int cx = RandomNumberGenerator.GetInt32(6, 164);
                int cy = RandomNumberGenerator.GetInt32(6, 38);
                sb.Append($"<circle cx='{cx}' cy='{cy}' r='1.3' fill='#94a3b8' opacity='0.55'/>");
            }

            for (int i = 0; i < code.Length; i++)
            {
                int x = 22 + (i * 28) + RandomNumberGenerator.GetInt32(-2, 3);
                int y = RandomNumberGenerator.GetInt32(27, 33);
                int angle = RandomNumberGenerator.GetInt32(-14, 15);
                string color = colors[RandomNumberGenerator.GetInt32(colors.Length)];
                sb.Append($"<text x='{x}' y='{y}' fill='{color}' font-family='Arial, sans-serif' font-size='22' font-weight='700' transform='rotate({angle} {x} {y})'>{code[i]}</text>");
            }

            sb.Append("</svg>");
            return sb.ToString();
        }

        private async Task<IActionResult> FinalizeLogin(int userId, string fullEmail, int selectedRolId = 0, string selectedRolAdi = "")
        {
            var user = await _context.Kullanicilar
                .Include(u => u.Unvan)
                .Include(u => u.Fakultesi)
                .Include(u => u.Bolum)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
            {
                ErrorMessage = "Kullanıcı bilgileri bulunamadı.";
                return Page();
            }

            user.SonGiris = DateTime.Now;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Kullanıcı giriş yaptı: {Email}. Rol: {Rol}", fullEmail, selectedRolAdi == "" ? "Tek Rol" : selectedRolAdi);

            HttpContext.Session.Clear();
            HttpContext.Session.SetInt32("UserId", user.Id);
            HttpContext.Session.SetString("UserName", user.Ad + " " + user.Soyad);
            HttpContext.Session.SetString("UserUnvan", user.Unvan?.UnvanAdi ?? "");
            HttpContext.Session.SetInt32("FakultesiId", user.FakultesiId ?? 0);
            HttpContext.Session.SetInt32("BolumId", user.BolumId ?? 0);

            if (selectedRolId > 0)
            {
                HttpContext.Session.SetInt32("SelectedRolId", selectedRolId);
                HttpContext.Session.SetString("SelectedRolAdi", selectedRolAdi);
            }

            // GİRİŞ LOGU (Çıkış logu gibi detaylı rol bilgisi içerir)
            string logMesaj = string.IsNullOrEmpty(selectedRolAdi)
                ? "Kullanıcı sisteme giriş yaptı."
                : $"Kullanıcı '{selectedRolAdi}' rolü ile sisteme giriş yaptı.";

            await _logService.LogYazAsync(user.Id, "GIRIS_BASARILI", logMesaj);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{user.Ad} {user.Soyad}".Trim()),
                new Claim(ClaimTypes.Email, fullEmail),
                new Claim(ClaimTypes.Role, selectedRolId > 0 ? selectedRolId.ToString() : "0"),
                new Claim("PwdStamp", (user.UpdatedAt?.Ticks ?? 0).ToString())
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = false, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(4) });

            await HttpContext.Session.CommitAsync();

            TempData["FreshLoginDashboard"] = true;

            Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";

            string redirectUrl = Url.Page("/Index");

            return Content($@"
                <!DOCTYPE html>
                <html lang='tr'>
                    <head>
                        <meta charset='utf-8'>
                        <meta http-equiv='refresh' content='0;url={redirectUrl}'>
                        <style>
                            body {{ margin:0; font-family:'Plus Jakarta Sans',-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif; background:#f4f7fb; display:flex; align-items:center; justify-content:center; min-height:100vh; }}
                            .box {{ background:#fff; border:1px solid #e5eaf2; border-radius:16px; padding:32px 38px; text-align:center; box-shadow:0 20px 50px rgba(15,23,42,.12); max-width:340px; width:90%; }}
                            .icon {{ width:64px; height:64px; background:transparent; color:#1a365d; border:none; display:inline-flex; align-items:center; justify-content:center; margin-bottom:10px; }}
                            .icon svg {{ animation: spinHourglass 1.6s ease-in-out infinite; }}
                            @keyframes spinHourglass {{ 0% {{ transform: rotate(0deg); }} 45% {{ transform: rotate(180deg); }} 55% {{ transform: rotate(180deg); }} 100% {{ transform: rotate(360deg); }} }}
                            h4 {{ margin:0 0 6px 0; color:#1a365d; font-size:16px; font-weight:700; }}
                            p {{ margin:0; color:#64748b; font-size:13px; }}
                        </style>
                    </head>
                    <body>
                        <div class='box'>
                            <div class='icon'>
                                <svg width='28' height='28' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>
                                    <path d='M5 22h14'/><path d='M5 2h14'/>
                                    <path d='M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22'/>
                                    <path d='M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2'/>
                                </svg>
                            </div>
                            <h4>Giriş yapılıyor, lütfen bekleyiniz...</h4>
                            <p>Oturumunuz yönlendiriliyor.</p>
                        </div>
                        <script type='text/javascript'>
                            window.history.replaceState(null, '', '{redirectUrl}');
                            window.location.replace('{redirectUrl}'); 
                        </script>
                    </body>
                </html>", "text/html", Encoding.UTF8);
        }

        public async Task<IActionResult> OnPostAsync()
        {
            _logger.LogInformation("=== Login OnPost BAŞLADI ===");

            int failedCount = HttpContext.Session.GetInt32(SessionFailedCountKey) ?? 0;
            ShowCaptcha = failedCount >= 1;

            if (ShowCaptcha)
            {
                string expectedCode = HttpContext.Session.GetString(SessionCaptchaKey) ?? "";
                string userCode = (CaptchaInput ?? "").Trim();

                if (string.IsNullOrEmpty(expectedCode) || !string.Equals(userCode, expectedCode, StringComparison.Ordinal))
                {
                    GenerateAndStoreCaptchaCode();
                    await HttpContext.Session.CommitAsync();
                    ErrorMessage = "Güvenlik kodu hatalı. Lütfen büyük ve küçük harflere dikkat ederek tekrar deneyiniz.";
                    return Page();
                }
            }

            if (!ModelState.IsValid)
                return Page();

            try
            {
                string input = Email.Trim();
                string fullEmail = input;

                if (!input.Contains("@"))
                {
                    fullEmail = input + "@giresun.edu.tr";
                }

                var user = await _context.Kullanicilar
                    .FirstOrDefaultAsync(u => u.Email == fullEmail && u.Aktif);

                bool sifreDogru = false;
                if (user != null && !string.IsNullOrEmpty(user.SifreHash))
                {
                    if (user.SifreHash.StartsWith("$2"))
                    {
                        sifreDogru = BCrypt.Net.BCrypt.Verify(Password, user.SifreHash);
                    }
                }

                if (user == null || !sifreDogru)
                {
                    failedCount++;
                    HttpContext.Session.SetInt32(SessionFailedCountKey, failedCount);
                    ShowCaptcha = true;
                    GenerateAndStoreCaptchaCode();
                    await HttpContext.Session.CommitAsync();

                    // HATALI GİRİŞ DENEMESİ LOGU
                    await _logService.LogYazAsync(null, "GIRIS_HATALI", $"Hatalı giriş denemesi: {fullEmail}");

                    ErrorMessage = "Kullanıcı adı veya şifre hatalı. Lütfen güvenlik kodunu da giriniz.";
                    return Page();
                }

                HttpContext.Session.Remove(SessionFailedCountKey);
                HttpContext.Session.Remove(SessionCaptchaKey);

                _logger.LogInformation("Kullanıcı bulundu: {Email} (ID: {UserId})", fullEmail, user.Id);

                var userRoles = await _context.Kullanici_Roller
                    .Where(kr => kr.KullaniciId == user.Id)
                    .Include(kr => kr.Rol)
                    .Select(kr => new { kr.RolId, RolAdi = kr.Rol.RolAdi })
                    .ToListAsync();

                if (userRoles.Count == 0)
                {
                    ErrorMessage = "Kullanıcınız için atanmış aktif bir rol bulunmamaktadır.";
                    return Page();
                }

                if (userRoles.Count == 1)
                {
                    return await FinalizeLogin(user.Id, fullEmail, userRoles[0].RolId, userRoles[0].RolAdi);
                }
                else
                {
                    TempData["UserId"] = user.Id;
                    TempData["UserEmail"] = fullEmail;

                    var rolesData = userRoles.Select(r => new { r.RolId, r.RolAdi }).ToList();
                    TempData.SetObject("UserRoles", rolesData);

                    return RedirectToPage("/SelectRole");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Giriş sırasında hata oluştu.");
                ErrorMessage = "Giriş yaparken bir hata oluştu. Lütfen tekrar deneyiniz.";
                return Page();
            }
        }
    }
}