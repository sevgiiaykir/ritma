using Ritma.Core.Model;
using Ritma.Core.Scheduling;
using Ritma.Tests;

namespace Ritma.Core.Tests;

public class AppointmentRulesTests
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Tr);

    [Fact]
    public void Overlaps_PartialOverlap_True() =>
        Assert.True(AppointmentRules.Overlaps(At(2, 10), At(2, 11), At(2, 10, 30), At(2, 11, 30)));

    [Fact]
    public void Overlaps_BackToBack_False() =>
        Assert.False(AppointmentRules.Overlaps(At(2, 10), At(2, 11), At(2, 11), At(2, 12)));

    [Fact]
    public void Overlaps_Containing_True() =>
        Assert.True(AppointmentRules.Overlaps(At(2, 10), At(2, 11), At(2, 9), At(2, 12)));

    [Fact]
    public void ValidateRange_ValidRange_ReturnsNull() =>
        Assert.Null(AppointmentRules.ValidateRange(At(2, 10), At(2, 10, 50)));

    [Fact]
    public void ValidateRange_EndNotAfterStart() =>
        Assert.Equal("Bitiş saati başlangıçtan sonra olmalı.", AppointmentRules.ValidateRange(At(2, 10), At(2, 10)));

    [Fact]
    public void ValidateRange_CrossesMidnight() =>
        Assert.Equal("Randevu aynı gün içinde başlayıp bitmeli.", AppointmentRules.ValidateRange(At(2, 23, 30), At(3, 0, 30)));

    [Fact]
    public void ValidateRange_TooShort() =>
        Assert.Equal("Randevu en az 5 dakika olmalı.", AppointmentRules.ValidateRange(At(2, 10), At(2, 10, 4)));

    [Fact]
    public void ValidateRange_TooLong() =>
        Assert.Equal("Randevu en fazla 8 saat olabilir.", AppointmentRules.ValidateRange(At(2, 8), At(2, 16, 5)));

    [Fact]
    public void ValidateRange_UsesIstanbulDay_ForUtcInput()
    {
        // 21:30Z = 00:30 İstanbul ertesi gün; 20:30Z = 23:30 İstanbul. Yerelde gece yarısını geçiyor.
        var start = new DateTimeOffset(2026, 12, 1, 20, 30, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 12, 1, 21, 30, 0, TimeSpan.Zero);
        Assert.Equal("Randevu aynı gün içinde başlayıp bitmeli.", AppointmentRules.ValidateRange(start, end));
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Attended, true, true)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Attended, false, false)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.NoShow, true, true)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.NoShow, false, false)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Cancelled, false, true)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Cancelled, true, true)]
    [InlineData(AppointmentStatus.Attended, AppointmentStatus.NoShow, true, true)]
    [InlineData(AppointmentStatus.NoShow, AppointmentStatus.Attended, true, true)]
    [InlineData(AppointmentStatus.Attended, AppointmentStatus.Scheduled, true, false)]
    [InlineData(AppointmentStatus.Attended, AppointmentStatus.Cancelled, true, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Scheduled, false, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Attended, true, false)]
    [InlineData(AppointmentStatus.Scheduled, AppointmentStatus.Scheduled, false, false)]
    public void CanTransition(AppointmentStatus from, AppointmentStatus to, bool startIsPast, bool expected)
    {
        var now = At(2, 12);
        var start = startIsPast ? At(2, 10) : At(2, 14);
        Assert.Equal(expected, AppointmentRules.CanTransition(from, to, start, now));
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled, true)]
    [InlineData(AppointmentStatus.Attended, false)]
    [InlineData(AppointmentStatus.NoShow, false)]
    [InlineData(AppointmentStatus.Cancelled, false)]
    public void CanEdit_OnlyScheduled(AppointmentStatus status, bool expected) =>
        Assert.Equal(expected, AppointmentRules.CanEdit(status));

    [Fact]
    public void BlocksTime_CancelledDoesNot()
    {
        Assert.False(AppointmentRules.BlocksTime(AppointmentStatus.Cancelled));
        Assert.True(AppointmentRules.BlocksTime(AppointmentStatus.Scheduled));
        Assert.True(AppointmentRules.BlocksTime(AppointmentStatus.Attended));
    }

    [Fact]
    public void RitmaTime_Today_UsesIstanbul()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 22, 30, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2026, 12, 1), RitmaTime.Today(clock));
    }

    [Fact]
    public void RitmaTime_At_BuildsIstanbulOffset()
    {
        var value = RitmaTime.At(new DateOnly(2026, 12, 1), new TimeOnly(9, 5));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 9, 5, 0, Tr), value);
        Assert.Equal(Tr, value.Offset);
    }

    [Fact]
    public void WorkingHours_Default_WeekdaysNineToFive()
    {
        var hours = WorkingHours.Default;
        Assert.Equal(new TimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0)), hours.For(DayOfWeek.Monday));
        Assert.Equal(new TimeRange(new TimeOnly(9, 0), new TimeOnly(17, 0)), hours.For(DayOfWeek.Friday));
        Assert.Null(hours.For(DayOfWeek.Saturday));
        Assert.Null(hours.For(DayOfWeek.Sunday));
    }
}
