namespace Ritma.Tests;

/// <summary>Testlerde saati sabitlemek ve ilerletmek için elle yazılmış sahte saat.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FakeTimeProvider(DateTimeOffset now) => _now = now;

    public void SetNow(DateTimeOffset now) => _now = now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);

    public override DateTimeOffset GetUtcNow() => _now.ToUniversalTime();

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
