using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

/// <summary>
/// Google ile kayıt ve giriş. Tarayıcı Google'dan frontend sayfasına (/app/google.html) döner, sayfa kodu buraya
/// JSON olarak gönderir; API yönlendirme yapmaz.
/// </summary>
public static class GoogleAuthEndpoints
{
    public sealed record CallbackRequest(string? Code, string? State);

    public sealed record LinkRequest(string? Password);

    public static RouteGroupBuilder MapGoogleAuth(this RouteGroupBuilder api, bool enabled)
    {
        var google = api.MapGroup("/auth/google");
        google.MapGet("", () => Results.Ok(new { enabled }));
        if (!enabled)
        {
            return api;
        }

        google.MapPost("/start", (HttpContext http, GoogleClient client, GoogleCookies cookies) =>
        {
            var flow = new GoogleFlow(RandomValue(), RandomValue(), RandomValue());
            cookies.WriteFlow(http, flow);
            return Results.Ok(new { url = client.AuthorizationUrl(flow.State, flow.Nonce, flow.CodeVerifier) });
        }).RequireRateLimiting(RateLimits.Strict);

        google.MapPost("/callback", async (
            CallbackRequest body, HttpContext http, GoogleClient client, GoogleCookies cookies, ProviderService service, CancellationToken ct) =>
        {
            // Deneme tek kullanımlıktır: başarısız olsa da çerez silinir. (Veritabanı hatasında silme başlığı kaybolur;
            // Google aynı kodu ikinci kez kabul etmediği için sorun olmaz.)
            var flow = cookies.ReadFlow(http);
            cookies.DeleteFlow(http);
            if (flow is null || string.IsNullOrEmpty(body.Code) || !SameValue(flow.State, body.State))
            {
                return Failed();
            }

            GoogleIdentity? identity;
            try
            {
                identity = await client.RedeemAsync(body.Code, flow.CodeVerifier, flow.Nonce, ct);
            }
            catch (HttpRequestException)
            {
                return Problems.Create(StatusCodes.Status502BadGateway, "Google'a şu anda ulaşılamıyor, lütfen tekrar deneyin.");
            }

            if (identity is null)
            {
                return Failed();
            }

            var result = await service.SignInWithGoogleAsync(identity);
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            var (provider, passwordRequired) = result.Value!;
            if (passwordRequired)
            {
                cookies.WriteLink(http, new GooglePendingLink(provider.Id, identity.Subject));
                return Results.Ok(new { status = "passwordRequired", email = provider.Email });
            }

            await AuthEndpoints.SignInAsync(http, provider);
            return Results.Ok(new { status = "signedIn" });
        }).RequireRateLimiting(RateLimits.Strict);

        google.MapPost("/link", async (LinkRequest body, HttpContext http, GoogleCookies cookies, ProviderService service) =>
        {
            if (cookies.ReadLink(http) is not { } pending)
            {
                return Failed();
            }

            var result = await service.LinkGoogleAsync(pending.ProviderId, pending.Subject, body.Password ?? "");
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            cookies.DeleteLink(http);
            await AuthEndpoints.SignInAsync(http, result.Value!);
            return Results.Ok(AuthEndpoints.Profile(result.Value!));
        }).RequireRateLimiting(RateLimits.Strict);

        return api;
    }

    private static IResult Failed() =>
        Problems.Create(StatusCodes.Status400BadRequest, "Google ile giriş tamamlanamadı, lütfen tekrar deneyin.");

    private static string RandomValue() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static bool SameValue(string expected, string? actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual ?? ""));
}
