using System.Net;
using System.Text;

namespace Ritma.Api.Tests;

public class AuthTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public AuthTests(RitmaFactory factory) => _factory = factory;

    private static string NewEmail() => $"{Guid.NewGuid():N}@test.tr";

    [Fact]
    public async Task Register_SetsCookie_AndMeReturnsProfile()
    {
        var email = NewEmail();
        var client = _factory.NewClient();

        var register = await client.PostJsonAsync("/api/auth/register", new { email, password = "parola123", displayName = "Ayşe Yılmaz" });
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        Assert.Contains(register.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ritma.auth=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase));
        var body = await me.ReadJsonAsync();
        Assert.Equal(email, body.GetProperty("email").GetString());
        Assert.Equal("Ayşe Yılmaz", body.GetProperty("displayName").GetString());
        Assert.StartsWith("ayse-yilmaz", body.GetProperty("slug").GetString());
        Assert.True(Guid.TryParse(body.GetProperty("id").GetString(), out _));
    }

    [Fact]
    public async Task Register_Invalid_Returns400WithFieldErrors()
    {
        var response = await _factory.NewClient().PostJsonAsync("/api/auth/register", new { email = "x", password = "kisa", displayName = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("Lütfen formdaki hataları düzeltin.", body.GetProperty("title").GetString());
        Assert.Equal("Parola en az 8 karakter olmalı.", body.GetProperty("errors").GetProperty("password").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var email = NewEmail();
        await _factory.RegisterAsync(email);

        var response = await _factory.NewClient().PostJsonAsync("/api/auth/register", new { email, password = "parola123", displayName = "Başka" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu e-posta ile kayıtlı bir hesap var.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Login_CorrectPassword_SetsCookie()
    {
        var email = NewEmail();
        await _factory.RegisterAsync(email);
        var client = _factory.NewClient();

        var login = await client.PostJsonAsync("/api/auth/login", new { email, password = "parola123" });
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401WithTurkishTitle()
    {
        var email = NewEmail();
        await _factory.RegisterAsync(email);

        var response = await _factory.NewClient().PostJsonAsync("/api/auth/login", new { email, password = "yanlis999" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("E-posta veya parola hatalı.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Logout_ThenMe_Returns401()
    {
        var client = await _factory.RegisterAsync(NewEmail());

        var logout = await client.PostJsonAsync("/api/auth/logout");
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutCookie_Returns401NotRedirect()
    {
        var response = await _factory.NewClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task NonJsonBody_Returns415()
    {
        var response = await _factory.NewClient().PostAsync(
            "/api/auth/login",
            new StringContent("email=a@test.tr&password=parola123", Encoding.UTF8, "application/x-www-form-urlencoded"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal("İstek JSON olmalı.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Logout_WithoutJsonContentType_Returns415()
    {
        var client = await _factory.RegisterAsync(NewEmail());

        var response = await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }
}

public class StrictRateLimitFactory : RitmaFactory
{
    protected override int PermitPerMinute => 10;
}

public class RateLimitTests : IClassFixture<StrictRateLimitFactory>
{
    private readonly StrictRateLimitFactory _factory;

    public RateLimitTests(StrictRateLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task RateLimit_11thLogin_Returns429()
    {
        var client = _factory.NewClient();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
        {
            statuses.Add((await client.PostJsonAsync("/api/auth/login", new { email = "yok@test.tr", password = "parola123" })).StatusCode);
        }

        Assert.All(statuses.Take(10), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[10]);
        var last = await client.PostJsonAsync("/api/auth/login", new { email = "yok@test.tr", password = "parola123" });
        Assert.Equal("Çok fazla deneme yaptınız, lütfen biraz bekleyin.", (await last.ReadJsonAsync()).GetProperty("title").GetString());
    }
}
