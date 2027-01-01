using CoreYKS.Data;
using CoreYKS.Infrastructure;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

var builder = WebApplication.CreateBuilder(args);

// ---------- Veritabanı ----------
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ---------- Identity ----------
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Şifre kuralları
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;

    // Hatalı girişte geçici kilitleme (FR-06)
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;

    // Hesapları admin açtığı için e-posta onayı yok
    options.SignIn.RequireConfirmedAccount = false;
    // E-posta isteğe bağlı (öğrencilerin e-postası olmayabilir); benzersizliği admin panelinde kontrol edilir
    options.User.RequireUniqueEmail = false;
    options.User.AllowedUserNameCharacters =
        "abcdefghijklmnopqrstuvwxyzçğıöşüABCDEFGHIJKLMNOPQRSTUVWXYZÇĞİÖŞÜ0123456789-._@+";
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();   // yönetici/öğretmen şifre sıfırlaması (GeneratePasswordResetToken) bunlara dayanır

// ---------- Çerez / oturum ayarları ----------
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // hareketsiz oturum süresi (FR-08)
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    // Geliştirmede http profilinde de giriş çalışsın; canlıda çerez yalnızca https üzerinden gider.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

// Tüm POST/PUT/DELETE isteklerinde anti-forgery doğrulaması otomatik: yeni eklenen bir action'da
// [ValidateAntiForgeryToken] unutulsa bile CSRF açığı oluşmaz.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// ---------- Üretim ayarları (hepsi isteğe bağlı; appsettings veya ortam değişkeniyle açılır) ----------
// Oturum/antiforgery anahtarlarını kalıcı klasörde tut: yoksa sunucu yeniden başlayınca herkes oturumdan düşer.
var keyDir = builder.Configuration["Guvenlik:AnahtarKlasoru"];
if (!string.IsNullOrWhiteSpace(keyDir))
{
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keyDir))
        .SetApplicationName("CoreYKS");
}

// nginx / yük dengeleyici arkasında çalışıyorsa gerçek https ve istemci adresini X-Forwarded-* başlıklarından al.
// Yalnızca uygulamaya sadece proxy üzerinden erişilebiliyorsa açın.
// "Guvenlik:GuvenilirProxyler" (IP listesi) verilirse yalnızca bu adreslerin başlıkları kabul edilir.
// Liste boşsa yalnızca aynı makinedeki (loopback) proxy güvenilir sayılır; başka makinedeki proxy için IP'sini yazın.
if (builder.Configuration.GetValue<bool>("Guvenlik:ProxyArkasinda"))
{
    var trustedProxies = builder.Configuration.GetSection("Guvenlik:GuvenilirProxyler").Get<string[]>() ?? Array.Empty<string>();
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        if (trustedProxies.Length > 0)
        {
            o.KnownNetworks.Clear();
            o.KnownProxies.Clear();
            foreach (var ip in trustedProxies)
                if (System.Net.IPAddress.TryParse(ip, out var address))
                    o.KnownProxies.Add(address);
        }
    });
}

builder.Services.AddScoped<HomeworkEntrySync>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddHostedService<CoreYKS.Infrastructure.HomeworkReminderService>();
builder.Services.AddSingleton<CoreYKS.Infrastructure.FileStore>();

var app = builder.Build();

// ---------- HTTP pipeline ----------
if (app.Configuration.GetValue<bool>("Guvenlik:ProxyArkasinda"))
    app.UseForwardedHeaders();

// Güvenlik başlıkları + Content-Security-Policy
// Guvenlik:CspModu → "ReportOnly" (varsayılan: ihlalleri yalnızca tarayıcı konsoluna yazar, hiçbir şeyi engellemez),
//                    "Enforce" (ihlalleri engeller), "Off" (CSP gönderilmez).
// Satır içi <script> blokları her istekte değişen nonce ile izinlidir; satır içi onclick/onsubmit kullanılmaz (site.js'e bakın).
var cspMode = builder.Configuration["Guvenlik:CspModu"] ?? "ReportOnly";
app.Use(async (ctx, next) =>
{
    var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
    ctx.Items["CspNonce"] = nonce;

    var headers = ctx.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

    if (!cspMode.Equals("Off", StringComparison.OrdinalIgnoreCase))
    {
        var policy = "default-src 'self'; " +
                     $"script-src 'self' 'nonce-{nonce}'; " +
                     "style-src 'self' 'unsafe-inline'; " +      // Tailwind çıktısı ve style="" öznitelikleri için
                     "img-src 'self' data:; font-src 'self'; " +
                     "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
        headers[cspMode.Equals("Enforce", StringComparison.OrdinalIgnoreCase)
            ? "Content-Security-Policy"
            : "Content-Security-Policy-Report-Only"] = policy;
    }
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();   // UseAuthorization'dan ÖNCE olmak zorunda
app.UseMiddleware<UserStatusMiddleware>();   // pasif kullanıcı + zorunlu şifre değişikliği
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

// ---------- Veritabanı şemasını otomatik güncelle (isteğe bağlı) ----------
// İlk kurulumda "Veritabani:OtomatikMigrasyon": true yapıp çalıştırın, sonra kapatın.
if (app.Configuration.GetValue<bool>("Veritabani:OtomatikMigrasyon"))
{
    using var migrateScope = app.Services.CreateScope();
    await migrateScope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}

// ---------- Başlangıç verisi (roller, sınıflar, ders, ilk admin) ----------
await DbSeeder.SeedAsync(app.Services, app.Configuration);

app.Run();