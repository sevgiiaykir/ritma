using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Infrastructure.InMemory;

namespace Ritma.Core.Tests;

public class InMemoryStoreTests
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);
    private static readonly Guid P1 = Guid.NewGuid();
    private static readonly Guid P2 = Guid.NewGuid();

    private static Client NewClient(Guid provider, string name, string phone) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = provider,
        FullName = name,
        Phone = phone,
    };

    private static Appointment NewAppointment(Guid provider, int day, int hour) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = provider,
        ClientId = Guid.NewGuid(),
        Start = new DateTimeOffset(2026, 12, day, hour, 0, 0, Tr),
        End = new DateTimeOffset(2026, 12, day, hour, 50, 0, Tr),
        CancelToken = Guid.NewGuid().ToString("N"),
    };

    [Fact]
    public async Task ClientSearch_FoldsTurkishAndMatchesPhoneDigits()
    {
        var store = new InMemoryClientStore();
        await store.AddAsync(NewClient(P1, "Şule Çelik", "+905321234567"));
        await store.AddAsync(NewClient(P1, "Ali Veli", "+905559876543"));
        await store.AddAsync(NewClient(P2, "Şule Başka", "+905321234567"));

        var byName = await store.SearchAsync(P1, "sule", 50);
        var byPhone = await store.SearchAsync(P1, "532 123", 50);
        var all = await store.SearchAsync(P1, null, 50);

        Assert.Equal(["Şule Çelik"], byName.Select(c => c.FullName));
        Assert.Equal(["Şule Çelik"], byPhone.Select(c => c.FullName));
        Assert.Equal(["Ali Veli", "Şule Çelik"], all.Select(c => c.FullName));
    }

    [Fact]
    public async Task ClientSearch_RespectsLimit()
    {
        var store = new InMemoryClientStore();
        for (var i = 0; i < 5; i++)
        {
            await store.AddAsync(NewClient(P1, $"Müşteri {i}", $"+90532000000{i}"));
        }

        Assert.Equal(3, (await store.SearchAsync(P1, "", 3)).Count);
    }

    [Fact]
    public async Task ClientFind_OtherProvider_ReturnsNull()
    {
        var store = new InMemoryClientStore();
        var client = NewClient(P1, "Ayşe", "+905321234567");
        await store.AddAsync(client);

        Assert.NotNull(await store.FindAsync(P1, client.Id));
        Assert.Null(await store.FindAsync(P2, client.Id));
        Assert.Single(await store.ListByPhoneAsync(P1, "+905321234567"));
        Assert.Empty(await store.ListByPhoneAsync(P2, "+905321234567"));
    }

    [Fact]
    public async Task ClientAdd_SamePhoneAndFoldedName_Throws_DifferentNameAllowed()
    {
        var store = new InMemoryClientStore();
        await store.AddAsync(NewClient(P1, "Ayşe Yılmaz", "+905321234567"));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(() => store.AddAsync(NewClient(P1, " ayse  YILMAZ ", "+905321234567")));
        await store.AddAsync(NewClient(P1, "Ali Yılmaz", "+905321234567"));
        await store.AddAsync(NewClient(P2, "Ayşe Yılmaz", "+905321234567"));

        Assert.Equal(StoreConflict.ClientPhone, ex.Conflict);
        Assert.Equal(2, (await store.ListByPhoneAsync(P1, "+905321234567")).Count);
    }

    [Fact]
    public async Task ProviderFindByEmail_IsCaseInsensitive()
    {
        var store = new InMemoryProviderStore();
        await store.AddAsync(new Provider { Id = Guid.NewGuid(), Email = "Ayse@Test.tr", Slug = "ayse" });

        Assert.NotNull(await store.FindByEmailAsync("ayse@test.TR"));
        Assert.NotNull(await store.FindBySlugAsync("ayse"));
        Assert.True(await store.SlugExistsAsync("ayse"));
        Assert.False(await store.SlugExistsAsync("baska"));
    }

    [Fact]
    public async Task AppointmentList_FiltersByRangeAndProvider_SortedByStart()
    {
        var store = new InMemoryAppointmentStore();
        var late = NewAppointment(P1, 2, 15);
        var early = NewAppointment(P1, 2, 9);
        await store.AddAsync(late);
        await store.AddAsync(early);
        await store.AddAsync(NewAppointment(P1, 3, 9));
        await store.AddAsync(NewAppointment(P2, 2, 10));

        var list = await store.ListAsync(
            P1,
            new DateTimeOffset(2026, 12, 2, 0, 0, 0, Tr),
            new DateTimeOffset(2026, 12, 3, 0, 0, 0, Tr));

        Assert.Equal([early.Id, late.Id], list.Select(a => a.Id));
        Assert.Same(early, await store.FindByCancelTokenAsync(early.CancelToken));
        Assert.Null(await store.FindAsync(P2, early.Id));
    }

    [Fact]
    public async Task ProviderLock_SerializesSameProvider()
    {
        var locks = new InMemoryProviderLock();

        var first = await locks.AcquireAsync(P1);
        var second = locks.AcquireAsync(P1);
        var other = locks.AcquireAsync(P2);

        Assert.True(other.IsCompleted);
        await Task.Delay(50);
        Assert.False(second.IsCompleted);

        first.Dispose();
        using var acquired = await second.WaitAsync(TimeSpan.FromSeconds(2));
        (await other).Dispose();
    }

    private static Provider NewProvider(string? googleSubject) => new()
    {
        Id = Guid.NewGuid(),
        Email = $"{Guid.NewGuid():N}@test.tr",
        GoogleSubject = googleSubject,
    };

    [Fact]
    public async Task Provider_FindByGoogleSubject_ReturnsOnlyExactMatch()
    {
        var store = new InMemoryProviderStore();
        var provider = NewProvider("g-1");
        await store.AddAsync(provider);
        await store.AddAsync(NewProvider(null));

        Assert.Equal(provider.Id, (await store.FindByGoogleSubjectAsync("g-1"))?.Id);
        Assert.Null(await store.FindByGoogleSubjectAsync("G-1"));
        Assert.Null(await store.FindByGoogleSubjectAsync("g-2"));
    }

    [Fact]
    public async Task Provider_DuplicateGoogleSubject_Throws()
    {
        var store = new InMemoryProviderStore();
        await store.AddAsync(NewProvider(null));
        await store.AddAsync(NewProvider(null));
        await store.AddAsync(NewProvider("g-1"));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(() => store.AddAsync(NewProvider("g-1")));

        Assert.Equal(StoreConflict.ProviderGoogle, ex.Conflict);
    }
}
