using ATOSIS.Data;
using ATOSIS.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features; 
using Microsoft.EntityFrameworkCore;
using System;

var builder = WebApplication.CreateBuilder(args);


builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 52428800; 
});

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ILogService, LogService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AddPageRoute("/Portal", "");
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        new MySqlServerVersion(new Version(8, 0, 33))
    )
);

builder.Services.AddScoped<IBildirimService, BildirimService>();
builder.Services.AddScoped<IYoksisService, YoksisManager>();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".ATOSIS.Session";
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.SameSite = SameSiteMode.Lax; 
    });

builder.Services.AddAuthorization();

var app = builder.Build();


using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // Veritabanı yoksa otomatik oluştur + başlangıç verilerini yükle
    db.Database.EnsureCreated();
    DbInitializer.Seed(db, app.Configuration, app.Environment.IsDevelopment());

    // Eski bir veritabanı varsa eksik kolonları tamamlar (kısıtlı canlı kullanıcıda kapatılabilir)
    if (app.Configuration.GetValue<bool>("RunStartupMigrations", true))
    {
        ATOSIS.Data.DbMigration202602Yoksis.Apply(db);
        ATOSIS.Data.DbMigration202606Bildirim.Apply(db);
        ATOSIS.Data.DbMigration202607BireyselIstisna.Apply(db);
        ATOSIS.Data.DbMigration202608BasvuruFaaliyet.Apply(db);
        ATOSIS.Data.DbMigration202609RevizeGizlilik.Apply(db);
        DbMigration202610FaaliyetKisiselOy.Apply(db);
        DbMigration202611Demografi.Apply(db);
        DbMigration202612PortalIletisim.Apply(db);
        ATOSIS.Data.DbMigration202613YardimciFormlar.Apply(db);
        ATOSIS.Data.DbMigration202614FakulteKomisyonlari.Apply(db);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}


app.Use(async (context, next) =>
{
    
    context.Response.Headers.Add("X-XSS-Protection", "1; mode=block");

    context.Response.Headers.Add("X-Frame-Options", "DENY");
  
    context.Response.Headers.Add("X-Content-Type-Options", "nosniff");

    context.Response.Headers.Add("Referrer-Policy", "no-referrer");

    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logService = context.RequestServices.GetService<ILogService>();
        if (logService != null)
        {
            await logService.HataLogYazAsync(ex);
        }
        throw;
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();