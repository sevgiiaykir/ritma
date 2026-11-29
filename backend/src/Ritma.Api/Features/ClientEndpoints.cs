using Ritma.Api.Auth;
using Ritma.Api.Http;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Api.Features;

public static class ClientEndpoints
{
    public sealed record ClientRequest(string? FullName, string? BirthDate, string? Gender, string? Phone, string? Email);

    public static RouteGroupBuilder MapClients(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/clients").RequireAuthorization();

        group.MapGet("/", async (string? query, HttpContext http, ClientService service) =>
        {
            var list = await service.SearchAsync(CurrentProvider.Id(http.User), query);
            return Results.Ok(list.Select(ToDto));
        });

        group.MapPost("/", async (ClientRequest body, HttpContext http, ClientService service) =>
        {
            var input = new InputParsing();
            var birthDate = input.OptionalDate("birthDate", body.BirthDate);
            var gender = input.OptionalGender("gender", body.Gender);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.CreateAsync(
                CurrentProvider.Id(http.User), body.FullName ?? "", birthDate, gender, body.Phone ?? "", body.Email);
            return result.IsSuccess
                ? Results.Created($"/api/clients/{result.Value!.Id}", ToDto(result.Value))
                : Problems.From(result.Error!);
        });

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, ClientService service) =>
        {
            var result = await service.GetWithAppointmentsAsync(CurrentProvider.Id(http.User), id);
            return result.ToHttp(v => new
            {
                client = ToDto(v.Client),
                appointments = v.Appointments.Select(a => new { id = a.Id, start = a.Start, end = a.End, status = a.Status }),
            });
        });

        group.MapPut("/{id:guid}", async (Guid id, ClientRequest body, HttpContext http, ClientService service) =>
        {
            var input = new InputParsing();
            var birthDate = input.OptionalDate("birthDate", body.BirthDate);
            var gender = input.OptionalGender("gender", body.Gender);
            if (input.HasErrors)
            {
                return input.Problem();
            }

            var result = await service.UpdateAsync(
                CurrentProvider.Id(http.User), id, body.FullName ?? "", birthDate, gender, body.Phone ?? "", body.Email);
            return result.ToHttp(ToDto);
        });

        return api;
    }

    public static object ToDto(Client c) => new
    {
        id = c.Id,
        fullName = c.FullName,
        phone = c.Phone,
        email = c.Email,
        birthDate = c.BirthDate,
        gender = c.Gender,
        isIncomplete = c.IsIncomplete,
    };
}
