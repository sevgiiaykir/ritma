using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Ritma.Api.Assistant;
using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

public static class AuthEndpoints
{
    public sealed record RegisterRequest(string? Email, string? Password, string? DisplayName);

    public sealed record LoginRequest(string? Email, string? Password);

    public static RouteGroupBuilder MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");

        auth.MapPost("/register", async (RegisterRequest body, ProviderService service, HttpContext http) =>
        {
            var result = await service.RegisterAsync(body.Email ?? "", body.Password ?? "", body.DisplayName ?? "");
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            await SignInAsync(http, result.Value!);
            return Results.Ok(Profile(result.Value!));
        }).RequireRateLimiting(RateLimits.Strict);

        auth.MapPost("/login", async (LoginRequest body, ProviderService service, HttpContext http) =>
        {
            var result = await service.LoginAsync(body.Email ?? "", body.Password ?? "");
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            await SignInAsync(http, result.Value!);
            return Results.Ok(Profile(result.Value!));
        }).RequireRateLimiting(RateLimits.Strict);

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        auth.MapGet("/me", async (HttpContext http, ProviderService service) =>
        {
            var result = await service.GetAsync(CurrentProvider.Id(http.User));
            if (!result.IsSuccess)
            {
                return Results.Unauthorized();
            }

            var p = result.Value!;
            // Özellik kapalıyken GeminiOptions kayıtlı değildir; bu yüzden parametre olarak istenmez.
            var textAppointments = http.RequestServices.GetService<GeminiOptions>()?.Allows(p.Email) ?? false;
            return Results.Ok(new { id = p.Id, email = p.Email, displayName = p.DisplayName, slug = p.Slug, textAppointments });
        }).RequireAuthorization();

        return api;
    }

    internal static object Profile(Provider p) => new { id = p.Id, email = p.Email, displayName = p.DisplayName, slug = p.Slug };

    internal static Task SignInAsync(HttpContext http, Provider provider) => http.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        CurrentProvider.Principal(provider.Id, CookieAuthenticationDefaults.AuthenticationScheme),
        new AuthenticationProperties { IsPersistent = true });
}
