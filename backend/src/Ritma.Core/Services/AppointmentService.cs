using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Scheduling;

namespace Ritma.Core.Services;

public sealed class AppointmentService(
    IAppointmentStore appointments, IClientStore clients, IProviderLock locks, TimeProvider clock)
{
    public const int MaxListDays = 62;

    public async Task<Result<Appointment>> CreateAsync(Guid providerId, Guid clientId, DateTimeOffset start, DateTimeOffset end)
    {
        if (await clients.FindAsync(providerId, clientId) is null)
        {
            return Error.NotFound();
        }

        if (AppointmentRules.ValidateRange(start, end) is { } rangeError)
        {
            return Error.Validation("end", rangeError);
        }

        using (await locks.AcquireAsync(providerId))
        {
            if (await SchedulingHelpers.FindConflictAsync(appointments, providerId, start, end) is { } conflict)
            {
                return await SchedulingHelpers.ConflictErrorAsync(clients, conflict);
            }

            var appointment = new Appointment
            {
                Id = Guid.NewGuid(),
                ProviderId = providerId,
                ClientId = clientId,
                Start = RitmaTime.ToLocal(start),
                End = RitmaTime.ToLocal(end),
                Status = AppointmentStatus.Scheduled,
                Source = AppointmentSource.Panel,
                CancelToken = SchedulingHelpers.NewCancelToken(),
                CreatedAt = clock.GetUtcNow(),
            };
            if (await SchedulingHelpers.SaveAsync(() => appointments.AddAsync(appointment), appointments, clients, appointment) is { } saveError)
            {
                return saveError;
            }

            return Result<Appointment>.Ok(appointment);
        }
    }

    public async Task<Result<Appointment>> UpdateAsync(
        Guid providerId, Guid id, Guid clientId, DateTimeOffset start, DateTimeOffset end)
    {
        if (await clients.FindAsync(providerId, clientId) is null)
        {
            return Error.NotFound();
        }

        if (AppointmentRules.ValidateRange(start, end) is { } rangeError)
        {
            return Error.Validation("end", rangeError);
        }

        using (await locks.AcquireAsync(providerId))
        {
            var appointment = await appointments.FindAsync(providerId, id);
            if (appointment is null)
            {
                return Error.NotFound();
            }

            if (!AppointmentRules.CanEdit(appointment.Status))
            {
                return Error.Conflict("Bu randevu artık düzenlenemiyor.");
            }

            if (await SchedulingHelpers.FindConflictAsync(appointments, providerId, start, end, id) is { } conflict)
            {
                return await SchedulingHelpers.ConflictErrorAsync(clients, conflict);
            }

            appointment.ClientId = clientId;
            appointment.Start = RitmaTime.ToLocal(start);
            appointment.End = RitmaTime.ToLocal(end);
            if (await SchedulingHelpers.SaveAsync(() => appointments.UpdateAsync(appointment), appointments, clients, appointment) is { } saveError)
            {
                return saveError;
            }

            return Result<Appointment>.Ok(appointment);
        }
    }

    public async Task<Result<Appointment>> ChangeStatusAsync(Guid providerId, Guid id, AppointmentStatus to)
    {
        using (await locks.AcquireAsync(providerId))
        {
            var appointment = await appointments.FindAsync(providerId, id);
            if (appointment is null)
            {
                return Error.NotFound();
            }

            var now = clock.GetUtcNow();
            if (!AppointmentRules.CanTransition(appointment.Status, to, appointment.Start, now))
            {
                return Error.Conflict("Bu durum değişikliği yapılamaz.");
            }

            appointment.Status = to;
            if (to == AppointmentStatus.Cancelled)
            {
                appointment.CancelledAt = now;
                appointment.CancelledBy = CancelledBy.Provider;
            }

            if (await SchedulingHelpers.SaveAsync(() => appointments.UpdateAsync(appointment), appointments, clients, appointment) is { } saveError)
            {
                return saveError;
            }

            return Result<Appointment>.Ok(appointment);
        }
    }

    /// <summary>İstanbul günlerine göre [from, to] aralığındaki randevular (iki uç dahil).</summary>
    public async Task<Result<IReadOnlyList<Appointment>>> ListAsync(Guid providerId, DateOnly from, DateOnly to)
    {
        if (from > to || to.DayNumber - from.DayNumber + 1 > MaxListDays)
        {
            return Error.Validation("to", "Tarih aralığı geçersiz (en fazla 62 gün).");
        }

        var list = await appointments.ListAsync(
            providerId,
            RitmaTime.At(from, TimeOnly.MinValue),
            RitmaTime.At(to.AddDays(1), TimeOnly.MinValue));
        return Result<IReadOnlyList<Appointment>>.Ok(list);
    }
}
