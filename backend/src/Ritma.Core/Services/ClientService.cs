using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

/// <summary>Aynı telefon ve adla kayıtlı müşteri varsa çakışma yanıtında döner.</summary>
public sealed record ExistingClientDetail(Guid ExistingClientId);

public sealed class ClientService(IClientStore clients, IAppointmentStore appointments, TimeProvider clock)
{
    public const int SearchLimit = 50;

    private const string DuplicateTitle = "Bu ad ve telefonla kayıtlı bir müşteri var.";

    /// <summary>
    /// Ad soyad ve telefon zorunludur; doğum tarihi, cinsiyet ve e-posta isteğe bağlıdır (doluysa kontrol edilir).
    /// Aynı telefonu paylaşan farklı adlı kişiler ayrı müşteri olarak kaydedilebilir.
    /// </summary>
    public async Task<Result<Client>> CreateAsync(
        Guid providerId, string fullName, DateOnly? birthDate, Gender? gender, string phone, string? email)
    {
        var input = Validate(fullName, birthDate, phone, email);
        if (input.Error is not null)
        {
            return input.Error;
        }

        if (await FindSamePersonAsync(providerId, input.Phone, input.FullName, exceptId: null) is { } existing)
        {
            return Duplicate(existing);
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
            return await DuplicateAsync(providerId, input.Phone, input.FullName, exceptId: null);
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

        var input = Validate(fullName, birthDate, phone, email);
        if (input.Error is not null)
        {
            return input.Error;
        }

        if (await FindSamePersonAsync(providerId, input.Phone, input.FullName, exceptId: id) is { } other)
        {
            return Duplicate(other);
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
            return await DuplicateAsync(providerId, input.Phone, input.FullName, exceptId: id);
        }

        return Result<Client>.Ok(client);
    }

    /// <summary>Aynı telefonla kayıtlı başka bir müşteri var mı (panelde yalnızca bilgi olarak gösterilir).</summary>
    public async Task<bool> SharesPhoneAsync(Client client) =>
        (await clients.ListByPhoneAsync(client.ProviderId, client.Phone)).Any(c => c.Id != client.Id);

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

    /// <summary>Aynı sağlayıcıda aynı telefon ve aynı sadeleştirilmiş ad (Türkçe karakter, harf ve boşluk farkı yok sayılır).</summary>
    public static async Task<Client?> FindSamePersonAsync(
        IClientStore store, Guid providerId, string normalizedPhone, string fullName, Guid? exceptId)
    {
        var folded = TextFolding.Fold(fullName);
        return (await store.ListByPhoneAsync(providerId, normalizedPhone))
            .FirstOrDefault(c => c.Id != exceptId && TextFolding.Fold(c.FullName) == folded);
    }

    private Task<Client?> FindSamePersonAsync(Guid providerId, string phone, string fullName, Guid? exceptId) =>
        FindSamePersonAsync(clients, providerId, phone, fullName, exceptId);

    private static Error Duplicate(Client existing) =>
        Error.Conflict(DuplicateTitle, new ExistingClientDetail(existing.Id));

    /// <summary>Depo kaydı reddettiyse aynı anda kaydedilen müşteriyi okuyup bugünkü hatayı döner.</summary>
    private async Task<Error> DuplicateAsync(Guid providerId, string phone, string fullName, Guid? exceptId) =>
        await FindSamePersonAsync(providerId, phone, fullName, exceptId) is { } existing
            ? Duplicate(existing)
            : Error.Conflict(DuplicateTitle);

    private (string FullName, string Phone, string? Email, Error? Error) Validate(
        string fullName, DateOnly? birthDate, string phone, string? email)
    {
        var fields = new Dictionary<string, string>();
        var name = fullName?.Trim() ?? "";
        var mail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();

        if (name.Length == 0)
        {
            fields["fullName"] = "Ad soyad girin.";
        }

        if (birthDate > RitmaTime.Today(clock))
        {
            fields["birthDate"] = "Doğum tarihi gelecekte olamaz.";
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
