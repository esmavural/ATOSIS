using System;
using System.Net;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ATOSIS.Services
{
    public sealed class EmailSendResult
    {
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }
        public string? DevCodePreview { get; init; }
    }

    public interface IEmailService
    {
        Task<EmailSendResult> SendPasswordResetCodeAsync(string toEmail, string recipientName, string code, CancellationToken cancellationToken = default);
        Task<EmailSendResult> SendPasswordResetLinkAsync(string toEmail, string recipientName, string resetUrl, CancellationToken cancellationToken = default);
    }

    public class EmailService : IEmailService
    {
        private readonly IConfiguration _config;
        private readonly IHostEnvironment _env;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration config, IHostEnvironment env, ILogger<EmailService> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
        }

        public Task<EmailSendResult> SendPasswordResetCodeAsync(string toEmail, string recipientName, string code, CancellationToken cancellationToken = default)
        {
            var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "Sayın Kullanıcı" : recipientName);
            var safeCode = WebUtility.HtmlEncode(code);

            var html = $@"
                <div style='font-family:Segoe UI,Arial,sans-serif;max-width:520px;margin:0 auto;padding:20px;border:1px solid #e2e8f0;border-radius:10px;'>
                    <h2 style='color:#1e3a8a;margin-top:0;'>ATOSİS Şifre Doğrulama Kodu</h2>
                    <p>Merhaba <strong>{safeName}</strong>,</p>
                    <p>Şifre güncelleme işlemini onaylamak için aşağıdaki 6 haneli doğrulama kodunu kullanabilirsiniz:</p>
                    <div style='font-size:28px;font-weight:700;letter-spacing:6px;text-align:center;background:#f1f5f9;color:#0f172a;padding:14px;border-radius:8px;margin:18px 0;'>
                        {safeCode}
                    </div>
                    <p style='color:#64748b;font-size:13px;'>Bu kod 10 dakika boyunca geçerlidir. İşlemi siz başlatmadıysanız bu e-postayı dikkate almayınız.</p>
                </div>";

            return SendEmailCoreAsync(toEmail, recipientName, "ATOSİS - Şifre Değiştirme Doğrulama Kodu", html, code, cancellationToken);
        }

        public Task<EmailSendResult> SendPasswordResetLinkAsync(string toEmail, string recipientName, string resetUrl, CancellationToken cancellationToken = default)
        {
            var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "Sayın Kullanıcı" : recipientName);
            var safeUrl = WebUtility.HtmlEncode(resetUrl);

            var html = $@"
                <div style='font-family:Segoe UI,Arial,sans-serif;max-width:540px;margin:0 auto;padding:24px;border:1px solid #e2e8f0;border-radius:10px;'>
                    <h2 style='color:#1e3a8a;margin-top:0;'>ATOSİS Şifre Sıfırlama</h2>
                    <p>Merhaba <strong>{safeName}</strong>,</p>
                    <p>Hesabınız için şifre sıfırlama talebi alınmıştır. Yeni şifrenizi belirlemek için aşağıdaki butona tıklayın:</p>
                    <div style='text-align:center;margin:24px 0;'>
                        <a href='{safeUrl}' style='display:inline-block;background:#1e3c72;color:#ffffff;text-decoration:none;font-weight:600;padding:12px 28px;border-radius:8px;'>
                            Şifremi Sıfırla
                        </a>
                    </div>
                    <p style='color:#64748b;font-size:12px;word-break:break-all;'>
                        Buton çalışmazsa bu bağlantıyı tarayıcınıza yapıştırın:<br/>
                        <a href='{safeUrl}'>{safeUrl}</a>
                    </p>
                    <p style='color:#64748b;font-size:13px;'>Bu bağlantı 15 dakika boyunca ve yalnızca tek kullanım için geçerlidir.</p>
                </div>";

            return SendEmailCoreAsync(toEmail, recipientName, "ATOSİS - Şifre Sıfırlama Bağlantısı", html, resetUrl, cancellationToken);
        }

        private async Task<EmailSendResult> SendEmailCoreAsync(string toEmail, string recipientName, string subject, string htmlBody, string devPreviewValue, CancellationToken cancellationToken)
        {
            var host = _config["Smtp:Host"]?.Trim();
            var portRaw = _config["Smtp:Port"];
            var port = int.TryParse(portRaw, out var parsedPort) && parsedPort > 0 ? parsedPort : 587;
            var enableSsl = !bool.TryParse(_config["Smtp:EnableSsl"], out var parsedSsl) || parsedSsl;
            var username = _config["Smtp:Username"]?.Trim();
            var password = _config["Smtp:Password"];
            var fromEmail = _config["Smtp:FromEmail"]?.Trim();
            var fromName = _config["Smtp:FromName"]?.Trim();
            if (string.IsNullOrWhiteSpace(fromName))
                fromName = "ATOSİS - Giresun Üniversitesi";

            if (string.IsNullOrWhiteSpace(host))
            {
                if (_env.IsDevelopment())
                {
                    _logger.LogInformation("[DEV EMAIL PREVIEW] Alıcı: {Email} | Değer: {Val}", toEmail, devPreviewValue);
                    return new EmailSendResult
                    {
                        Success = true,
                        DevCodePreview = devPreviewValue
                    };
                }

                return new EmailSendResult
                {
                    Success = false,
                    ErrorMessage = "E-posta sunucu (SMTP) ayarları yapılandırılmamış."
                };
            }

            if (string.IsNullOrWhiteSpace(fromEmail))
                fromEmail = username;

            if (string.IsNullOrWhiteSpace(fromEmail))
            {
                return new EmailSendResult
                {
                    Success = false,
                    ErrorMessage = "SMTP gönderici e-posta adresi (FromEmail) tanımlı değil."
                };
            }

            try
            {
                using var message = new MailMessage();
                message.From = new MailAddress(fromEmail, fromName);
                message.To.Add(new MailAddress(toEmail, string.IsNullOrWhiteSpace(recipientName) ? toEmail : recipientName));
                message.Subject = subject;
                message.IsBodyHtml = true;
                message.Body = htmlBody;

                using var client = new SmtpClient(host, port)
                {
                    EnableSsl = enableSsl,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false
                };

                if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrEmpty(password))
                {
                    client.Credentials = new NetworkCredential(username, password);
                }

                await client.SendMailAsync(message, cancellationToken);
                return new EmailSendResult { Success = true };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "E-posta gönderilirken hata oluştu. Alıcı: {Email}", toEmail);
                return new EmailSendResult
                {
                    Success = false,
                    ErrorMessage = _env.IsDevelopment()
                        ? $"E-posta gönderilemedi: {ex.Message}"
                        : "E-posta gönderilirken bir hata oluştu."
                };
            }
        }
    }
}