using Ritma.Core.Model;
using Ritma.Core.Scheduling;

namespace Ritma.Core.Tests;

public class SlotCalculatorTests
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, Tr); // Salı

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Tr);

    private static IReadOnlyList<DaySlots> Calc(
        IEnumerable<(DateTimeOffset, DateTimeOffset)>? busy = null,
        DateTimeOffset? now = null) =>
        SlotCalculator.Calculate(WorkingHours.Default, 50, busy ?? [], now ?? Now);

    private static DaySlots Day(IReadOnlyList<DaySlots> slots, int day) =>
        slots.Single(s => s.Date == new DateOnly(2026, 12, day));

    [Fact]
    public void Calculate_SplitsWorkingDay()
    {
        var starts = Day(Calc(), 2).Starts;

        Assert.Equal(9, starts.Count);
        Assert.Equal(At(2, 9), starts[0]);
        Assert.Equal(At(2, 9, 50), starts[1]);
        Assert.Equal(At(2, 15, 40), starts[^1]);
        Assert.DoesNotContain(At(2, 16, 30), starts);
    }

    [Fact]
    public void Calculate_ExcludesWithinLeadTime()
    {
        var starts = Day(Calc(), 1).Starts;

        Assert.DoesNotContain(At(1, 9), starts);
        Assert.DoesNotContain(At(1, 9, 50), starts);
        Assert.Equal(At(1, 10, 40), starts[0]);
    }

    [Fact]
    public void Calculate_ExcludesBusy()
    {
        var starts = Day(Calc(busy: [(At(2, 10), At(2, 10, 30))]), 2).Starts;

        Assert.Contains(At(2, 9), starts);
        Assert.DoesNotContain(At(2, 9, 50), starts);
        Assert.Contains(At(2, 10, 40), starts);
    }

    [Fact]
    public void Calculate_ClosedDayHasNoSlots()
    {
        Assert.Empty(Day(Calc(), 5).Starts);
    }

    [Fact]
    public void Calculate_Returns14Days()
    {
        var slots = Calc();

        Assert.Equal(14, slots.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), slots[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 14), slots[^1].Date);
    }

    [Fact]
    public void Calculate_UsesIstanbulDate_WhenUtcIsPreviousDay()
    {
        var slots = Calc(now: new DateTimeOffset(2026, 11, 30, 22, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 12, 1), slots[0].Date);
        Assert.Equal(At(1, 9), slots[0].Starts[0]);
    }

    [Fact]
    public void Calculate_StartsCarryIstanbulOffset()
    {
        Assert.All(Day(Calc(), 2).Starts, s => Assert.Equal(Tr, s.Offset));
    }
}
