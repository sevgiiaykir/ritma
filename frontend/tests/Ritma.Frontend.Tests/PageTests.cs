using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ritma.Frontend.Tests;

public class PageTests : IClassFixture<FrontendFactory>
{
    private readonly FrontendFactory _factory;

    public PageTests(FrontendFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/", "<h1 class=\"hero__title\">Ritma</h1>")]
    [InlineData("/", "<a class=\"button hero__login\" href=\"/app/login.html\">Giriş yap</a>")]
    [InlineData("/", "<a class=\"button hero__cta\" href=\"/app/register.html\">Hesap oluştur</a>")]
    [InlineData("/app/", "data-page=\"panel\"")]
    [InlineData("/app/login.html", "/app/auth.js")]
    [InlineData("/app/register.html", "/app/auth.js")]
    [InlineData("/app/login.html", "id=\"google-sign-in\"")]
    [InlineData("/app/register.html", "id=\"google-sign-in\"")]
    [InlineData("/app/google.html", "data-page=\"google\"")]
    [InlineData("/r/ayse-yilmaz", "data-page=\"booking\"")]
    [InlineData("/r/iptal/abc_123-X", "data-page=\"cancel\"")]
    public async Task Page_IsServed(string path, string marker)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(marker, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/r/booking.js", "text/javascript")]
    [InlineData("/r/cancel.js", "text/javascript")]
    [InlineData("/r/page-error.js", "text/javascript")]
    [InlineData("/css/app.css", "text/css")]
    [InlineData("/css/booking.css", "text/css")]
    [InlineData("/css/landing.css", "text/css")]
    [InlineData("/css/theme.css", "text/css")]
    [InlineData("/css/ui.css", "text/css")]
    public async Task Asset_IsServed(string path, string mediaType)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/yok")]
    [InlineData("/r/Buyuk_Harf")]
    [InlineData("/Program.cs")]
    [InlineData("/appsettings.json")]
    [InlineData("/signup-form.js")]
    public async Task UnknownPath_Returns404(string path)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Landing_HasNoEarlyAccessForm()
    {
        var html = await _factory.NewClient().GetStringAsync("/");

        Assert.DoesNotContain("<form", html);
        Assert.DoesNotContain("erken-erisim", html);
        Assert.DoesNotContain("signup-form.js", html);
    }

    [Fact]
    public void Html_HasNoInlineCss()
    {
        var inlineCss = new Regex(@"<style\b|\sstyle\s*=", RegexOptions.IgnoreCase);

        Assert.All(HtmlFiles(), file => Assert.DoesNotMatch(inlineCss, File.ReadAllText(file)));
    }

    [Fact]
    public void Html_LocalStylesheetsExist()
    {
        Assert.All(HtmlFiles(), file =>
        {
            var local = LocalStylesheets(File.ReadAllText(file)).ToList();

            Assert.NotEmpty(local);
            Assert.All(local, href => Assert.True(File.Exists(Resolve(file, href)), $"{file}: {href} bulunamadı."));
        });
    }

    private string WebRoot => _factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;

    private string[] HtmlFiles()
    {
        var files = Directory.Exists(WebRoot)
            ? Directory.GetFiles(WebRoot, "*.html", SearchOption.AllDirectories)
            : [];
        Assert.NotEmpty(files);
        return files;
    }

    private string Resolve(string htmlFile, string href) => href.StartsWith('/')
        ? Path.Combine(WebRoot, href.TrimStart('/'))
        : Path.Combine(Path.GetDirectoryName(htmlFile)!, href);

    private static IEnumerable<string> LocalStylesheets(string html) =>
        Regex.Matches(html, "<link\\b[^>]*>", RegexOptions.IgnoreCase)
            .Select(m => m.Value)
            .Where(tag => tag.Contains("rel=\"stylesheet\"", StringComparison.OrdinalIgnoreCase))
            .Select(tag => Regex.Match(tag, "href=\"([^\"]+)\"", RegexOptions.IgnoreCase).Groups[1].Value)
            .Where(href => !href.StartsWith("http", StringComparison.OrdinalIgnoreCase));
}
