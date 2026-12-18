using Npgsql;
using Ritma.Core;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

[Collection("Postgres")]
public sealed class PostgresAppointmentStoreTests : IAsyncLifetime
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private NpgsqlDataSource _dataSource = null!;
    private PostgresAppointmentStore _store = null!;
    private Guid _p1;
    private Guid _p2;
    private Guid _c1;
    private Guid _c1b;
    private Guid _c2;

    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is not null)
        {
            return;
        }

        _dataSource = await TestDatabase.ResetAsync();
        _store = new PostgresAppointmentStore(_dataSource);
        _p1 = await PostgresClientStoreTests.AddProviderAsync(_dataSource, "p1");
        _p2 = await PostgresClientStoreTests.AddProviderAsync(_dataSource, "p2");
        var clients = new PostgresClientStore(_dataSource);
        _c1 = await AddClientAsync(clients, _p1, "+905320000001");
        _c1b = await AddClientAsync(clients, _p1, "+905320000002");
        _c2 = await AddClientAsync(clients, _p2, "+905320000003");
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }
    }

    private static async Task<Guid> AddClientAsync(PostgresClientStore clients, Guid provider, string phone)
    {
        var client = PostgresClientStoreTests.NewClient(provider, "Müşteri " + phone[^1], phone);
        await clients.AddAsync(client);
        return client.Id;
    }

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Tr);

    private static Appointment NewAppointment(Guid provider, Guid client, DateTimeOffset start, int minutes = 50) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = provider,
        ClientId = client,
        Start = start,
        End = start.AddMinutes(minutes),
        Status = AppointmentStatus.Scheduled,
        Source = AppointmentSource.Panel,
        CancelToken = Guid.NewGuid().ToString("N"),
        CreatedAt = At(1, 8, 30),
    };

    [PostgresFact]
    public async Task RoundTrip_AllFields()
    {
        var plain = NewAppointment(_p1, _c1, At(2, 10));
        var cancelled = NewAppointment(_p1, _c1, At(2, 12));
        cancelled.Status = AppointmentStatus.Cancelled;
        cancelled.Source = AppointmentSource.BookingLink;
        cancelled.CancelledAt = At(1, 20, 5);
        cancelled.CancelledBy = CancelledBy.Client;
        cancelled.BookedName = "Şule Ç.";
        cancelled.BookedEmail = "sule@test.tr";
        await _store.AddAsync(plain);
        await _store.AddAsync(cancelled);

        var readPlain = (await _store.FindAsync(_p1, plain.Id))!;
        var readCancelled = (await _store.FindAsync(_p1, cancelled.Id))!;

        Assert.Equal(plain.ClientId, readPlain.ClientId);
        Assert.Equal(plain.Start, readPlain.Start);
        Assert.Equal(plain.End, readPlain.End);
        Assert.Equal(plain.CreatedAt, readPlain.CreatedAt);
        Assert.Equal(AppointmentStatus.Scheduled, readPlain.Status);
        Assert.Equal(AppointmentSource.Panel, readPlain.Source);
        Assert.Equal(plain.CancelToken, readPlain.CancelToken);
        Assert.Null(readPlain.CancelledAt);
        Assert.Null(readPlain.CancelledBy);
        Assert.All(new[] { readPlain.Start, readPlain.End, readPlain.CreatedAt }, t => Assert.Equal(Tr, t.Offset));

        Assert.Equal(AppointmentStatus.Cancelled, readCancelled.Status);
        Assert.Equal(AppointmentSource.BookingLink, readCancelled.Source);
        Assert.Equal(cancelled.CancelledAt, readCancelled.CancelledAt);
        Assert.Equal(Tr, readCancelled.CancelledAt!.Value.Offset);
        Assert.Equal(CancelledBy.Client, readCancelled.CancelledBy);
        Assert.Equal("Şule Ç.", readCancelled.BookedName);
        Assert.Equal("sule@test.tr", readCancelled.BookedEmail);
        Assert.Null(readPlain.BookedName);
        Assert.Null(readPlain.BookedEmail);
    }

    [PostgresFact]
    public async Task Find_OtherProvider_ReturnsNull()
    {
        var a = NewAppointment(_p1, _c1, At(2, 10));
        await _store.AddAsync(a);

        Assert.Null(await _store.FindAsync(_p2, a.Id));
    }

    [PostgresFact]
    public async Task List_HalfOpenRangeOrderedByStart()
    {
        var late = NewAppointment(_p1, _c1, At(2, 15));
        var early = NewAppointment(_p1, _c1, At(2, 9));
        var atEnd = NewAppointment(_p1, _c1, At(3, 0));
        await _store.AddAsync(late);
        await _store.AddAsync(early);
        await _store.AddAsync(atEnd);
        await _store.AddAsync(NewAppointment(_p2, _c2, At(2, 11)));

        var list = await _store.ListAsync(_p1, At(2, 9), At(3, 0));

        Assert.Equal([early.Id, late.Id], list.Select(a => a.Id));
    }

    [PostgresFact]
    public async Task List_UsesIstanbulDayBoundaries()
    {
        var a = NewAppointment(_p1, _c1, At(2, 0, 30));
        await _store.AddAsync(a);
        var day2 = new DateOnly(2026, 12, 2);

        var sameDay = await _store.ListAsync(_p1, RitmaTime.At(day2, TimeOnly.MinValue), RitmaTime.At(day2.AddDays(1), TimeOnly.MinValue));
        var dayBefore = await _store.ListAsync(_p1, RitmaTime.At(day2.AddDays(-1), TimeOnly.MinValue), RitmaTime.At(day2, TimeOnly.MinValue));

        var read = Assert.Single(sameDay);
        Assert.Equal(0, read.Start.Hour);
        Assert.Equal(30, read.Start.Minute);
        Assert.Equal(Tr, read.Start.Offset);
        Assert.Empty(dayBefore);
    }

    [PostgresFact]
    public async Task ListByClient_ScopedToProvider()
    {
        var mine = NewAppointment(_p1, _c1, At(2, 9));
        await _store.AddAsync(NewAppointment(_p1, _c1, At(3, 9)));
        await _store.AddAsync(mine);
        await _store.AddAsync(NewAppointment(_p1, _c1b, At(2, 11)));

        var list = await _store.ListByClientAsync(_p1, _c1);
        var otherProvider = await _store.ListByClientAsync(_p2, _c1);

        Assert.Equal(2, list.Count);
        Assert.Equal(mine.Id, list[0].Id);
        Assert.Empty(otherProvider);
    }

    [PostgresFact]
    public async Task FindByCancelToken_FindsAcrossProviders()
    {
        var a = NewAppointment(_p2, _c2, At(2, 9));
        await _store.AddAsync(a);

        Assert.Equal(a.Id, (await _store.FindByCancelTokenAsync(a.CancelToken))?.Id);
        Assert.Null(await _store.FindByCancelTokenAsync("bilinmeyen"));
    }

    [PostgresFact]
    public async Task Update_ChangesStatusAndTimes()
    {
        var a = NewAppointment(_p1, _c1, At(2, 9));
        await _store.AddAsync(a);

        a.ClientId = _c1b;
        a.Start = At(2, 14);
        a.End = At(2, 14, 50);
        a.Status = AppointmentStatus.Cancelled;
        a.CancelledAt = At(1, 22);
        a.CancelledBy = CancelledBy.Provider;
        await _store.UpdateAsync(a);

        var read = (await _store.FindAsync(_p1, a.Id))!;
        Assert.Equal(_c1b, read.ClientId);
        Assert.Equal(At(2, 14), read.Start);
        Assert.Equal(At(2, 14, 50), read.End);
        Assert.Equal(AppointmentStatus.Cancelled, read.Status);
        Assert.Equal(At(1, 22), read.CancelledAt);
        Assert.Equal(CancelledBy.Provider, read.CancelledBy);
    }

    [PostgresFact]
    public async Task Update_UnknownId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.UpdateAsync(NewAppointment(_p1, _c1, At(2, 9))));
    }

    [PostgresFact]
    public async Task Add_OverlappingActive_ThrowsAppointmentOverlap()
    {
        await _store.AddAsync(NewAppointment(_p1, _c1, At(2, 10)));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(
            () => _store.AddAsync(NewAppointment(_p1, _c1b, At(2, 10, 30))));

        Assert.Equal(StoreConflict.AppointmentOverlap, ex.Conflict);
    }

    [PostgresFact]
    public async Task Update_IntoOverlap_ThrowsAppointmentOverlap()
    {
        await _store.AddAsync(NewAppointment(_p1, _c1, At(2, 10)));
        var other = NewAppointment(_p1, _c1b, At(2, 14));
        await _store.AddAsync(other);

        other.Start = At(2, 10, 20);
        other.End = At(2, 11, 10);
        var ex = await Assert.ThrowsAsync<StoreConflictException>(() => _store.UpdateAsync(other));

        Assert.Equal(StoreConflict.AppointmentOverlap, ex.Conflict);
    }

    [PostgresFact]
    public async Task Add_OverlappingCancelledOrAdjacent_Succeeds()
    {
        var cancelled = NewAppointment(_p1, _c1, At(2, 10));
        cancelled.Status = AppointmentStatus.Cancelled;
        await _store.AddAsync(cancelled);

        await _store.AddAsync(NewAppointment(_p1, _c1b, At(2, 10)));
        await _store.AddAsync(NewAppointment(_p1, _c1, At(2, 10, 50)));
        await _store.AddAsync(NewAppointment(_p2, _c2, At(2, 10)));

        Assert.Equal(3, (await _store.ListAsync(_p1, At(2, 0), At(3, 0))).Count);
    }
}
