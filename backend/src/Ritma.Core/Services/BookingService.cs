using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Scheduling;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

/// <summary>Danışanın rezervasyon linkinden randevu alması ve iptal linkiyle iptal etmesi.</summary>
public sealed class BookingService(
    IProviderStore providers, IClientStore clients, IAppointmentStore appointments, IProviderLock locks, TimeProvider clock)
{
    private const string SlotTakenTitle = "Bu saat az önce doldu, lütfen başka bir saat seçin.";

    public const int BookingDays = 14;

    public async Task<Result<Provider>> GetProviderAsync(string slug)
    {
        var provider = await providers.FindBySlugAsync(slug ?? "");
        return provider is null ? Error.NotFound() : Result<Provider>.Ok(provider);
    }

    public async Task<Result<IReadOnlyList<DaySlots>>> GetSlotsAsync(string slug)
    {
        var provider = await providers.FindBySlugAsync(slug ?? "");
        if (provider is null)
        {
            return Error.NotFound();
        }

        return Result<IReadOnlyList<DaySlots>>.Ok(await CalculateSlotsAsync(provider));
    }

    /// <summary>
    /// Danışan linkten randevu alır. Ad soyad ve telefon zorunlu, e-posta isteğe bağlıdır.
    /// Müşteri aynı sağlayıcıda telefon + sadeleştirilmiş ad ile eşleşir; eşleşmezse (aynı telefon olsa da) yeni müşteri açılır.
    /// Var olan müşterinin kaydı değiştirilmez; formda yazılan ad ve e-posta randevuda saklanır.
    /// </summary>
    public async Task<Result<Appointment>> BookAsync(string slug, DateTimeOffset start, string fullName, string phone, string? email)
    {
        var provider = await providers.FindBySlugAsync(slug ?? "");
        if (provider is null)
        {
            return Error.NotFound();
        }

        var fields = new Dictionary<string, string>();
        var name = fullName?.Trim() ?? "";
        var mail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (name.Length == 0)
        {
            fields["fullName"] = "Ad soyad girin.";
        }

        if (!PhoneNumber.TryNormalize(phone, out var normalizedPhone))
        {
            fields["phone"] = "Geçerli bir cep telefonu numarası girin.";
        }

        if (mail is not null && !Validation.IsEmail(mail))
        {
            fields["email"] = "Geçerli bir e-posta adresi girin.";
        }

        if (fields.Count > 0)
        {
            return Error.Validation(fields);
        }

        using (await locks.AcquireAsync(provider.Id))
        {
            // Saat hâlâ boş mu? Liste kilit altında yeniden hesaplanır.
            var slots = await CalculateSlotsAsync(provider);
            if (!slots.Any(d => d.Starts.Contains(start)))
            {
                return Error.Conflict(SlotTakenTitle);
            }

            var client = await ClientService.FindSamePersonAsync(clients, provider.Id, normalizedPhone, name, exceptId: null);
            if (client is null)
            {
                client = new Client
                {
                    Id = Guid.NewGuid(),
                    ProviderId = provider.Id,
                    FullName = name,
                    Phone = normalizedPhone,
                    Email = mail,
                    CreatedAt = clock.GetUtcNow(),
                };
                try
                {
                    await clients.AddAsync(client);
                }
                catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.ClientPhone)
                {
                    // Aynı telefon ve adla panelden az önce eklenmiş müşteri: onu kullan.
                    client = await ClientService.FindSamePersonAsync(clients, provider.Id, normalizedPhone, name, exceptId: null)
                        ?? throw new InvalidOperationException("Çakışan müşteri kaydı okunamadı.", ex);
                }
            }

            var localStart = RitmaTime.ToLocal(start);
            var appointment = new Appointment
            {
                Id = Guid.NewGuid(),
                ProviderId = provider.Id,
                ClientId = client.Id,
                Start = localStart,
                End = localStart.AddMinutes(provider.SessionLengthMinutes),
                Status = AppointmentStatus.Scheduled,
                Source = AppointmentSource.BookingLink,
                CancelToken = SchedulingHelpers.NewCancelToken(),
                CreatedAt = clock.GetUtcNow(),
                BookedName = name,
                BookedEmail = mail,
            };
            try
            {
                await appointments.AddAsync(appointment);
            }
            catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.AppointmentOverlap)
            {
                return Error.Conflict(SlotTakenTitle);
            }

            return Result<Appointment>.Ok(appointment);
        }
    }

    public async Task<Result<(Appointment Appointment, Provider Provider)>> GetBookingAsync(string token)
    {
        var appointment = await appointments.FindByCancelTokenAsync(token ?? "");
        var provider = appointment is null ? null : await providers.FindByIdAsync(appointment.ProviderId);
        if (appointment is null || provider is null)
        {
            return Error.NotFound();
        }

        return Result<(Appointment, Provider)>.Ok((appointment, provider));
    }

    public bool CanClientCancel(Appointment appointment) =>
        appointment.Status == AppointmentStatus.Scheduled && appointment.Start > clock.GetUtcNow();

    public async Task<Result<Appointment>> CancelByClientAsync(string token)
    {
        var found = await appointments.FindByCancelTokenAsync(token ?? "");
        if (found is null)
        {
            return Error.NotFound();
        }

        using (await locks.AcquireAsync(found.ProviderId))
        {
            if (!CanClientCancel(found))
            {
                return Error.Conflict("Bu randevu artık iptal edilemiyor.");
            }

            found.Status = AppointmentStatus.Cancelled;
            found.CancelledAt = clock.GetUtcNow();
            found.CancelledBy = CancelledBy.Client;
            await appointments.UpdateAsync(found);
            return Result<Appointment>.Ok(found);
        }
    }

    private async Task<IReadOnlyList<DaySlots>> CalculateSlotsAsync(Provider provider)
    {
        var now = clock.GetUtcNow();
        var today = RitmaTime.Today(clock);
        var existing = await appointments.ListAsync(
            provider.Id,
            RitmaTime.At(today, TimeOnly.MinValue),
            RitmaTime.At(today.AddDays(BookingDays), TimeOnly.MinValue));

        var busy = existing
            .Where(a => AppointmentRules.BlocksTime(a.Status))
            .Select(a => (a.Start, a.End));

        return SlotCalculator.Calculate(provider.WorkingHours, provider.SessionLengthMinutes, busy, now, BookingDays);
    }
}
