using DotNetEnv;
using EzzitMustapha_MVC.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

Env.Load();
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

string? connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<MyDbContext>(o =>
    o.UseSqlServer(connectionString)
);

builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/Auth/Index";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
})
.AddGoogle(options =>
{
    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
    options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
    options.CallbackPath = "/signin-google";
})
.AddGitHub(options =>
{
    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.ClientId = builder.Configuration["Authentication:GitHub:ClientId"]!;
    options.ClientSecret = builder.Configuration["Authentication:GitHub:ClientSecret"]!;
    options.CallbackPath = "/signin-github";
    options.Scope.Add("user:email");
});

builder.Services.AddScoped<EzzitMustapha_MVC.Services.EmailService>();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.OtpService>();
builder.Services.AddSingleton<EzzitMustapha_MVC.Services.DocumentStorage>();

// Scan public : compteurs anti-abus en mémoire + hachage des IP (sel dans .env : Scan__IpHashSalt)
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<EzzitMustapha_MVC.Services.ScanProtectionService>();

// Notifications d'alerte (cloche + e-mail pour les urgences). Lien des e-mails : App:BaseUrl (obligatoire hors développement)
builder.Services.AddScoped<EzzitMustapha_MVC.Services.AlertNotificationService>();

// Temps réel de la cloche (SignalR, inclus dans ASP.NET Core)
builder.Services.AddSignalR();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.NotificationPushService>();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.ConversationService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<EzzitMustapha_MVC.Hubs.NotificationHub>("/hubs/notifications");

app.Run();