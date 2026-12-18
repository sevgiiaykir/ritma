using Ritma.Frontend.Security;

namespace Ritma.Frontend.Tests;

/// <summary>Sayfalar, statik dosyalar ve proxy yanıtları tarayıcı güvenlik başlıklarını taşır.</summary>
public class SecurityHeadersTests : IClassFixture<FrontendFactory>
{
    private readonly FrontendFactory _factory;

    public SecurityHeadersTests(FrontendFactory factory) => _factory = factory;

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : null;

    [Theory]
    [InlineData("/")]
    [InlineData("/app/")]
    [InlineData("/r/demo-danisman")]
    [InlineData("/r/iptal/abc")]
    [InlineData("/css/theme.css")]
    [InlineData("/shared/api.js")]
    [InlineData("/olmayan-dosya")]
    [InlineData("/api/public/providers/x")] // API'ye ulaşılamaz: proxy'nin kendi 502 yanıtı
    public async Task Response_HasSecurityHeaders(string path)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("SAMEORIGIN", Header(response, "X-Frame-Options"));
        Assert.Equal("same-origin", Header(response, "Referrer-Policy"));
        Assert.Null(Header(response, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task Production_AddsHsts()
    {
        using var factory = new FrontendFactory(FrontendFactory.UnreachableApi, environment: "Production");

        var response = await factory.NewClient().GetAsync("/");

        Assert.Equal(SecurityHeaders.HstsValue, Header(response, "Strict-Transport-Security"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
    }
}
