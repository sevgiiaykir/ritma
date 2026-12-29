using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Ritma.Api.Assistant;
using Ritma.Api.Auth;
using Ritma.Api.Configuration;
using Ritma.Api.Features;
using Ritma.Api.Http;
using Ritma.Core.Data;
using Ritma.Core.Services;
using Ritma.Infrastructure;
using Ritma.Infrastructure.Postgres;

// Demo verisini sıfırlama yalnızca komut satırından açıkça istenir: --reset-demo-data (testler --Demo:ResetData=true).
// Ortam değişkeni ya da gizli değer dosyası bunu tetikleyemez. Değersiz bayrak ayar olarak okunamadığı için çıkarılır.
const string ResetDemoFlag = "--reset-demo-data";
var resetDemo = args.Contains(ResetDemoFlag);
args = args.Where(a => a != ResetDemoFlag).ToArray();
resetDemo |= new ConfigurationBuilder().AddCommandLine(args).Build().GetValue<bool>("Demo:ResetData");

var builder = WebApplication.CreateBuilder(args);

// Gizli değerler (ör. ConnectionStrings__Ritma) Development'ta .env dosyasından gelir. Ortam değişkeni ya da
// başka bir yoldan (ör. komut satırı, testler) zaten verilmiş bir ayar önceliklidir; boş değer de "verilmiş" sayılır.
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddInMemoryCollection(
        DotEnvFile.Load(builder.Environment.ContentRootPath, Environment.GetEnvironmentVariable)
            .Where(pair => builder.Configuration[pair.Key] is null)
            .Select(pair => KeyValuePair.Create(pair.Key, (string?)pair.Value)));
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new FrontendLinks(BaseUrl.Read(builder.Configuration, "Frontend:BaseUrl")));
// Google ile giriş isteğe bağlıdır: ayarlar yoksa kapalı kalır, yalnızca biri verilmişse uygulama başlamaz.
var google = GoogleOptions.Read(builder.Configuration);
if (google is not null)
{
    builder.Services.AddSingleton(google);
    builder.Services.AddSingleton(_ => GoogleHttp.Create());
    builder.Services.AddSingleton<GoogleClient>();
    builder.Services.AddSingleton<GoogleCookies>();
}

// Yazarak randevu ekleme isteğe bağlıdır: anahtar yoksa kapalıdır, izin listesi boşsa uygulama başlamaz.
var gemini = GeminiOptions.Read(builder.Configuration);
if (gemini is not null)
{
    builder.Services.AddSingleton(gemini);
    builder.Services.AddSingleton(_ => GeminiHttp.Create());
    builder.Services.AddSingleton<IAppointmentTextParser, GeminiParser>();
    builder.Services.AddSingleton<DailyLimit>();
    builder.Services.AddScoped<AppointmentDraftService>();
}

if (builder.Configuration.GetConnectionString("Ritma") is { } connectionString && !string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddRitmaPostgres(connectionString);
}
else
{
    builder.Services.AddRitmaInMemory();
}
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
        // Yayında çerez her zaman Secure olur; HTTPS Azure'un yük dengeleyicisinde sonlandığı için
        // isteğin şemasına güvenilmez. Development ve testler HTTP üzerinden çalıştığı için isteğe göre kalır.
        o.Cookie.SecurePolicy = builder.Environment.IsProduction()
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromDays(7);
        o.SlidingExpiration = true;

        // API yönlendirme yapmaz; 401/403 döner.
        o.Events.OnRedirectToLogin = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status401Unauthorized, "Oturum açmanız gerekiyor.");
        o.Events.OnRedirectToAccessDenied = ctx => Problems.WriteAsync(ctx.HttpContext, StatusCodes.Status403Forbidden, "Bu işlem için yetkiniz yok.");

        // Hesap artık yoksa (bellek modunda sunucu yeniden başladıysa ya da hesap silindiyse) eski çerez geçersiz sayılır.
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

// Oturum doğrulaması da veritabanına baktığı için kimlik doğrulamadan önce çalışır.
app.UseMiddleware<DatabaseErrorMiddleware>();

app.UseJsonOnlyApi();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapAuth();
api.MapGoogleAuth(enabled: google is not null);
api.MapSettings();
api.MapClients();
api.MapAppointments();
api.MapAppointmentDraft(enabled: gemini is not null);
api.MapPublic();

// Bilinmeyen API yolları HTML değil JSON 404 döner.
api.MapFallback(() => Problems.Create(StatusCodes.Status404NotFound, Error.NotFoundTitle));

// Sıfırlama yalnızca Development'ta ve veritabanı modunda yapılır; aksi hâlde API hiçbir şey yapmadan başlamaz.
if (resetDemo && (!app.Environment.IsDevelopment() || app.Services.GetService<PostgresMarker>() is null))
{
    throw new InvalidOperationException("Demo verisi yalnızca Development ortamında ve veritabanı bağlantısıyla sıfırlanabilir.");
}

await DatabaseStartup.RunAsync(app.Services, app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Ritma.Database"));

if (app.Environment.IsDevelopment())
{
    if (resetDemo)
    {
        await DemoSeeder.ResetAsync(app.Services, app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Ritma.Demo"));
    }
    else
    {
        await DemoSeeder.SeedAsync(app.Services);
    }
}

app.Run();

public partial class Program;
