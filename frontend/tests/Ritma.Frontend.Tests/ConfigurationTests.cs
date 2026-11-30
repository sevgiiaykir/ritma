using Microsoft.Extensions.Configuration;
using Ritma.Frontend.Configuration;

namespace Ritma.Frontend.Tests;

public class ConfigurationTests
{
    private const string Key = "Api:BaseUrl";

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
    public void App_WithoutApiBaseUrl_DoesNotStart()
    {
        using var factory = new FrontendFactory(apiBaseUrl: null);

        var error = Record.Exception(factory.StartServer);

        Assert.NotNull(error);
        Assert.Contains(Key, error.ToString());
    }

    private static IConfiguration Config(string? value) =>
        new ConfigurationBuilder().AddInMemoryCollection([new(Key, value)]).Build();
}
