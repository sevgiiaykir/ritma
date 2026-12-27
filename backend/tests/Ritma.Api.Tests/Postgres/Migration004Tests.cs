using Npgsql;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// 004_google_sign_in, parolalı hesapların bulunduğu bir veritabanında çalışır: hesaplar aynen kalır,
/// hiçbir giriş yöntemi olmayan hesap yazılamaz.
/// </summary>
[Collection("Postgres")]
public sealed class Migration004Tests
{
    [PostgresFact]
    public async Task Apply004_KeepsPasswordAccounts_AndRequiresASignInMethod()
    {
        await using var db = await TestDatabase.ResetAsync(TestDatabase.ConnectionString, lastScript: "003_client_phone_name");
        await ExecuteAsync(db, $"INSERT INTO providers VALUES ('{Guid.NewGuid()}', 'eski@test.tr', 'Eski', 'eski-hash', 'eski', 50, '{{}}', now())");

        var applied = await SchemaMigrator.ApplyAsync(db, SchemaScripts.Load());

        Assert.Equal(1, applied);
        await using var command = db.CreateCommand("SELECT concat_ws('|', email, password_hash, google_subject IS NULL) FROM providers");
        Assert.Equal("eski@test.tr|eski-hash|t", await command.ExecuteScalarAsync());

        var ex = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(db,
            $"INSERT INTO providers VALUES ('{Guid.NewGuid()}', 'yeni@test.tr', 'Yeni', NULL, 'yeni', 50, '{{}}', now(), NULL)"));
        Assert.Equal("23514", ex.SqlState);
    }

    private static async Task ExecuteAsync(NpgsqlDataSource db, string sql)
    {
        await using var command = db.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
