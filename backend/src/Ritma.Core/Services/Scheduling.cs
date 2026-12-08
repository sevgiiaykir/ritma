using System.Security.Cryptography;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Scheduling;

namespace Ritma.Core.Services;

/// <summary>Çakışan randevunun saati ve müşteri adı; panel bunu uyarı olarak gösterir.</summary>
public sealed record AppointmentConflictDetail(DateTimeOffset Start, DateTimeOffset End, string ClientName);

internal static class SchedulingHelpers
{
    public const string ConflictTitle = "Bu saatte başka bir randevu var.";

    /// <summary>32 kriptografik rastgele bayt, base64url (43 karakter).</summary>
    public static string NewCancelToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .TrimEnd('=')
        .Replace('+', '-')
        .Replace('/', '_');

    /// <summary>Aynı gün içinde iptal edilmemiş, çakışan ilk randevuyu bulur.</summary>
    public static async Task<Appointment?> FindConflictAsync(
        IAppointmentStore appointments, Guid providerId, DateTimeOffset start, DateTimeOffset end, Guid? excludeId = null)
    {
        var day = RitmaTime.DateOf(start);
        var sameDay = await appointments.ListAsync(
            providerId,
            RitmaTime.At(day, TimeOnly.MinValue),
            RitmaTime.At(day.AddDays(1), TimeOnly.MinValue));

        return sameDay.FirstOrDefault(a =>
            a.Id != excludeId
            && AppointmentRules.BlocksTime(a.Status)
            && AppointmentRules.Overlaps(start, end, a.Start, a.End));
    }

    /// <summary>
    /// Randevuyu kaydeder. Depo, aynı anda yazılmış çakışan bir randevu yüzünden reddederse bugünkü
    /// çakışma hatasını döner (çakışan randevu bulunursa ayrıntısıyla); başarılıysa null.
    /// </summary>
    public static async Task<Error?> SaveAsync(
        Func<Task> save, IAppointmentStore appointments, IClientStore clients, Appointment appointment)
    {
        try
        {
            await save();
            return null;
        }
        catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.AppointmentOverlap)
        {
            var conflict = await FindConflictAsync(
                appointments, appointment.ProviderId, appointment.Start, appointment.End, appointment.Id);
            return conflict is null ? Error.Conflict(ConflictTitle) : await ConflictErrorAsync(clients, conflict);
        }
    }

    public static async Task<Error> ConflictErrorAsync(IClientStore clients, Appointment conflicting)
    {
        var client = await clients.FindAsync(conflicting.ProviderId, conflicting.ClientId);
        return Error.Conflict(
            ConflictTitle,
            new AppointmentConflictDetail(conflicting.Start, conflicting.End, client?.FullName ?? ""));
    }
}
