using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

/// <summary>Aynı telefonla kayıtlı müşteri varsa çakışma yanıtında döner.</summary>
public sealed record ExistingClientDetail(Guid ExistingClientId);

public sealed class ClientService(IClientStore clients, IAppointmentStore appointments, TimeProvider clock)
{
    public const int SearchLimit = 50;

    public async Task<Result<Client>> CreateAsync(
        Guid providerId, string fullName, DateOnly? birthDate, Gender? gender, string phone, string? email)
    {
        var input = Validate(fullName, birthDate, gender, phone, email);
        if (input.Error is not null)
        {
            return input.Error;
        }

        if (await clients.FindByPhoneAsync(providerId, input.Phone) is { } existing)
        {
            return DuplicatePhone(existing);
        }

        var client = new Client
        {
            Id = Guid.NewGuid(),
            ProviderId = providerId,
            FullName = input.FullName,
            Phone = input.Phone,
            Email = input.Email,
            BirthDate = birthDate,
            Gender = gender,
            CreatedAt = clock.GetUtcNow(),
        };
        try
        {
            await clients.AddAsync(client);
        }
        catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.ClientPhone)
        {
            return await DuplicatePhoneAsync(providerId, input.Phone);
        }

        return Result<Client>.Ok(client);
    }

    public async Task<Result<Client>> UpdateAsync(
        Guid providerId, Guid id, string fullName, DateOnly? birthDate, Gender? gender, string phone, string? email)
    {
        var client = await clients.FindAsync(providerId, id);
        if (client is null)
        {
            return Error.NotFound();
        }

        var input = Validate(fullName, birthDate, gender, phone, email);
        if (input.Error is not null)
        {
            return input.Error;
        }

        if (await clients.FindByPhoneAsync(providerId, input.Phone) is { } other && other.Id != id)
        {
            return DuplicatePhone(other);
        }

        client.FullName = input.FullName;
        client.Phone = input.Phone;
        client.Email = input.Email;
        client.BirthDate = birthDate;
        client.Gender = gender;
        try
        {
            await clients.UpdateAsync(client);
        }
        catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.ClientPhone)
        {
            return await DuplicatePhoneAsync(providerId, input.Phone);
        }

        return Result<Client>.Ok(client);
    }

    public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query) =>
        clients.SearchAsync(providerId, query, SearchLimit);

    public async Task<Result<(Client Client, IReadOnlyList<Appointment> Appointments)>> GetWithAppointmentsAsync(Guid providerId, Guid id)
    {
        var client = await clients.FindAsync(providerId, id);
        if (client is null)
        {
            return Error.NotFound();
        }

        var list = await appointments.ListByClientAsync(providerId, id);
        return Result<(Client, IReadOnlyList<Appointment>)>.Ok((client, list));
    }

    private const string DuplicatePhoneTitle = "Bu telefonla kayıtlı bir müşteri var.";

    private static Error DuplicatePhone(Client existing) =>
        Error.Conflict(DuplicatePhoneTitle, new ExistingClientDetail(existing.Id));

    /// <summary>Depo telefonu reddettiyse aynı anda kaydedilen müşteriyi okuyup bugünkü hatayı döner.</summary>
    private async Task<Error> DuplicatePhoneAsync(Guid providerId, string phone) =>
        await clients.FindByPhoneAsync(providerId, phone) is { } existing
            ? DuplicatePhone(existing)
            : Error.Conflict(DuplicatePhoneTitle);

    private (string FullName, string Phone, string? Email, Error? Error) Validate(
        string fullName, DateOnly? birthDate, Gender? gender, string phone, string? email)
    {
        var fields = new Dictionary<string, string>();
        var name = fullName?.Trim() ?? "";
        var mail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

        if (name.Length == 0)
        {
            fields["fullName"] = "Ad soyad girin.";
        }

        if (birthDate is null)
        {
            fields["birthDate"] = "Doğum tarihini girin.";
        }
        else if (birthDate > RitmaTime.Today(clock))
        {
            fields["birthDate"] = "Doğum tarihi gelecekte olamaz.";
        }

        if (gender is null)
        {
            fields["gender"] = "Cinsiyet seçin.";
        }

        if (!PhoneNumber.TryNormalize(phone, out var normalized))
        {
            fields["phone"] = "Geçerli bir cep telefonu numarası girin.";
        }

        if (mail is not null && !Validation.IsEmail(mail))
        {
            fields["email"] = "Geçerli bir e-posta adresi girin.";
        }

        return (name, normalized, mail, fields.Count > 0 ? Error.Validation(fields) : null);
    }
}
