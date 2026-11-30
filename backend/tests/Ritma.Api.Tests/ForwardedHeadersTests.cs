using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ritma.Api.Tests;

/// <summary>İstek sınırı dakikada 1'dir. Testler sınırı paylaşmasın diye her test kendi factory'sini oluşturur.</summary>
public class ForwardedHeadersTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("10.0.0.5")]
    [InlineData("::ffff:10.0.0.5")]
    public async Task TrustedProxy_UsesForwardedIpForRateLimit(string proxyIp)
    {
        using var factory = new ProxyFactory(proxyIp);

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, "203.0.113.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(factory, "203.0.113.1"));
    }

    [Fact]
    public async Task TrustedProxy_SupportsIpv6Clients()
    {
        using var factory = new ProxyFactory("127.0.0.1");

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, "2001:db8::1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, "2001:db8::2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(factory, "2001:db8::1"));
    }

    [Fact]
    public async Task UntrustedSource_CannotSpoofIp()
    {
        using var factory = new ProxyFactory("10.0.0.6");

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, "203.0.113.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(factory, "203.0.113.2"));
    }

    [Theory]
    [InlineData("198.51.100.9")]
    [InlineData("10.0.0.5")] // son adres de güvenilen proxy; ForwardLimit olmazsa önceki adrese geçilir
    public async Task OnlyLastProxyHop_IsUsed(string lastHop)
    {
        using var factory = new ProxyFactory("127.0.0.1");

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(factory, $"203.0.113.1, {lastHop}"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(factory, $"203.0.113.2, {lastHop}"));
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.6", false)]
    public async Task HttpsProto_SetsSecureCookieOnlyWhenTrusted(string sourceIp, bool secure)
    {
        using var factory = new ProxyFactory(sourceIp);

        using var response = await PostAsync(
            factory,
            "/api/auth/register",
            new { email = "a@test.tr", password = "parola123", displayName = "Ayşe Yılmaz" },
            "203.0.113.1",
            "https");

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ritma.auth="));
        Assert.Equal(secure, cookie.Contains("; secure", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<HttpStatusCode> LoginAsync(ProxyFactory factory, string forwardedFor)
    {
        using var response = await PostAsync(
            factory, "/api/auth/login", new { email = "yok@test.tr", password = "parola123" }, forwardedFor);
        return response.StatusCode;
    }

    private static Task<HttpResponseMessage> PostAsync(
        ProxyFactory factory, string path, object body, string forwardedFor, string? proto = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body, options: TestClient.Json),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        if (proto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", proto);
        }

        return factory.NewClient().SendAsync(request);
    }

    /// <summary>İstekler verilen IP'den geliyormuş gibi görünür; ayarda yalnızca 10.0.0.5'e güvenilir.</summary>
    private sealed class ProxyFactory(string sourceIp) : RitmaFactory
    {
        protected override int PermitPerMinute => 1;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("ForwardedHeaders:KnownProxies:0", "10.0.0.5");
            builder.ConfigureServices(services =>
                services.AddSingleton<IStartupFilter>(new SourceIpFilter(IPAddress.Parse(sourceIp))));
        }
    }

    private sealed class SourceIpFilter(IPAddress sourceIp) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = sourceIp;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
