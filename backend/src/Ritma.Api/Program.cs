using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.FileProviders;
using Ritma.Api.Auth;
using Ritma.Api.Configuration;
using Ritma.Api.Features;
using Ritma.Api.Http;
using Ritma.Core.Data;
using Ritma.Core.Services;
using Ritma.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new FrontendLinks(BaseUrl.Read(builder.Configuration, "Frontend:BaseUrl")));
builder.Services.AddRitmaInMemory();
builder.Services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
builder.Services.AddScoped<ProviderService>();
builder.Services.AddScoped<ClientService>();
builder.Services.AddScoped<AppointmentService>();
builder.Services.AddScoped<BookingService>();

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "ritma.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(7);
        o.SlidingExpiration = true;

        // API yönlendirme yapmaz; 401/403 döner.
        o.Events.OnRedirectToLogin = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status401Unauthorized, "Oturum açmanız gerekiyor.");
        o.Events.OnRedirectToAccessDenied = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status403Forbidden, "Bu işlem için yetkiniz yok.");

        // Veriler bellekte: sunucu yeniden başlayınca hesap silinir, eski çerez geçersiz sayılır.
        o.Events.OnValidatePrincipal = async ctx =>
        {
            var store = ctx.HttpContext.RequestServices.GetRequiredService<IProviderStore>();
            if (ctx.Principal is null || await store.FindByIdAsync(CurrentProvider.Id(ctx.Principal)) is null)
            {
                ctx.RejectPrincipal();
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRitmaRateLimits(builder.Configuration);
builder.Services.AddRitmaForwardedHeaders(builder.Configuration);

var app = builder.Build();

// İstek sınırı ve giriş çerezi gerçek IP ve HTTPS bilgisini kullansın diye ilk sırada çalışır.
app.UseForwardedHeaders();

// web/ klasörü (tanıtım sayfası, panel, rezervasyon sayfaları) statik olarak sunulur.
var webRoot = Path.GetFullPath(Path.Combine(
    app.Environment.ContentRootPath,
    app.Configuration["Web:RootPath"] ?? "../../../web"));
var webFiles = new PhysicalFileProvider(webRoot);

app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = webFiles });
app.UseStaticFiles(new StaticFileOptions { FileProvider = webFiles });

app.UseJsonOnlyApi();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapAuth();
api.MapSettings();
api.MapClients();
api.MapAppointments();
api.MapPublic();

// Bilinmeyen API yolları HTML değil JSON 404 döner.
api.MapFallback(() => Problems.Create(StatusCodes.Status404NotFound, Error.NotFoundTitle));

// Danışan sayfaları: /r/{slug} ve /r/iptal/{token} aynı HTML dosyalarını sunar; JS adresi okur.
// Kısıtlar önemli: eşleşen bir uç nokta varsa statik dosya sunulmaz; /r/booking.js gibi dosyalar slug sanılmamalı.
app.MapGet("/r/iptal/{token:regex(^[A-Za-z0-9_-]+$)}", () => HtmlPage(webFiles, "r/cancel.html"));
app.MapGet("/r/{slug:regex(^[a-z0-9-]+$)}", () => HtmlPage(webFiles, "r/index.html"));

if (app.Environment.IsDevelopment())
{
    await DemoSeeder.SeedAsync(app.Services);
}

app.Run();

static IResult HtmlPage(IFileProvider files, string path) =>
    Results.File(files.GetFileInfo(path).PhysicalPath!, "text/html; charset=utf-8");

public partial class Program;
