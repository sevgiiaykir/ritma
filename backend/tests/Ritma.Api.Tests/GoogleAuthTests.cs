using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Ritma.Core.Data;

namespace Ritma.Api.Tests;

/// <summary>Google ile giriş. Her test kendi sunucusunu kurar: sahte Google, saat ve loglar paylaşılmaz.</summary>
public sealed class GoogleAuthTests : IDisposable
{
    private const string FailedTitle = "Google ile giriş tamamlanamadı, lütfen tekrar deneyin.";
    private const string Email = "ayse@test.tr";

    private readonly GoogleFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static Task<HttpResponseMessage> CallbackAsync(HttpClient client, string? state, string? code = "kod-123") =>
        client.PostJsonAsync("/api/auth/google/callback", new { code, state });

    private static async Task AssertFailedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(FailedTitle, (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    private static async Task<string?> MyIdAsync(HttpClient client)
    {
        var me = await client.GetAsync("/api/auth/me");
        return me.IsSuccessStatusCode ? (await me.ReadJsonAsync()).GetProperty("id").GetString() : null;
    }

    [Fact]
    public async Task Disabled_ReportsFalse_AndStartIs404()
    {
        using var factory = new RitmaFactory();
        var client = factory.NewClient();

        var status = await (await client.GetAsync("/api/auth/google")).ReadJsonAsync();

        Assert.False(status.GetProperty("enabled").GetBoolean());
        foreach (var action in new[] { "start", "callback", "link" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostJsonAsync($"/api/auth/google/{action}")).StatusCode);
        }
    }

    [Fact]
    public async Task Enabled_ReportsTrue()
    {
        var status = await (await _factory.NewClient().GetAsync("/api/auth/google")).ReadJsonAsync();

        Assert.True(status.GetProperty("enabled").GetBoolean());
    }

    [Theory]
    [InlineData("Google:ClientId", "Google:ClientSecret")]
    [InlineData("Google:ClientSecret", "Google:ClientId")]
    public void OnlyOneSetting_StopsStartup(string given, string missing)
    {
        using var root = new RitmaFactory();
        using var factory = root.WithWebHostBuilder(b => b.UseSetting(given, "gizli-deger"));

        var error = Record.Exception(() => factory.CreateClient());

        Assert.NotNull(error);
        Assert.Contains($"'{missing}'", error.ToString());
        Assert.DoesNotContain("gizli-deger", error.ToString());
    }

    [Fact]
    public async Task Start_ReturnsGoogleUrl_WithPkceAndReturnPage()
    {
        var query = await GoogleFactory.StartAsync(_factory.NewClient());

        Assert.Equal("test-client", query["client_id"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("openid email profile", query["scope"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("https://frontend.test/app/google.html", query["redirect_uri"]);
        Assert.Equal(43, query["state"].Length);
        Assert.Equal(43, query["nonce"].Length);
        Assert.DoesNotContain("test-secret", string.Join('&', query.Values));
        Assert.NotEqual(query["state"], (await GoogleFactory.StartAsync(_factory.NewClient()))["state"]);
    }

    [Fact]
    public async Task Callback_NewPerson_SignsIn()
    {
        var client = _factory.NewClient();

        var response = await _factory.SignInAsync(client, "g-1", Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("signedIn", (await response.ReadJsonAsync()).GetProperty("status").GetString());
        var me = await (await client.GetAsync("/api/auth/me")).ReadJsonAsync();
        Assert.Equal(Email, me.GetProperty("email").GetString());
        Assert.Equal("Ayşe Yılmaz", me.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Callback_SecondVisit_OpensSameAccount()
    {
        var first = _factory.NewClient();
        await _factory.SignInAsync(first, "g-1", Email);
        var second = _factory.NewClient();
        await _factory.SignInAsync(second, "g-1", "degisen@test.tr");

        Assert.NotNull(await MyIdAsync(first));
        Assert.Equal(await MyIdAsync(first), await MyIdAsync(second));
    }

    [Fact]
    public async Task Callback_SendsCodeAndVerifierMatchingChallenge()
    {
        var client = _factory.NewClient();
        var query = await GoogleFactory.StartAsync(client);
        _factory.Google.IdToken = FakeGoogle.Token(_factory.Claims(query["nonce"], "g-1", Email));

        await CallbackAsync(client, query["state"]);

        var form = _factory.Google.LastForm;
        Assert.Equal("https://oauth2.googleapis.com/token", _factory.Google.LastUri!.AbsoluteUri);
        Assert.Equal("kod-123", form["code"]);
        Assert.Equal("authorization_code", form["grant_type"]);
        Assert.Equal("test-client", form["client_id"]);
        Assert.Equal("test-secret", form["client_secret"]);
        Assert.Equal("https://frontend.test/app/google.html", form["redirect_uri"]);
        Assert.Equal(query["code_challenge"], Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]))));
    }

    [Fact]
    public async Task Callback_ExistingPasswordAccount_AsksPassword_ThenLinks()
    {
        var existingId = await MyIdAsync(await _factory.RegisterAsync(Email));
        var client = _factory.NewClient();

        var callback = await (await _factory.SignInAsync(client, "g-1", "AYSE@test.tr")).ReadJsonAsync();
        Assert.Equal("passwordRequired", callback.GetProperty("status").GetString());
        Assert.Equal(Email, callback.GetProperty("email").GetString());
        Assert.Null(await MyIdAsync(client));

        var wrong = await client.PostJsonAsync("/api/auth/google/link", new { password = "yanlis999" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("Parola hatalı.", (await wrong.ReadJsonAsync()).GetProperty("title").GetString());
        Assert.Null(await MyIdAsync(client));

        var right = await client.PostJsonAsync("/api/auth/google/link", new { password = "parola123" });
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Equal(existingId, await MyIdAsync(client));
        Assert.Equal(1, _factory.Google.Requests);

        // Bağlama bilgisi tek kullanımlıktır; sonraki Google girişi parola istemez.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostJsonAsync("/api/auth/google/link", new { password = "parola123" })).StatusCode);
        var again = _factory.NewClient();
        Assert.Equal("signedIn", (await (await _factory.SignInAsync(again, "g-1", Email)).ReadJsonAsync()).GetProperty("status").GetString());
        Assert.Equal(existingId, await MyIdAsync(again));
    }

    [Fact]
    public async Task Callback_WrongState_Returns400()
    {
        var client = _factory.NewClient();
        var query = await GoogleFactory.StartAsync(client);
        _factory.Google.IdToken = FakeGoogle.Token(_factory.Claims(query["nonce"], "g-1", Email));

        await AssertFailedAsync(await CallbackAsync(client, "baska-deger"));

        // Yanlış denemeden sonra doğru değer de artık geçmez.
        await AssertFailedAsync(await CallbackAsync(client, query["state"]));
        Assert.Equal(0, _factory.Google.Requests);
    }

    [Fact]
    public async Task Callback_WithoutCookie_Returns400()
    {
        var query = await GoogleFactory.StartAsync(_factory.NewClient());

        await AssertFailedAsync(await CallbackAsync(_factory.NewClient(), query["state"]));

        Assert.Equal(0, _factory.Google.Requests);
    }

    [Theory]
    [InlineData(null, "kod")]
    [InlineData("", "")]
    public async Task Callback_MissingValues_Returns400(string? state, string? code)
    {
        var client = _factory.NewClient();
        await GoogleFactory.StartAsync(client);

        await AssertFailedAsync(await CallbackAsync(client, state, code));

        Assert.Equal(0, _factory.Google.Requests);
    }

    [Fact]
    public async Task Callback_SecondUse_Returns400()
    {
        var client = _factory.NewClient();
        var query = await GoogleFactory.StartAsync(client);
        _factory.Google.IdToken = FakeGoogle.Token(_factory.Claims(query["nonce"], "g-1", Email));
        Assert.Equal(HttpStatusCode.OK, (await CallbackAsync(client, query["state"])).StatusCode);

        await AssertFailedAsync(await CallbackAsync(client, query["state"]));

        Assert.Equal(1, _factory.Google.Requests);
    }

    /// <summary>Tarayıcı çerezi geç silse bile süre sunucuda denetlenir: çerez elle geri gönderilir.</summary>
    [Fact]
    public async Task Callback_After10Minutes_Returns400()
    {
        var client = _factory.CreateDefaultClient();
        var start = await client.PostJsonAsync("/api/auth/google/start");
        var cookie = Assert.Single(start.Headers.GetValues("Set-Cookie")).Split(';')[0];
        var url = (await start.ReadJsonAsync()).GetProperty("url").GetString()!;
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(url).Query)["state"].ToString();
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        _factory.Clock.Advance(TimeSpan.FromMinutes(11));

        await AssertFailedAsync(await CallbackAsync(client, state));

        Assert.Equal(0, _factory.Google.Requests);
    }

    [Theory]
    [InlineData("iss", "https://evil.test")]
    [InlineData("aud", "other")]
    [InlineData("exp", 0)]
    [InlineData("nonce", "other")]
    [InlineData("email_verified", false)]
    [InlineData("email_verified", null)]
    [InlineData("sub", "")]
    [InlineData("email", "")]
    public async Task Callback_InvalidClaim_Returns400(string claim, object? value)
    {
        var client = _factory.NewClient();
        var query = await GoogleFactory.StartAsync(client);
        var claims = _factory.Claims(query["nonce"], "g-1", Email);
        claims[claim] = value;
        _factory.Google.IdToken = FakeGoogle.Token(claims);

        await AssertFailedAsync(await CallbackAsync(client, query["state"]));

        Assert.Equal(1, _factory.Google.Requests);
        Assert.Null(await MyIdAsync(client));
        Assert.Null(await _factory.Services.GetRequiredService<IProviderStore>().FindByEmailAsync(Email));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("a.%%%.c")]
    [InlineData("a.W10.c")]
    public async Task Callback_MalformedToken_Returns400(string token)
    {
        var client = _factory.NewClient();
        var query = await GoogleFactory.StartAsync(client);
        _factory.Google.IdToken = token;

        await AssertFailedAsync(await CallbackAsync(client, query["state"]));
    }

    [Theory]
    [InlineData("connection")]
    [InlineData("timeout")]
    [InlineData("server-error")]
    public async Task Callback_GoogleUnavailable_Returns502(string failure)
    {
        var client = _factory.NewClient();
        _factory.Google.Override = () => failure switch
        {
            "connection" => throw new HttpRequestException("gizli ayrinti"),
            "timeout" => throw new TaskCanceledException("gizli ayrinti"),
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
        };

        var response = await _factory.SignInAsync(client, "g-1", Email);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("Google'a şu anda ulaşılamıyor, lütfen tekrar deneyin.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Theory]
    [InlineData("{\"error\":\"invalid_grant\"}", HttpStatusCode.BadRequest)]
    [InlineData("bozuk", HttpStatusCode.OK)]
    public async Task Callback_GoogleRejectsOrSendsGarbage_Returns400(string body, HttpStatusCode status)
    {
        _factory.Google.Override = () => new HttpResponseMessage(status) { Content = new StringContent(body) };

        await AssertFailedAsync(await _factory.SignInAsync(_factory.NewClient(), "g-1", Email));
    }

    [Fact]
    public async Task Link_WithoutPendingCookie_Returns400()
    {
        await _factory.RegisterAsync(Email);

        await AssertFailedAsync(await _factory.NewClient().PostJsonAsync("/api/auth/google/link", new { password = "parola123" }));
    }

    [Fact]
    public async Task Link_After10Minutes_Returns400()
    {
        await _factory.RegisterAsync(Email);
        var client = _factory.NewClient();
        var callback = await _factory.SignInAsync(client, "g-1", Email);
        var cookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("ritma.google.link=")).Split(';')[0];
        _factory.Clock.Advance(TimeSpan.FromMinutes(11));
        var late = _factory.CreateDefaultClient();
        late.DefaultRequestHeaders.Add("Cookie", cookie);

        await AssertFailedAsync(await late.PostJsonAsync("/api/auth/google/link", new { password = "parola123" }));
    }

    /// <summary>Bir amaçla şifrelenen çerez öbür adımda kullanılamaz.</summary>
    [Fact]
    public async Task Link_WithStartCookie_Returns400()
    {
        await _factory.RegisterAsync(Email);
        var start = await _factory.CreateDefaultClient().PostJsonAsync("/api/auth/google/start");
        var value = Assert.Single(start.Headers.GetValues("Set-Cookie")).Split(';')[0].Split('=', 2)[1];
        var client = _factory.CreateDefaultClient();
        client.DefaultRequestHeaders.Add("Cookie", $"ritma.google.link={value}");

        await AssertFailedAsync(await client.PostJsonAsync("/api/auth/google/link", new { password = "parola123" }));
    }

    private sealed class ProductionGoogleFactory : GoogleFactory
    {
        protected override string Environment => "Production";
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cookies_AreHttpOnlyLax_AndSecureInProduction(bool production)
    {
        using var factory = production ? new ProductionGoogleFactory() : new GoogleFactory();
        await factory.RegisterAsync(Email);
        var start = await factory.CreateDefaultClient().PostJsonAsync("/api/auth/google/start");
        var callback = await factory.SignInAsync(factory.NewClient(), "g-1", Email);

        string[] cookies =
        [
            Assert.Single(start.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ritma.google=")),
            Assert.Single(callback.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ritma.google.link=")),
        ];
        Assert.All(cookies, cookie =>
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/api/auth/google", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(production, cookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
        });
    }

    private sealed class StrictGoogleFactory : GoogleFactory
    {
        protected override int PermitPerMinute => 10;
    }

    [Theory]
    [InlineData("start")]
    [InlineData("callback")]
    [InlineData("link")]
    public async Task Endpoints_AreRateLimited(string action)
    {
        using var factory = new StrictGoogleFactory();
        var client = factory.NewClient();
        for (var i = 0; i < 10; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostJsonAsync($"/api/auth/google/{action}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostJsonAsync($"/api/auth/google/{action}")).StatusCode);
    }

    [Fact]
    public async Task Logs_ContainNoSecrets()
    {
        var client = _factory.NewClient();
        await _factory.SignInAsync(client, "gizli-sub", "gizli@test.tr");
        _factory.Google.Override = () => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("gizli-govde") };
        await _factory.SignInAsync(client, "gizli-sub", "gizli@test.tr");
        _factory.Google.Override = () => throw new HttpRequestException("gizli-ayrinti");
        await _factory.SignInAsync(client, "gizli-sub", "gizli@test.tr");

        var logs = string.Join('\n', _factory.Logs.Entries.Select(e => e.Message));

        Assert.Contains(_factory.Logs.Entries, e => e.Category == "Ritma.Google");
        Assert.DoesNotContain("gizli", logs);
        Assert.DoesNotContain("kod-123", logs);
        Assert.DoesNotContain("test-secret", logs);
        Assert.DoesNotContain(_factory.Google.IdToken, logs);
    }
}
