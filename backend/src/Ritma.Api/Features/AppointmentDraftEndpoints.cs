using System.Globalization;
using System.Text.Json;
using Ritma.Api.Assistant;
using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

/// <summary>Yazılan cümleden randevu taslağı hazırlar; hiçbir şey kaydetmez.</summary>
public static class AppointmentDraftEndpoints
{
    private const int MaxTextLength = 300;

    public sealed record DraftRequest(string? Text);

    /// <summary>Özellik kapalıysa uç hiç açılmaz; istek bilinmeyen yol gibi 404 alır.</summary>
    public static RouteGroupBuilder MapAppointmentDraft(this RouteGroupBuilder api, bool enabled)
    {
        if (!enabled)
        {
            return api;
        }

        api.MapPost("/appointments/draft", async (
            HttpContext http, GeminiOptions options, ProviderService providers, DailyLimit limit,
            IAppointmentTextParser parser, AppointmentDraftService drafts, TimeProvider clock, CancellationToken ct) =>
        {
            var providerId = CurrentProvider.Id(http.User);
            var provider = await providers.GetAsync(providerId);
            if (!provider.IsSuccess || !options.Allows(provider.Value!.Email))
            {
                return Problems.From(Error.NotFound());
            }

            var input = new InputParsing();
            var text = await ReadTextAsync(http, ct);
            if (text.Length == 0)
            {
                input.Add("text", "Randevuyu yazın.");
            }
            else if (text.Length > MaxTextLength)
            {
                input.Add("text", $"En fazla {MaxTextLength} karakter yazabilirsiniz.");
            }

            if (input.HasErrors)
            {
                return input.Problem();
            }

            if (!limit.TryUse(providerId))
            {
                return Problems.Create(
                    StatusCodes.Status429TooManyRequests, "Bugünkü yazarak ekleme hakkınız doldu. Randevuyu formdan ekleyebilirsiniz.");
            }

            var outcome = await parser.ParseAsync(text, RitmaTime.Today(clock), ct);
            return outcome switch
            {
                { Status: ParseStatus.Ok, Value: { } parsed } =>
                    await drafts.BuildAsync(providerId, text, parsed) is { } draft ? Results.Ok(ToDto(draft)) : Unreadable(),
                { Status: ParseStatus.Busy } => Problems.Create(
                    StatusCodes.Status429TooManyRequests, "Yazarak ekleme şu an dolu. Randevuyu formdan ekleyebilirsiniz."),
                { Status: ParseStatus.Unavailable } => Problems.Create(
                    StatusCodes.Status503ServiceUnavailable, "Şu an hazırlanamadı. Randevuyu formdan ekleyebilirsiniz."),
                _ => Unreadable(),
            };
        }).RequireAuthorization();

        return api;
    }

    /// <summary>
    /// Gövde elle okunur: parametre olarak alınsaydı bozuk gövde izin denetiminden önce 400 dönerdi.
    /// Okunamayan gövde boş metin sayılır.
    /// </summary>
    private static async Task<string> ReadTextAsync(HttpContext http, CancellationToken ct)
    {
        try
        {
            return (await http.Request.ReadFromJsonAsync<DraftRequest>(ct))?.Text?.Trim() ?? "";
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // InvalidOperationException: Content-Type içinde tanınmayan karakter kodlaması.
            return "";
        }
    }

    private static IResult Unreadable() => Problems.Create(
        StatusCodes.Status422UnprocessableEntity, "Bundan bir randevu çıkaramadım. Örnek: Ayşe'yi yarın 15.00'e al");

    private static object ToDto(AppointmentDraft draft) => new
    {
        clientName = draft.ClientName,
        clients = draft.Clients.Select(c => new { id = c.Id, fullName = c.FullName, phone = c.Phone }),
        clientIsExact = draft.ClientIsExact,
        date = draft.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        start = draft.Start?.ToString("HH:mm", CultureInfo.InvariantCulture),
        end = draft.End?.ToString("HH:mm", CultureInfo.InvariantCulture),
        warnings = draft.Warnings,
    };
}
