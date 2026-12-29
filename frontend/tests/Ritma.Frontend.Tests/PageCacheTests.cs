using System.Net;

namespace Ritma.Frontend.Tests;

/// <summary>
/// Yayından sonra tarayıcı eski sayfayı göstermesin: dosyalar saklanabilir ama her kullanımda sunucuya sorulur.
/// </summary>
public class PageCacheTests : IClassFixture<FrontendFactory>
{
    private readonly FrontendFactory _factory;

    public PageCacheTests(FrontendFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/")]
    [InlineData("/app/")]
    [InlineData("/app/login.html")]
    [InlineData("/r/demo-danisman")]
    [InlineData("/r/iptal/abc")]
    [InlineData("/css/theme.css")]
    [InlineData("/shared/api.js")]
    public async Task Page_IsRevalidatedOnEveryUse(string path)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/app/")]
    [InlineData("/r/demo-danisman")]
    [InlineData("/shared/api.js")]
    public async Task UnchangedPage_IsNotDownloadedAgain(string path)
    {
        var client = _factory.NewClient();
        var first = await client.GetAsync(path);
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.IfModifiedSince = first.Content.Headers.LastModified;

        var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Equal("no-cache", second.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task ApiResponse_KeepsItsOwnCacheHeader()
    {
        await using var api = await FakeApi.StartAsync(context =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().GetAsync("/api/x");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }
}
