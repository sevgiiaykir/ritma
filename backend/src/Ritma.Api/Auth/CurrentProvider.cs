using System.Security.Claims;

namespace Ritma.Api.Auth;

public static class CurrentProvider
{
    /// <summary>Sağlayıcı kimliği her zaman oturumdan alınır, istek gövdesinden alınmaz.</summary>
    public static Guid Id(ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static ClaimsPrincipal Principal(Guid providerId, string scheme) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, providerId.ToString())], scheme));
}
