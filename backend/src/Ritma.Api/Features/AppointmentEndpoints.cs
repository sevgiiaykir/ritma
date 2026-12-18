using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

public static class AppointmentEndpoints
{
    public sealed record AppointmentRequest(string? ClientId, string? Start, string? End);

    public sealed record StatusRequest(string? Status);

    public static RouteGroupBuilder MapAppointments(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/appointments").RequireAuthorization();

        group.MapGet("/", async (string? from, string? to, HttpContext http, AppointmentService service, IClientStore clients) =>
        {
            var input = new InputParsing();
            var fromDate = input.Date("from", from);
            var toDate = input.Date("to", to);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var providerId = CurrentProvider.Id(http.User);
            var result = await service.ListAsync(providerId, fromDate, toDate);
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            var names = new Dictionary<Guid, string>();
            foreach (var clientId in result.Value!.Select(a => a.ClientId).Distinct())
            {
                names[clientId] = (await clients.FindAsync(providerId, clientId))?.FullName ?? "";
            }

            return Results.Ok(result.Value!.Select(a => ToDto(a, names[a.ClientId])));
        });

        group.MapPost("/", async (AppointmentRequest body, HttpContext http, AppointmentService service, IClientStore clients) =>
        {
            var input = new InputParsing();
            var (clientId, start, end) = Parse(input, body);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var providerId = CurrentProvider.Id(http.User);
            var result = await service.CreateAsync(providerId, clientId, start, end);
            return result.IsSuccess
                ? Results.Created($"/api/appointments/{result.Value!.Id}", await ToDtoAsync(result.Value, clients))
                : Problems.From(result.Error!);
        });

        group.MapPut("/{id:guid}", async (Guid id, AppointmentRequest body, HttpContext http, AppointmentService service, IClientStore clients) =>
        {
            var input = new InputParsing();
            var (clientId, start, end) = Parse(input, body);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.UpdateAsync(CurrentProvider.Id(http.User), id, clientId, start, end);
            return result.IsSuccess ? Results.Ok(await ToDtoAsync(result.Value!, clients)) : Problems.From(result.Error!);
        });

        group.MapPost("/{id:guid}/status", async (Guid id, StatusRequest body, HttpContext http, AppointmentService service, IClientStore clients) =>
        {
            var input = new InputParsing();
            var status = input.OptionalEnum<AppointmentStatus>("status", body.Status, "Geçerli bir durum seçin.");
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.ChangeStatusAsync(CurrentProvider.Id(http.User), id, status!.Value);
            return result.IsSuccess ? Results.Ok(await ToDtoAsync(result.Value!, clients)) : Problems.From(result.Error!);
        });

        return api;
    }

    private static (Guid ClientId, DateTimeOffset Start, DateTimeOffset End) Parse(InputParsing input, AppointmentRequest body) =>
        (input.Id("clientId", body.ClientId), input.DateTime("start", body.Start), input.DateTime("end", body.End));

    private static async Task<object> ToDtoAsync(Appointment a, IClientStore clients) =>
        ToDto(a, (await clients.FindAsync(a.ProviderId, a.ClientId))?.FullName ?? "");

    private static object ToDto(Appointment a, string clientName) => new
    {
        id = a.Id,
        clientId = a.ClientId,
        clientName,
        start = a.Start,
        end = a.End,
        status = a.Status,
        source = a.Source,
        bookedName = a.BookedName,
        bookedEmail = a.BookedEmail,
    };
}
