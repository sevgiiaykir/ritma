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
app.UseStaticFiles();

// Tarayıcı yalnızca bu sunucuya bağlanır; API isteklerini Ritma.Api'ye proxy iletir.
app.Map("/api/{**rest}", (HttpContext context, ApiProxy proxy) => proxy.ForwardAsync(context));

// Danışan sayfaları: /r/{slug} ve /r/iptal/{token} aynı HTML dosyalarını sunar; JS adresi okur.
// Kısıtlar önemli: eşleşen bir uç nokta varsa statik dosya sunulmaz; /r/booking.js gibi dosyalar slug sanılmamalı.
app.MapGet("/r/iptal/{token:regex(^[A-Za-z0-9_-]+$)}", () => HtmlPage("r/cancel.html"));
app.MapGet("/r/{slug:regex(^[a-z0-9-]+$)}", () => HtmlPage("r/index.html"));

app.Run();

IResult HtmlPage(string path) =>
    Results.File(app.Environment.WebRootFileProvider.GetFileInfo(path).PhysicalPath!, "text/html; charset=utf-8");

public partial class Program;
