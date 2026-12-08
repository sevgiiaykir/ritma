using Npgsql;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// İşaret tablosu olmayan bir veritabanında testler hiçbir tabloyu silmez. İşaretsiz veritabanını taklit
/// etmek için işaret kısa süre başka bir ada taşınır ve her durumda geri alınır. Geri alma başarısız olsa bile
/// sonuç güvenli taraftadır: işaret yokken testler tablo silmeyi reddeder.
/// </summary>
[Collection("Postgres")]
public sealed class TestDatabaseMarkerTests
{
    private const string Hidden = "ritma_test_database_marker_hidden";

    [PostgresFact]
    public async Task UnmarkedDatabase_RefusesAndDropsNothing()
    {
        await using var marked = await TestDatabase.ResetAsync();
        await ExecuteAsync(marked, $"ALTER TABLE public.{TestDatabase.MarkerTable} RENAME TO {Hidden}");
        try
        {
            var refused = await Assert.ThrowsAsync<TestDatabaseRefusedException>(() => TestDatabase.ResetAsync());

            Assert.Contains("işaretli değil", refused.Message);
            Assert.True(await ExistsAsync(marked, "public.providers"));
            Assert.True(await ExistsAsync(marked, "public.schema_migrations"));
        }
        finally
        {
            await ExecuteAsync(marked, $"ALTER TABLE public.{Hidden} RENAME TO {TestDatabase.MarkerTable}");
        }
    }

    [PostgresFact]
    public async Task Reset_NeverDropsTheMarker()
    {
        await using var first = await TestDatabase.ResetAsync();
        await using var second = await TestDatabase.ResetAsync();

        Assert.True(await ExistsAsync(second, $"public.{TestDatabase.MarkerTable}"));
    }

    private static async Task ExecuteAsync(NpgsqlDataSource dataSource, string sql)
    {
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<bool> ExistsAsync(NpgsqlDataSource dataSource, string table)
    {
        await using var command = dataSource.CreateCommand($"SELECT to_regclass('{table}') IS NOT NULL");
        return await command.ExecuteScalarAsync() is true;
    }
}
