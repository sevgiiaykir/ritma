using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Ritma.Api.Configuration;

namespace Ritma.Api.Tests;

public class ConfigurationTests
{
    private const string Key = "Frontend:BaseUrl";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("localhost:5028")]
    [InlineData("ftp://api.test")]
    [InlineData("http://user:pass@api.test")]
    [InlineData("http://api.test/path")]
    [InlineData("http://api.test?x=1")]
    [InlineData("http://api.test/#x")]
    public void BaseUrl_Invalid_Throws(string? value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => BaseUrl.Read(Config(value), Key));

        Assert.Contains(Key, error.Message);
    }

    [Theory]
    [InlineData("http://localhost:5028")]
    [InlineData("https://api.test/")]
    public void BaseUrl_Valid_ReturnsOrigin(string value)
    {
        var url = BaseUrl.Read(Config(value), Key);

        Assert.Equal(value.TrimEnd('/'), url.GetLeftPart(UriPartial.Authority));
    }

    [Fact]
    public void App_WithoutFrontendBaseUrl_DoesNotStart()
    {
        using var factory = new NoFrontendBaseUrlFactory();

        var error = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(error);
        Assert.Contains(Key, error.ToString());
    }

    // .NET 10.0.5'i 10.0.0.5, 010.0.0.5'i 8.0.0.5 olarak okur; yazım hatası başka bir sunucuya güvendirmemeli.
    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "proxy.local")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "10.0.5")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "010.0.0.5")]
    [InlineData("ForwardedHeaders:KnownProxies", "10.0.0.5")] // liste değil, tek değer
    public void InvalidKnownProxy_DoesNotStart(string key, string value)
    {
        using var factory = new SettingFactory(key, value);

        var error = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(error);
        Assert.Contains("ForwardedHeaders:KnownProxies", error.ToString());
    }

    private static IConfiguration Config(string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection([new(Key, value)]).Build();

    private sealed class NoFrontendBaseUrlFactory : RitmaFactory
    {
        protected override string? FrontendBaseUrl => null;
    }

    private sealed class SettingFactory(string key, string value) : RitmaFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting(key, value);
        }
    }
}
