var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// Bütün sayfalar, CSS ve JS dosyaları wwwroot/ klasöründen sunulur.
app.UseDefaultFiles();
app.UseStaticFiles();

// Danışan sayfaları: /r/{slug} ve /r/iptal/{token} aynı HTML dosyalarını sunar; JS adresi okur.
// Kısıtlar önemli: eşleşen bir uç nokta varsa statik dosya sunulmaz; /r/booking.js gibi dosyalar slug sanılmamalı.
app.MapGet("/r/iptal/{token:regex(^[A-Za-z0-9_-]+$)}", () => HtmlPage("r/cancel.html"));
app.MapGet("/r/{slug:regex(^[a-z0-9-]+$)}", () => HtmlPage("r/index.html"));

app.Run();

IResult HtmlPage(string path) =>
    Results.File(app.Environment.WebRootFileProvider.GetFileInfo(path).PhysicalPath!, "text/html; charset=utf-8");

public partial class Program;
