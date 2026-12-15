using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using ATOSIS.Data;
using ATOSIS.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ATOSIS.Pages
{
    public class ForgotPasswordModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ITimeLimitedDataProtector _protector;
        private readonly ILogService _logService;

        public ForgotPasswordModel(
            AppDbContext context,
            IEmailService emailService,
            IDataProtectionProvider dataProtectionProvider,
            ILogService logService)
        {
            _context = context;
            _emailService = emailService;
            _protector = dataProtectionProvider
                .CreateProtector("ATOSIS.PasswordReset.v1")
                .ToTimeLimitedDataProtector();
            _logService = logService;
        }

        [BindProperty]
        public string Email { get; set; } = string.Empty;

        public string? ErrorMessage { get; set; }
        public bool IsSuccess { get; set; }
        public string? DevPreviewUrl { get; set; }

        public void OnGet()
        {
            IsSuccess = false;
        }

        private static string ComputePasswordFingerprint(string? hash)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash ?? "")));
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var normalizedEmail = (Email ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(normalizedEmail) || !normalizedEmail.Contains('@'))
            {
                ErrorMessage = "Lütfen geçerli bir e-posta adresi girin.";
                return Page();
            }

            var user = await _context.Kullanicilar
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail && u.Aktif);

            if (user != null)
            {
                var payload = $"{user.Id}|{ComputePasswordFingerprint(user.SifreHash)}";
                var token = _protector.Protect(payload, TimeSpan.FromMinutes(15));
                var resetUrl = $"{Request.Scheme}://{Request.Host}/ResetPassword?token={Uri.EscapeDataString(token)}";
                var adSoyad = $"{user.Ad} {user.Soyad}".Trim();

                var result = await _emailService.SendPasswordResetLinkAsync(user.Email, adSoyad, resetUrl, HttpContext.RequestAborted);
                if (!result.Success)
                {
                    ErrorMessage = result.ErrorMessage ?? "Þifre sýfýrlama e-postasý gönderilemedi.";
                    return Page();
                }

                DevPreviewUrl = result.DevCodePreview;
                await _logService.LogYazAsync(user.Id, "SIFRE_SIFIRLAMA_TALEBI", "Kullanýcý þifre sýfýrlama baðlantýsý talep etti.", "Kullanicilar", user.Id);
            }

            IsSuccess = true;
            return Page();
        }
    }
}