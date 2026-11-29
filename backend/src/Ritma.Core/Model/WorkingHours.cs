namespace Ritma.Core.Model;

public sealed record TimeRange(TimeOnly Start, TimeOnly End);

/// <summary>Haftanın her günü için tek bir çalışma aralığı ya da kapalı (null).</summary>
public sealed class WorkingHours
{
    private readonly Dictionary<DayOfWeek, TimeRange?> _days;

    public WorkingHours(IReadOnlyDictionary<DayOfWeek, TimeRange?> days)
    {
        _days = Enum.GetValues<DayOfWeek>().ToDictionary(d => d, d => days.GetValueOrDefault(d));
    }

    public IReadOnlyDictionary<DayOfWeek, TimeRange?> Days => _days;

    public TimeRange? For(DayOfWeek day) => _days[day];

    public static WorkingHours Default
    {
        get
        {
            var weekday = new TimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0));
            return new WorkingHours(new Dictionary<DayOfWeek, TimeRange?>
            {
                [DayOfWeek.Monday] = weekday,
                [DayOfWeek.Tuesday] = weekday,
                [DayOfWeek.Wednesday] = weekday,
                [DayOfWeek.Thursday] = weekday,
                [DayOfWeek.Friday] = weekday,
            });
        }
    }
}
