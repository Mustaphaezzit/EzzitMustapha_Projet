using DotNetEnv;
using EzzitMustapha_MVC.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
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

    // Cookie illisible par JavaScript. SameSite=Lax (et non Strict) : nécessaire au retour de Google / GitHub.
    options.Cookie.Name = "Nbehni.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (builder.Environment.IsDevelopment())
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    }
    else
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;   // en ligne : envoyé seulement en HTTPS
    }
})
.AddGoogle(options =>
{
    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.ClientId = builder.Configuration["Authentication:Google:ClientId"]!;
    options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
    options.CallbackPath = "/signin-google";
    options.CorrelationCookie.SameSite = SameSiteMode.None;
    options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
})
.AddGitHub(options =>
{
    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.ClientId = builder.Configuration["Authentication:GitHub:ClientId"]!;
    options.ClientSecret = builder.Configuration["Authentication:GitHub:ClientSecret"]!;
    options.CallbackPath = "/signin-github";
    options.Scope.Add("user:email");
    options.CorrelationCookie.SameSite = SameSiteMode.None;
    options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
});

// Clés des cookies et de l'antiforgery gardées dans App_Data/Keys (ignoré par git).
// Sans cela, chaque redémarrage déconnecte tout le monde et invalide les formulaires ouverts.
builder.Services.AddDataProtection()
    .SetApplicationName("Nbehni")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys")));

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "Nbehni.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    // SameAsRequest : avec Always, un proxy qui parle en HTTP ferait échouer chaque formulaire.
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Derrière un proxy (IIS, Nginx, ngrok...), la vraie adresse et le HTTPS arrivent dans X-Forwarded-*.
// Activé seulement si "App:BehindProxy" vaut true.
bool behindProxy = builder.Configuration.GetValue<bool>("App:BehindProxy");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

builder.Services.AddScoped<EzzitMustapha_MVC.Services.EmailService>();
builder.Services.AddSingleton<EzzitMustapha_MVC.Services.DocumentStorage>();
builder.Services.AddSingleton<EzzitMustapha_MVC.Services.ProfileImageStorage>();   // photos de profil et de couverture (App_Data/Profiles)
builder.Services.AddScoped<EzzitMustapha_MVC.Services.DataRetentionService>();   // durées de conservation
builder.Services.AddScoped<EzzitMustapha_MVC.Services.AccountDataService>();     // export, suppression d'un compte (profil, corbeille)

// Scan public : compteurs anti-abus en mémoire + hachage des IP (sel : "Scan:IpHashSalt" dans appsettings.json, ou Scan__IpHashSalt dans .env)
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<EzzitMustapha_MVC.Services.ScanProtectionService>();

// Notifications d'alerte (cloche + e-mail pour les urgences). Lien des e-mails : App:BaseUrl (obligatoire hors développement)
builder.Services.AddScoped<EzzitMustapha_MVC.Services.AlertNotificationService>();

// Temps réel de la cloche (SignalR, inclus dans ASP.NET Core)
builder.Services.AddSignalR();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.NotificationPushService>();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.ConversationService>();
builder.Services.AddScoped<EzzitMustapha_MVC.Services.StaffNotificationService>();   // notifications de l'équipe

// Reformulation des alertes par l'IA (OpenRouter:ApiKey et OpenRouter:Model dans appsettings.json).
// Délai court : au-delà, l'alerte part avec le texte nettoyé (elle n'est jamais bloquée par l'IA).
builder.Services.AddHttpClient(EzzitMustapha_MVC.Services.AlertRewriteService.HttpClientName,
    client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddScoped<EzzitMustapha_MVC.Services.AlertRewriteService>();

var app = builder.Build();

if (behindProxy)
{
    app.UseForwardedHeaders();   // en premier : la suite voit la vraie adresse et le vrai schéma
}

// En-têtes de sécurité sur toutes les réponses
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";   // le jeton d'un QR (/s/...) ne part pas vers un autre site
    headers["X-Frame-Options"] = "SAMEORIGIN";                        // l'admin affiche le PDF d'une carte grise dans une iframe
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
    // Seulement les CDN du projet. 'unsafe-inline' reste nécessaire : scripts en ligne dans les vues et Tailwind CDN.
    headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.tailwindcss.com https://unpkg.com https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com data:; " +
        "img-src 'self' data: blob:; " +
        "media-src 'self' blob:; " +
        "connect-src 'self' https://unpkg.com https://cdn.jsdelivr.net; " +
        "frame-src 'self' blob:; " +
        "frame-ancestors 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'";
    return next();
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Réponse d'erreur sans contenu (NotFound(), URL inconnue...) → page d'erreur en français
app.UseStatusCodePagesWithReExecute("/erreur/{0}");

app.UseHttpsRedirection();

// Vidéos : servies par le middleware classique, qui gère correctement les requêtes de plage (Range).
// MapStaticAssets renvoyait le fichier entier à chaque plage demandée : le lecteur se figeait en cours de lecture.
app.UseStaticFiles(new StaticFileOptions
{
    RequestPath = "/videos",
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(
        Path.Combine(app.Environment.WebRootPath, "videos"))
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<EzzitMustapha_MVC.Hubs.NotificationHub>("/hubs/notifications");
app.MapHub<EzzitMustapha_MVC.Hubs.ChatHub>("/hubs/chat");   // page publique du scanner (sans compte)

app.Run();