using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Ritma.Api.Auth;

namespace Ritma.Api.Tests;

/// <summary>Google'ın token adresinin yerine geçer; gerçek Google'a istek gitmez.</summary>
public sealed class FakeGoogle : HttpMessageHandler
{
    public int Requests { get; private set; }
    public Uri? LastUri { get; private set; }
    public Dictionary<string, string> LastForm { get; private set; } = [];

    /// <summary>Doluysa token yanıtı yerine bu çalışır.</summary>
    public Func<HttpResponseMessage>? Override { get; set; }

    public string IdToken { get; set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        LastUri = request.RequestUri;
        LastForm = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
            .ToDictionary(p => p.Key, p => p.Value.ToString());
        return Override?.Invoke() ?? new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { access_token = "erisim", id_token = IdToken }),
        };
    }

    /// <summary>İmzasız kimlik belgesi; imza denetlenmediği için üçüncü parça anlamsızdır.</summary>
    public static string Token(object claims) =>
        $"e30.{Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(claims))}.imza";
}

/// <summary>Google girişi açık test sunucusu.</summary>
public class GoogleFactory : RitmaFactory
{
    public FakeGoogle Google { get; } = new();

    public LogCapture Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Google:ClientId", "test-client");
        builder.UseSetting("Google:ClientSecret", "test-secret");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<GoogleHttp>();
            services.AddSingleton(new GoogleHttp(new HttpClient(Google)));
        });
    }

    /// <summary>Girişi başlatır; Google adresindeki sorgu değerlerini döner.</summary>
    public static async Task<Dictionary<string, string>> StartAsync(HttpClient client)
    {
        var response = await client.PostJsonAsync("/api/auth/google/start");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var url = new Uri((await response.ReadJsonAsync()).GetProperty("url").GetString()!);
        Assert.Equal("https://accounts.google.com/o/oauth2/v2/auth", url.GetLeftPart(UriPartial.Path));
        return QueryHelpers.ParseQuery(url.Query).ToDictionary(p => p.Key, p => p.Value.ToString());
    }

    /// <summary>Geçerli bir belgenin alanları; testler tek tek bozar.</summary>
    public Dictionary<string, object?> Claims(string nonce, string subject, string email, string name = "Ayşe Yılmaz") => new()
    {
        ["iss"] = "https://accounts.google.com",
        ["aud"] = "test-client",
        ["exp"] = Clock.GetUtcNow().AddHours(1).ToUnixTimeSeconds(),
        ["nonce"] = nonce,
        ["sub"] = subject,
        ["email"] = email,
        ["email_verified"] = true,
        ["name"] = name,
    };

    /// <summary>Baştan sona bir Google girişi: başlatır, sahte belgeyi hazırlar, dönüşü gönderir.</summary>
    public async Task<HttpResponseMessage> SignInAsync(HttpClient client, string subject, string email)
    {
        var query = await StartAsync(client);
        Google.IdToken = FakeGoogle.Token(Claims(query["nonce"], subject, email));
        return await client.PostJsonAsync("/api/auth/google/callback", new { code = "kod-123", state = query["state"] });
    }
}
