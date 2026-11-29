using Ritma.Api.Http;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

/// <summary>Danışanın rezervasyon ve iptal sayfalarının kullandığı, giriş gerektirmeyen uç noktalar.</summary>
public static class PublicEndpoints
{
    public sealed record BookingRequest(string? Start, string? FullName, string? Phone, string? Email);

    public static RouteGroupBuilder MapPublic(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/public");

        group.MapGet("/providers/{slug}", async (string slug, BookingService service) =>
            (await service.GetProviderAsync(slug)).ToHttp(p => new
            {
                displayName = p.DisplayName,
                sessionLengthMinutes = p.SessionLengthMinutes,
            }));

        group.MapGet("/providers/{slug}/slots", async (string slug, BookingService service) =>
            (await service.GetSlotsAsync(slug)).ToHttp(days => days.Select(d => new { date = d.Date, starts = d.Starts })));

        group.MapPost("/providers/{slug}/bookings", async (string slug, BookingRequest body, HttpContext http, BookingService service) =>
        {
            var input = new InputParsing();
            var start = input.DateTime("start", body.Start);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.BookAsync(slug, start, body.FullName ?? "", body.Phone ?? "", body.Email ?? "");
            return result.ToHttp(a => new
            {
                start = a.Start,
                end = a.End,
                cancelUrl = $"{http.Request.Scheme}://{http.Request.Host}/r/iptal/{a.CancelToken}",
            });
        }).RequireRateLimiting(RateLimits.Strict);

        group.MapGet("/bookings/{token}", async (string token, BookingService service) =>
            (await service.GetBookingAsync(token)).ToHttp(v => new
            {
                providerName = v.Provider.DisplayName,
                start = v.Appointment.Start,
                end = v.Appointment.End,
                status = v.Appointment.Status,
                canCancel = service.CanClientCancel(v.Appointment),
            }));

        group.MapPost("/bookings/{token}/cancel", async (string token, BookingService service) =>
            (await service.CancelByClientAsync(token)).ToHttp(a => new { start = a.Start, end = a.End, status = a.Status }));

        return api;
    }
}
