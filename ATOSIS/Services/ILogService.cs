using ATOSIS.Data;
using ATOSIS.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace ATOSIS.Services
{
    public interface ILogService
    {
        Task LogYazAsync(int? kullaniciId, string islem, string detay, string? tablo = null, int? kayitId = null);
        Task HataLogYazAsync(Exception ex, string? ekBilgi = null);
    }

    public class LogService : ILogService
    {
        private readonly AppDbContext _context;
        private readonly IHttpContextAccessor _httpAccessor;
        private readonly IServiceScopeFactory _scopeFactory;

        public LogService(AppDbContext context, IHttpContextAccessor httpAccessor, IServiceScopeFactory scopeFactory)
        {
            _context = context;
            _httpAccessor = httpAccessor;
            _scopeFactory = scopeFactory;
        }

        public async Task LogYazAsync(int? kullaniciId, string islem, string detay, string? tablo = null, int? kayitId = null)
        {
            var log = new SistemLog
            {
                KullaniciId = kullaniciId,
                Islem = islem,
                Detay = detay,
                TabloAdi = tablo,
                KayitId = kayitId,
                Tarih = DateTime.Now,
                IpAdresi = _httpAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString()
            };

            _context.SistemLoglari.Add(log);
            await _context.SaveChangesAsync();
        }

        public async Task HataLogYazAsync(Exception ex, string? ekBilgi = null)
        {
            try
            {
                var ctx = _httpAccessor.HttpContext;
                var userId = ctx?.Session.GetInt32("UserId");
                var userName = ctx?.Session.GetString("UserName") ?? "Anonim";
                var rolAdi = ctx?.Session.GetString("SelectedRolAdi") ?? "Rol Yok";
                var method = ctx?.Request?.Method ?? "-";
                var url = ctx != null ? (ctx.Request.Path + ctx.Request.QueryString.Value) : "-";
                var ip = ctx?.Connection.RemoteIpAddress?.ToString();

                var innerMsg = ex.InnerException != null ? $" | İç Hata: {ex.InnerException.Message}" : "";
                var bilgiNotu = !string.IsNullOrWhiteSpace(ekBilgi) ? $" ({ekBilgi})" : "";

                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                db.SystemLogs.Add(new SystemLog
                {
                    Level = "Error",
                    Message = $"[{userName} | {rolAdi}] [{method} {url}]{bilgiNotu} - Hata: {ex.Message}{innerMsg}",
                    StackTrace = ex.ToString(),
                    Timestamp = DateTime.Now,
                    UserId = userId?.ToString(),
                    IpAddress = ip
                });

                await db.SaveChangesAsync();
            }
            catch
            {
                // Loglama sırasında oluşabilecek ikincil hata ana akışı bozmasın
            }
        }
    }
}