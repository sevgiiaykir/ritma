using Npgsql;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Infrastructure.InMemory;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

[Collection("Postgres")]
public sealed class PostgresClientStoreTests : IAsyncLifetime
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private NpgsqlDataSource _dataSource = null!;
    private PostgresClientStore _store = null!;
    private Guid _p1;
    private Guid _p2;

    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is not null)
        {
            return;
        }

        _dataSource = await TestDatabase.ResetAsync();
        _store = new PostgresClientStore(_dataSource);
        _p1 = await AddProviderAsync(_dataSource, "p1");
        _p2 = await AddProviderAsync(_dataSource, "p2");
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }
    }

    internal static async Task<Guid> AddProviderAsync(NpgsqlDataSource dataSource, string slug)
    {
        var provider = PostgresProviderStoreTests.NewProvider(email: $"{slug}@test.tr", slug: slug);
        await new PostgresProviderStore(dataSource).AddAsync(provider);
        return provider.Id;
    }

    internal static Client NewClient(Guid provider, string name, string phone) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = provider,
        FullName = name,
        Phone = phone,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, Tr),
    };

    [PostgresFact]
    public async Task Search_FoldsTurkishAndMatchesPhoneDigits()
    {
        await _store.AddAsync(NewClient(_p1, "Şule Çelik", "+905321234567"));
        await _store.AddAsync(NewClient(_p1, "Ali Veli", "+905559876543"));
        await _store.AddAsync(NewClient(_p2, "Şule Başka", "+905321234567"));

        var byName = await _store.SearchAsync(_p1, "sule", 50);
        var byPhone = await _store.SearchAsync(_p1, "532 123", 50);
        var all = await _store.SearchAsync(_p1, null, 50);

        Assert.Equal("Şule Çelik", Assert.Single(byName).FullName);
        Assert.Equal("Şule Çelik", Assert.Single(byPhone).FullName);
        Assert.Equal(["Ali Veli", "Şule Çelik"], all.Select(c => c.FullName));
    }

    [PostgresFact]
    public async Task Search_OrdersByFoldedNameOrdinal_AndAppliesLimit()
    {
        var memory = new InMemoryClientStore();
        foreach (var name in new[] { "Zeki", "Can", "Çağla" })
        {
            var client = NewClient(_p1, name, "+90532" + Random.Shared.Next(1000000, 9999999));
            await _store.AddAsync(client);
            await memory.AddAsync(client);
        }

        var all = await _store.SearchAsync(_p1, "", 50);
        var limited = await _store.SearchAsync(_p1, "", 2);

        Assert.Equal(["Çağla", "Can", "Zeki"], all.Select(c => c.FullName));
        Assert.Equal((await memory.SearchAsync(_p1, "", 50)).Select(c => c.Id), all.Select(c => c.Id));
        Assert.Equal(["Çağla", "Can"], limited.Select(c => c.FullName));
    }

    [PostgresFact]
    public async Task Search_TreatsLikeWildcardsLiterally()
    {
        await _store.AddAsync(NewClient(_p1, "Ali_Veli", "+905551110001"));
        await _store.AddAsync(NewClient(_p1, "AliXVeli", "+905551110002"));

        var underscore = await _store.SearchAsync(_p1, "ali_v", 50);
        var percent = await _store.SearchAsync(_p1, "%", 50);
        var backslash = await _store.SearchAsync(_p1, "\\", 50);

        Assert.Equal("Ali_Veli", Assert.Single(underscore).FullName);
        Assert.Empty(percent);
        Assert.Empty(backslash);
    }

    [PostgresFact]
    public async Task Find_OtherProvider_ReturnsNull()
    {
        var client = NewClient(_p1, "Şule Çelik", "+905321234567");
        await _store.AddAsync(client);

        Assert.NotNull(await _store.FindAsync(_p1, client.Id));
        Assert.Null(await _store.FindAsync(_p2, client.Id));
    }

    [PostgresFact]
    public async Task ListByPhone_ScopedToProvider_ReturnsAllSharingClients()
    {
        var first = NewClient(_p1, "Şule Çelik", "+905321234567");
        var second = NewClient(_p1, "Can Çelik", "+905321234567");
        second.CreatedAt = first.CreatedAt.AddMinutes(1);
        await _store.AddAsync(first);
        await _store.AddAsync(second);

        Assert.Equal([first.Id, second.Id], (await _store.ListByPhoneAsync(_p1, "+905321234567")).Select(c => c.Id));
        Assert.Empty(await _store.ListByPhoneAsync(_p2, "+905321234567"));
    }

    [PostgresFact]
    public async Task Update_ChangesFoldedName()
    {
        var client = NewClient(_p1, "Şule", "+905321234567");
        await _store.AddAsync(client);

        client.FullName = "Gül";
        await _store.UpdateAsync(client);

        Assert.Single(await _store.SearchAsync(_p1, "gul", 50));
        Assert.Empty(await _store.SearchAsync(_p1, "sule", 50));
        Assert.Equal("Gül", (await _store.FindAsync(_p1, client.Id))?.FullName);
    }

    [PostgresFact]
    public async Task Update_UnknownId_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.UpdateAsync(NewClient(_p1, "Yok", "+905550000000")));
    }

    [PostgresFact]
    public async Task RoundTrip_NullableFields()
    {
        var empty = NewClient(_p1, "Boş Alanlar", "+905551112233");
        var full = NewClient(_p1, "Dolu Alanlar", "+905551112244");
        full.Email = "dolu@test.tr";
        full.BirthDate = new DateOnly(1990, 5, 1);
        full.Gender = Gender.Female;
        await _store.AddAsync(empty);
        await _store.AddAsync(full);

        var readEmpty = (await _store.FindAsync(_p1, empty.Id))!;
        var readFull = (await _store.FindAsync(_p1, full.Id))!;

        Assert.Null(readEmpty.Email);
        Assert.Null(readEmpty.BirthDate);
        Assert.Null(readEmpty.Gender);
        Assert.Equal("dolu@test.tr", readFull.Email);
        Assert.Equal(new DateOnly(1990, 5, 1), readFull.BirthDate);
        Assert.Equal(Gender.Female, readFull.Gender);
        Assert.Equal(full.CreatedAt, readFull.CreatedAt);
        Assert.Equal(Tr, readFull.CreatedAt.Offset);
        Assert.Equal(_p1, readFull.ProviderId);
    }

    [PostgresFact]
    public async Task Add_SamePhoneAndFoldedNameSameProvider_ThrowsClientPhone_OthersAllowed()
    {
        await _store.AddAsync(NewClient(_p1, "Ayşe Yılmaz", "+905321234567"));
        await _store.AddAsync(NewClient(_p1, "Ali Yılmaz", "+905321234567"));
        await _store.AddAsync(NewClient(_p2, "Ayşe Yılmaz", "+905321234567"));

        var ex = await Assert.ThrowsAsync<StoreConflictException>(
            () => _store.AddAsync(NewClient(_p1, "  AYŞE   yılmaz ", "+905321234567")));

        Assert.Equal(StoreConflict.ClientPhone, ex.Conflict);
        Assert.Equal(2, (await _store.ListByPhoneAsync(_p1, "+905321234567")).Count);
    }

    [PostgresFact]
    public async Task Update_ToSamePhoneAndNameOfAnother_ThrowsClientPhone()
    {
        await _store.AddAsync(NewClient(_p1, "Ayşe", "+905321234567"));
        var other = NewClient(_p1, "Ali", "+905321234567");
        await _store.AddAsync(other);

        other.FullName = "ayşe";
        var ex = await Assert.ThrowsAsync<StoreConflictException>(() => _store.UpdateAsync(other));

        Assert.Equal(StoreConflict.ClientPhone, ex.Conflict);
    }

    [PostgresFact]
    public async Task NameRepair_FillsEmptyFoldedNames_AndSearchFindsThem()
    {
        var legacy = NewClient(_p1, "Şule  Çelik", "+905321234567");
        await _store.AddAsync(legacy);
        await using (var blank = _dataSource.CreateCommand("UPDATE clients SET full_name_folded = '' WHERE id = $1"))
        {
            blank.Parameters.Add(new NpgsqlParameter { Value = legacy.Id });
            await blank.ExecuteNonQueryAsync();
        }

        Assert.Empty(await _store.SearchAsync(_p1, "sule", 50));
        Assert.Equal(1, await ClientNameRepair.RunAsync(_dataSource));
        Assert.Equal(0, await ClientNameRepair.RunAsync(_dataSource));

        Assert.Single(await _store.SearchAsync(_p1, "sule celik", 50));
    }
}
