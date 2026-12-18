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
            return Results.Ok(list.Select(c => ToDto(c)));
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
                ? Results.Created($"/api/clients/{result.Value!.Id}", ToDto(result.Value, await service.SharesPhoneAsync(result.Value)))
                : Problems.From(result.Error!);
        });

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, ClientService service) =>
        {
            var result = await service.GetWithAppointmentsAsync(CurrentProvider.Id(http.User), id);
            if (!result.IsSuccess)
            {
                return Problems.From(result.Error!);
            }

            var (client, appointments) = result.Value;
            return Results.Ok(new
            {
                client = ToDto(client, await service.SharesPhoneAsync(client)),
                appointments = appointments.Select(a => new
                {
                    id = a.Id,
                    start = a.Start,
                    end = a.End,
                    status = a.Status,
                    source = a.Source,
                    bookedName = a.BookedName,
                    bookedEmail = a.BookedEmail,
                }),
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
            return result.IsSuccess
                ? Results.Ok(ToDto(result.Value!, await service.SharesPhoneAsync(result.Value!)))
                : Problems.From(result.Error!);
        });

        return api;
    }

    /// <summary>sharesPhone yalnızca tek müşteri yanıtlarında verilir: aynı telefonla kayıtlı başka müşteri var mı.</summary>
    public static object ToDto(Client c, bool? sharesPhone = null) => new
    {
        id = c.Id,
        fullName = c.FullName,
        phone = c.Phone,
        email = c.Email,
        birthDate = c.BirthDate,
        gender = c.Gender,
        sharesPhone,
    };
}
