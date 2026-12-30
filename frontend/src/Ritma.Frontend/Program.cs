using Ritma.Frontend.Configuration;
using Ritma.Frontend.Proxy;
using Ritma.Frontend.Security;

var builder = WebApplication.CreateBuilder(args);

// Adres eksik ya da geçersizse uygulama başlamaz.
builder.Services.AddSingleton(new ApiProxyOptions(
    BaseUrl.Read(builder.Configuration, "Api:BaseUrl"),
    HeaderTimeout: TimeSpan.FromSeconds(30)));
builder.Services.AddSingleton(_ => ApiProxy.CreateClient());
builder.Services.AddSingleton<ApiProxy>();

var app = builder.Build();

app.UseRitmaSecurityHeaders(app.Environment.IsProduction());

// Bütün sayfalar, CSS ve JS dosyaları wwwroot/ klasöründen sunulur.
app.UseDefaultFiles();
// "no-cache": tarayıcı dosyayı saklar ama her kullanımda değişti mi diye sorar; yayından sonra eski sayfa kalmaz.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = file => RevalidateOnEveryUse(file.Context) });

// Tarayıcı yalnızca bu sunucuya bağlanır; API isteklerini Ritma.Api'ye proxy iletir.
app.Map("/api/{**rest}", (HttpContext context, ApiProxy proxy) => proxy.ForwardAsync(context));

// Danışan sayfaları: /r/{slug} ve /r/iptal/{token} aynı HTML dosyalarını sunar; JS adresi okur.
// Kısıtlar önemli: eşleşen bir uç nokta varsa statik dosya sunulmaz; /r/booking.js gibi dosyalar slug sanılmamalı.
app.MapGet("/r/iptal/{token:regex(^[A-Za-z0-9_-]+$)}", (HttpContext context) => HtmlPage(context, "r/cancel.html"));
app.MapGet("/r/{slug:regex(^[a-z0-9-]+$)}", (HttpContext context) => HtmlPage(context, "r/index.html"));

app.Run();

static void RevalidateOnEveryUse(HttpContext context) => context.Response.Headers.CacheControl = "no-cache";

IResult HtmlPage(HttpContext context, string path)
{
    RevalidateOnEveryUse(context);
    return Results.File(app.Environment.WebRootFileProvider.GetFileInfo(path).PhysicalPath!, "text/html; charset=utf-8");
}

public partial class Program;
