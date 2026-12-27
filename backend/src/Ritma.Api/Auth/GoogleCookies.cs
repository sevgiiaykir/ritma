using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Ritma.Api.Auth;

/// <summary>Google'a gidip dönene kadar saklanan tek kullanımlık değerler.</summary>
public sealed record GoogleFlow(string State, string Nonce, string CodeVerifier);

/// <summary>Parola bekleyen bağlama: Google kimliği doğrulandı, hesabın parolası henüz sorulmadı.</summary>
public sealed record GooglePendingLink(Guid ProviderId, string Subject);

/// <summary>
/// Girişin iki ara adımını şifreli çerezlerde taşır. Süre çerezin içinde de tutulur ve sunucuda denetlenir;
/// her çerez ayrı bir amaçla şifrelendiği için biri öbürünün yerine kullanılamaz.
/// </summary>
public sealed class GoogleCookies(IDataProtectionProvider protection, TimeProvider clock, IHostEnvironment environment)
{
    private const string Path = "/api/auth/google";
    private const string FlowName = "ritma.google";
    private const string LinkName = "ritma.google.link";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private sealed record Envelope<T>(T Value, DateTimeOffset Expires);

    public void WriteFlow(HttpContext http, GoogleFlow flow) => Write(http, FlowName, flow);

    public GoogleFlow? ReadFlow(HttpContext http) => Read<GoogleFlow>(http, FlowName);

    public void DeleteFlow(HttpContext http) => http.Response.Cookies.Delete(FlowName, Options(http));

    public void WriteLink(HttpContext http, GooglePendingLink link) => Write(http, LinkName, link);

    public GooglePendingLink? ReadLink(HttpContext http) => Read<GooglePendingLink>(http, LinkName);

    public void DeleteLink(HttpContext http) => http.Response.Cookies.Delete(LinkName, Options(http));

    private void Write<T>(HttpContext http, string name, T value)
    {
        var options = Options(http);
        options.MaxAge = Lifetime;
        var json = JsonSerializer.Serialize(new Envelope<T>(value, clock.GetUtcNow() + Lifetime));
        http.Response.Cookies.Append(name, Protector(name).Protect(json), options);
    }

    private T? Read<T>(HttpContext http, string name) where T : class
    {
        if (http.Request.Cookies[name] is not { Length: > 0 } cookie)
        {
            return null;
        }

        try
        {
            var envelope = JsonSerializer.Deserialize<Envelope<T>>(Protector(name).Unprotect(cookie));
            return envelope is not null && envelope.Expires > clock.GetUtcNow() ? envelope.Value : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        {
            return null;
        }
    }

    private IDataProtector Protector(string name) => protection.CreateProtector("Ritma.Google", name);

    // Secure kuralı giriş çereziyle aynıdır: yayında her zaman, diğer ortamlarda isteğe göre.
    private CookieOptions Options(HttpContext http) => new()
    {
        Path = Path,
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = environment.IsProduction() || http.Request.IsHttps,
    };
}
