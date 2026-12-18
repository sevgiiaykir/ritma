using System.Net;

namespace Ritma.Api.Tests;

/// <summary>
/// Giriş çerezinin Secure işareti. Yayında (Production) HTTPS Azure'un yük dengeleyicisinde sonlanır ve istek
/// uygulamaya HTTP olarak ulaşabilir; bu yüzden çerez isteğin şemasına bakmadan her zaman Secure olmalıdır.
/// </summary>
public class CookieSecurityTests
{
    private sealed class ProductionFactory : RitmaFactory
    {
        protected override string Environment => "Production";
    }

    private static async Task<string> RegisterCookieAsync(RitmaFactory factory)
    {
        // Test sunucusu isteği HTTP olarak alır; Production'da çerez yine de Secure olmalı.
        var response = await factory.NewClient().PostJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.tr", password = "parola123", displayName = "Çerez Deneme" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("ritma.auth="));
    }

    [Fact]
    public async Task Production_AuthCookie_IsAlwaysSecure_EvenOverHttp()
    {
        using var factory = new ProductionFactory();

        var cookie = await RegisterCookieAsync(factory);

        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task NonProduction_AuthCookie_FollowsRequestScheme()
    {
        // Development ve testler HTTP üzerinden çalışır; çerez burada Secure olursa tarayıcı onu geri göndermez.
        using var factory = new RitmaFactory();

        var cookie = await RegisterCookieAsync(factory);

        Assert.DoesNotContain("secure", cookie, StringComparison.OrdinalIgnoreCase);
    }
}
