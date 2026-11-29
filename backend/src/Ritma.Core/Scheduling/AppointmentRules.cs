using Ritma.Core.Model;

namespace Ritma.Core.Scheduling;

public static class AppointmentRules
{
    public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(8);

    /// <summary>Art arda randevular (biri biterken öteki başlıyor) çakışma sayılmaz.</summary>
    public static bool Overlaps(DateTimeOffset aStart, DateTimeOffset aEnd, DateTimeOffset bStart, DateTimeOffset bEnd) =>
        aStart < bEnd && aEnd > bStart;

    /// <summary>Kural bozulmuşsa Türkçe mesaj, değilse null döner.</summary>
    public static string? ValidateRange(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            return "Bitiş saati başlangıçtan sonra olmalı.";
        }

        if (RitmaTime.DateOf(start) != RitmaTime.DateOf(end))
        {
            return "Randevu aynı gün içinde başlayıp bitmeli.";
        }

        var duration = end - start;
        if (duration < MinDuration)
        {
            return "Randevu en az 5 dakika olmalı.";
        }

        if (duration > MaxDuration)
        {
            return "Randevu en fazla 8 saat olabilir.";
        }

        return null;
    }

    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to, DateTimeOffset start, DateTimeOffset now)
    {
        var isPast = start <= now;
        return (from, to) switch
        {
            (AppointmentStatus.Scheduled, AppointmentStatus.Attended or AppointmentStatus.NoShow) => isPast,
            (AppointmentStatus.Scheduled, AppointmentStatus.Cancelled) => true,
            (AppointmentStatus.Attended, AppointmentStatus.NoShow) => true,
            (AppointmentStatus.NoShow, AppointmentStatus.Attended) => true,
            _ => false,
        };
    }

    public static bool CanEdit(AppointmentStatus status) => status == AppointmentStatus.Scheduled;

    public static bool BlocksTime(AppointmentStatus status) => status != AppointmentStatus.Cancelled;
}
