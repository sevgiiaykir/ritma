using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Ritma.Api.Http;
using Ritma.Core.Services;

namespace Ritma.Api.Auth;

/// <summary>Google'a giden istekler için ayrı istemci; testler sahtesiyle değiştirir.</summary>
public sealed record GoogleHttp(HttpClient Client)
{
    public static GoogleHttp Create() => new(new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 64 * 1024,
    });
}

/// <summary>
/// Google ile OpenID Connect (kod akışı, PKCE). Kimlik belgesi tarayıcıdan değil doğrudan Google'dan TLS ile
/// alındığı için imzası ayrıca doğrulanmaz (OpenID Connect Core 3.1.3.7, madde 6); bu yüzden belge başka bir
/// yoldan (ör. istek gövdesinden) asla kabul edilmemelidir. Loglara yalnızca sabit nedenler yazılır.
/// </summary>
public sealed class GoogleClient(GoogleOptions options, GoogleHttp http, FrontendLinks links, TimeProvider clock, ILoggerFactory loggers)
{
    private const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";

    private readonly ILogger _logger = loggers.CreateLogger("Ritma.Google");

    public string AuthorizationUrl(string state, string nonce, string codeVerifier) =>
        QueryHelpers.AddQueryString(AuthorizationEndpoint, new Dictionary<string, string?>
        {
            ["client_id"] = options.ClientId,
            ["redirect_uri"] = links.GoogleReturn,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier))),
            ["code_challenge_method"] = "S256",
            // Ortak bilgisayarda yanlış hesapla girilmesin diye hesap her seferinde seçtirilir.
            ["prompt"] = "select_account",
        });

    /// <summary>
    /// Kodu kimliğe çevirir. Google kodu reddederse ya da belge geçersizse null döner;
    /// Google'a ulaşılamazsa <see cref="HttpRequestException"/> fırlatır.
    /// </summary>
    public async Task<GoogleIdentity?> RedeemAsync(string code, string codeVerifier, string nonce, CancellationToken ct)
    {
        try
        {
            using var response = await http.Client.PostAsync(TokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["code_verifier"] = codeVerifier,
                ["client_id"] = options.ClientId,
                ["client_secret"] = options.ClientSecret,
                ["redirect_uri"] = links.GoogleReturn,
            }), ct);

            if ((int)response.StatusCode >= 500)
            {
                throw new HttpRequestException("Google token isteği başarısız.");
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google giriş kodunu reddetti (HTTP {Status}).", (int)response.StatusCode);
                return null;
            }

            var identity = ReadIdentity(await response.Content.ReadAsByteArrayAsync(ct), nonce);
            if (identity is null)
            {
                _logger.LogWarning("Google kimlik belgesi geçersiz; giriş reddedildi.");
            }

            return identity;
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            _logger.LogWarning("Google'a ulaşılamadı ({Error}).", ex.GetType().Name);
            throw new HttpRequestException("Google'a ulaşılamadı.");
        }
    }

    private GoogleIdentity? ReadIdentity(byte[] tokenResponse, string nonce)
    {
        try
        {
            using var body = JsonDocument.Parse(tokenResponse);
            if (Text(body.RootElement, "id_token")?.Split('.') is not [_, var payload, _])
            {
                return null;
            }

            using var token = JsonDocument.Parse(Base64Url.DecodeFromChars(payload));
            var claims = token.RootElement;
            var valid = Text(claims, "iss") is "https://accounts.google.com" or "accounts.google.com"
                && Text(claims, "aud") == options.ClientId
                && claims.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var expires)
                && expires > clock.GetUtcNow().ToUnixTimeSeconds()
                && Text(claims, "nonce") == nonce
                && claims.TryGetProperty("email_verified", out var verified) && verified.ValueKind == JsonValueKind.True;

            return valid
                && Text(claims, "sub") is { Length: > 0 } subject
                && Text(claims, "email") is { Length: > 0 } email
                    ? new GoogleIdentity(subject, email, Text(claims, "name") ?? "")
                    : null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            // Bozuk JSON, bozuk base64url ya da beklenmeyen JSON türü.
            return null;
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
