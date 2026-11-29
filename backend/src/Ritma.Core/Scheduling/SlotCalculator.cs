using Ritma.Core.Model;

namespace Ritma.Core.Scheduling;

public sealed record DaySlots(DateOnly Date, IReadOnlyList<DateTimeOffset> Starts);

/// <summary>Rezervasyon linkinde gösterilecek boş saatleri hesaplar.</summary>
public static class SlotCalculator
{
    /// <param name="busy">Yalnızca iptal edilmemiş randevular; süzmeyi çağıran yapar.</param>
    public static IReadOnlyList<DaySlots> Calculate(
        WorkingHours hours,
        int sessionMinutes,
        IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> busy,
        DateTimeOffset now,
        int days = 14,
        int minLeadMinutes = 60)
    {
        var busyList = busy.ToList();
        var session = TimeSpan.FromMinutes(sessionMinutes);
        var earliest = now.AddMinutes(minLeadMinutes);
        var today = RitmaTime.DateOf(now);
        var result = new List<DaySlots>(days);

        for (var i = 0; i < days; i++)
        {
            var date = today.AddDays(i);
            var starts = new List<DateTimeOffset>();
            var range = hours.For(date.DayOfWeek);

            if (range is not null)
            {
                var dayEnd = RitmaTime.At(date, range.End);
                for (var start = RitmaTime.At(date, range.Start); start + session <= dayEnd; start += session)
                {
                    var end = start + session;
                    if (start >= earliest && !busyList.Any(b => AppointmentRules.Overlaps(start, end, b.Start, b.End)))
                    {
                        starts.Add(start);
                    }
                }
            }

            result.Add(new DaySlots(date, starts));
        }

        return result;
    }
}
