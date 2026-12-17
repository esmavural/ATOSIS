using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using ATOSIS.Data;
using ATOSIS.Models;
using ATOSIS.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Pages
{
    [EnableRateLimiting("AuthStrict")]
    public class ResetPasswordModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly ITimeLimitedDataProtector _protector;
        private readonly ILogService _logService;

        public ResetPasswordModel(
            AppDbContext context,
            IDataProtectionProvider dataProtectionProvider,
            ILogService logService)
        {
            _context = context;
            _protector = dataProtectionProvider
                .CreateProtector("ATOSIS.PasswordReset.v1")
                .ToTimeLimitedDataProtector();
            _logService = logService;
        }

        [BindProperty(SupportsGet = true)]
        public string? Token { get; set; }

        [BindProperty]
        public string YeniSifre { get; set; } = string.Empty;

        [BindProperty]
        public string YeniSifreTekrar { get; set; } = string.Empty;

        public bool TokenValid { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }
        public string? UserEmailDisplay { get; set; }

        private static string ComputePasswordFingerprint(string? hash)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash ?? "")));
        }

        private async Task<Kullanici?> ValidateTokenAndGetUserAsync(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;

            try
            {
                var payload = _protector.Unprotect(token);
                var parts = payload.Split('|', 2);
                if (parts.Length != 2 || !int.TryParse(parts[0], out var userId))
                    return null;

                var user = await _context.Kullanicilar.FirstOrDefaultAsync(u => u.Id == userId && u.Aktif);
                if (user == null) return null;

                if (!string.Equals(ComputePasswordFingerprint(user.SifreHash), parts[1], StringComparison.Ordinal))
                    return null;

                return user;
            }
            catch
            {
                return null;
            }
        }

        public async Task OnGetAsync()
        {
            var user = await ValidateTokenAndGetUserAsync(Token);
            if (user == null)
            {
                TokenValid = false;
                ErrorMessage = "Bu şifre sıfırlama bağlantısı geçersiz, süresi dolmuş veya daha önce kullanılmış.";
                return;
            }

            TokenValid = true;
            UserEmailDisplay = user.Email;
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await ValidateTokenAndGetUserAsync(Token);
            if (user == null)
            {
                TokenValid = false;
                ErrorMessage = "Bu şifre sıfırlama bağlantısı geçersiz, süresi dolmuş veya daha önce kullanılmış.";
                return Page();
            }

            TokenValid = true;
            UserEmailDisplay = user.Email;

            YeniSifre ??= "";
            YeniSifreTekrar ??= "";

            if (YeniSifre.Length < 8 || YeniSifre.Length > 128 ||
                            !YeniSifre.Any(char.IsUpper) || !YeniSifre.Any(char.IsLower) || !YeniSifre.Any(char.IsDigit))
            {
                ErrorMessage = "Yeni şifreniz en az 8 karakter olmalı ve büyük harf, küçük harf ile rakam içermelidir.";
                return Page();
            }

            if (YeniSifre != YeniSifreTekrar)
            {
                ErrorMessage = "Yeni şifre ile tekrarı uyuşmuyor.";
                return Page();
            }

            user.SifreHash = BCrypt.Net.BCrypt.HashPassword(YeniSifre);
            user.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();

            await _logService.LogYazAsync(user.Id, "SIFRE_SIFIRLAMA", "Kullanıcı e-posta bağlantısı ile şifresini sıfırladı.", "Kullanicilar", user.Id);

            IsSuccess = true;
            return Page();
        }
    }
}