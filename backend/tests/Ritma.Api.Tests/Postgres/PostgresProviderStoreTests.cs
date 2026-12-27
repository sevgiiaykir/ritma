using Npgsql;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

[Collection("Postgres")]
public sealed class PostgresProviderStoreTests : IAsyncLifetime
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private NpgsqlDataSource _dataSource = null!;
    private PostgresProviderStore _store = null!;

    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is not null)
        {
            return;
        }

        _dataSource = await TestDatabase.ResetAsync();
        _store = new PostgresProviderStore(_dataSource);
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }
    }

    internal static Provider NewProvider(string email = "ayse@test.tr", string slug = "ayse-yilmaz") => new()
    {
        Id = Guid.NewGuid(),
        Email = email,
        DisplayName = "Ayşe Yılmaz",
        PasswordHash = "hash-degeri",
        Slug = slug,
        SessionLengthMinutes = 50,
        WorkingHours = WorkingHours.Default,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 9, 15, 30, Tr),
    };

    [PostgresFact]
    public async Task AddAndFindById_RoundTripsAllFields()
    {
        var provider = NewProvider();
        await _store.AddAsync(provider);

        var found = await _store.FindByIdAsync(provider.Id);

        Assert.NotNull(found);
        Assert.Equal(provider.Email, found.Email);
        Assert.Equal(provider.DisplayName, found.DisplayName);
        Assert.Equal(provider.PasswordHash, found.PasswordHash);
        Assert.Equal(provider.Slug, found.Slug);
        Assert.Equal(provider.SessionLengthMinutes, found.SessionLengthMinutes);
        Assert.Equal(provider.CreatedAt, found.CreatedAt);
        Assert.Equal(Tr, found.CreatedAt.Offset);
        AssertSameHours(provider.WorkingHours, found.WorkingHours);
    }

    [PostgresFact]
    public async Task FindById_Unknown_ReturnsNull()
    {
        Assert.Null(await _store.FindByIdAsync(Guid.NewGuid()));
    }

    [PostgresFact]
    public async Task FindByEmail_IgnoresCase()
    {
        await _store.AddAsync(NewProvider(email: "Ayse@Test.tr"));

        Assert.NotNull(await _store.FindByEmailAsync("ayse@test.TR"));
        Assert.Null(await _store.FindByEmailAsync("baska@test.tr"));
    }

    [PostgresFact]
    public async Task FindBySlug_AndSlugExists()
    {
        var provider = NewProvider();
        await _store.AddAsync(provider);

        Assert.Equal(provider.Id, (await _store.FindBySlugAsync("ayse-yilmaz"))?.Id);
        Assert.Null(await _store.FindBySlugAsync("yok"));
        Assert.True(await _store.SlugExistsAsync("ayse-yilmaz"));
        Assert.False(await _store.SlugExistsAsync("yok"));
    }

    [PostgresFact]
    public async Task Update_ChangesNameSessionLengthAndWorkingHours()
    {
        var provider = NewProvider();
        await _store.AddAsync(provider);
        var hours = new WorkingHours(new Dictionary<DayOfWeek, TimeRange?>
        {
            [DayOfWeek.Tuesday] = new(new TimeOnly(8, 30), new TimeOnly(12, 0)),
        });

        provider.DisplayName = "Ayşe Y.";
        provider.SessionLengthMinutes = 30;
        provider.WorkingHours = hours;
        await _store.UpdateAsync(provider);

        var found = (await _store.FindByIdAsync(provider.Id))!;
        Assert.Equal("Ayşe Y.", found.DisplayName);
        Assert.Equal(30, found.SessionLengthMinutes);
        AssertSameHours(hours, found.WorkingHours);
    }

    [PostgresFact]
    public async Task Update_UnknownId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.UpdateAsync(NewProvider()));
    }

    [PostgresFact]
    public async Task WorkingHours_RoundTripsClosedDays()
    {
        var provider = NewProvider();
        provider.WorkingHours = new WorkingHours(new Dictionary<DayOfWeek, TimeRange?>
        {
            [DayOfWeek.Saturday] = new(new TimeOnly(10, 0), new TimeOnly(14, 0)),
            [DayOfWeek.Sunday] = null,
        });
        await _store.AddAsync(provider);

        var found = (await _store.FindByIdAsync(provider.Id))!;

        Assert.Null(found.WorkingHours.For(DayOfWeek.Sunday));
        Assert.Null(found.WorkingHours.For(DayOfWeek.Monday));
        Assert.Equal(new TimeRange(new TimeOnly(10, 0), new TimeOnly(14, 0)), found.WorkingHours.For(DayOfWeek.Saturday));
    }

    [PostgresFact]
    public async Task Add_DuplicateEmailDifferentCase_ThrowsProviderEmail()
    {
        await _store.AddAsync(NewProvider(email: "ayse@test.tr", slug: "a"));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(
            () => _store.AddAsync(NewProvider(email: "AYSE@test.tr", slug: "b")));

        Assert.Equal(StoreConflict.ProviderEmail, ex.Conflict);
    }

    [PostgresFact]
    public async Task Add_DuplicateSlug_ThrowsProviderSlug()
    {
        await _store.AddAsync(NewProvider(email: "a@test.tr", slug: "ayni"));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(
            () => _store.AddAsync(NewProvider(email: "b@test.tr", slug: "ayni")));

        Assert.Equal(StoreConflict.ProviderSlug, ex.Conflict);
    }

    [PostgresFact]
    public async Task GoogleAccount_RoundTripsWithoutPassword()
    {
        var provider = NewProvider();
        provider.PasswordHash = null;
        provider.GoogleSubject = "g-1";
        await _store.AddAsync(provider);

        var found = await _store.FindByGoogleSubjectAsync("g-1");

        Assert.Equal(provider.Id, found?.Id);
        Assert.Null(found!.PasswordHash);
        Assert.Equal("g-1", found.GoogleSubject);
        Assert.Null(await _store.FindByGoogleSubjectAsync("G-1"));
    }

    [PostgresFact]
    public async Task DuplicateGoogleSubject_ThrowsProviderGoogle_OnAddAndUpdate()
    {
        var first = NewProvider(email: "a@test.tr", slug: "a");
        first.GoogleSubject = "g-1";
        await _store.AddAsync(first);
        var second = NewProvider(email: "b@test.tr", slug: "b");
        second.GoogleSubject = "g-1";

        var onAdd = await Assert.ThrowsAsync<StoreConflictException>(() => _store.AddAsync(second));
        second.GoogleSubject = null;
        await _store.AddAsync(second);
        second.GoogleSubject = "g-1";
        var onUpdate = await Assert.ThrowsAsync<StoreConflictException>(() => _store.UpdateAsync(second));

        Assert.Equal(StoreConflict.ProviderGoogle, onAdd.Conflict);
        Assert.Equal(StoreConflict.ProviderGoogle, onUpdate.Conflict);
    }

    [PostgresFact]
    public async Task Update_WritesGoogleSubject()
    {
        var provider = NewProvider();
        await _store.AddAsync(provider);

        provider.GoogleSubject = "g-1";
        await _store.UpdateAsync(provider);

        Assert.Equal("g-1", (await _store.FindByIdAsync(provider.Id))!.GoogleSubject);
    }

    private static void AssertSameHours(WorkingHours expected, WorkingHours actual)
    {
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            Assert.Equal(expected.For(day), actual.For(day));
        }
    }
}
