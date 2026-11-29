using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

public static class SettingsEndpoints
{
    public sealed record TimeRangeDto(string? Start, string? End);

    public sealed record SettingsRequest(int SessionLengthMinutes, Dictionary<string, TimeRangeDto?>? WorkingHours);

    private static readonly Dictionary<string, DayOfWeek> DayNames = Enum.GetValues<DayOfWeek>()
        .ToDictionary(d => d.ToString().ToLowerInvariant(), d => d);

    public static RouteGroupBuilder MapSettings(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/settings").RequireAuthorization();

        group.MapGet("/", async (HttpContext http, ProviderService service) =>
        {
            var result = await service.GetAsync(CurrentProvider.Id(http.User));
            return result.ToHttp(p => ToDto(p, http.Request));
        });

        group.MapPut("/", async (SettingsRequest body, HttpContext http, ProviderService service) =>
        {
            var input = new InputParsing();
            var days = new Dictionary<DayOfWeek, TimeRange?>();
            foreach (var (name, range) in body.WorkingHours ?? [])
            {
                if (!DayNames.TryGetValue(name.ToLowerInvariant(), out var day))
                {
                    input.Add("workingHours", $"Bilinmeyen gün: {name}.");
                    continue;
                }

                days[day] = range is null
                    ? null
                    : new TimeRange(input.Time("workingHours", range.Start), input.Time("workingHours", range.End));
            }

            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.UpdateSettingsAsync(
                CurrentProvider.Id(http.User), body.SessionLengthMinutes, new WorkingHours(days));
            return result.ToHttp(p => ToDto(p, http.Request));
        });

        return api;
    }

    public static string BookingUrl(HttpRequest request, string slug) => $"{request.Scheme}://{request.Host}/r/{slug}";

    private static object ToDto(Provider p, HttpRequest request) => new
    {
        sessionLengthMinutes = p.SessionLengthMinutes,
        workingHours = Enum.GetValues<DayOfWeek>().ToDictionary(
            d => d.ToString().ToLowerInvariant(),
            d => p.WorkingHours.For(d) is { } r ? new { start = r.Start.ToString("HH:mm"), end = r.End.ToString("HH:mm") } : null),
        bookingUrl = BookingUrl(request, p.Slug),
    };
}
