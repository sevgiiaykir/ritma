using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

// web/ klasörü (tanıtım sayfası, panel, rezervasyon sayfaları) statik olarak sunulur.
var webRoot = Path.GetFullPath(Path.Combine(
    app.Environment.ContentRootPath,
    app.Configuration["Web:RootPath"] ?? "../../../web"));
var webFiles = new PhysicalFileProvider(webRoot);

app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = webFiles });
app.UseStaticFiles(new StaticFileOptions { FileProvider = webFiles });

app.Run();

public partial class Program;
