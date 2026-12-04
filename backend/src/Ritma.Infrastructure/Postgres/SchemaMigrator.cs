using Npgsql;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Henüz çalışmamış betikleri sırayla, tek bir işlem içinde çalıştırır ve schema_migrations tablosuna kaydeder.
/// Bir betik başarısız olursa hiçbiri kaydedilmez. Kilit, aynı anda açılan iki API'nin aynı betiği iki kez çalıştırmasını önler.
/// </summary>
public static class SchemaMigrator
{
    private const long LockKey = 727146201;

    public static async Task<int> ApplyAsync(NpgsqlDataSource dataSource, IReadOnlyList<SchemaScript> scripts, CancellationToken ct = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        await ExecuteAsync(connection, transaction, $"SELECT pg_advisory_xact_lock({LockKey})", ct);
        await ExecuteAsync(connection, transaction,
            "CREATE TABLE IF NOT EXISTS schema_migrations (id text PRIMARY KEY, applied_at timestamptz NOT NULL)", ct);

        var applied = new HashSet<string>(StringComparer.Ordinal);
        await using (var select = new NpgsqlCommand("SELECT id FROM schema_migrations", connection, transaction))
        await using (var reader = await select.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                applied.Add(reader.GetString(0));
            }
        }

        var count = 0;
        foreach (var script in scripts.Where(s => !applied.Contains(s.Id)))
        {
            await ExecuteAsync(connection, transaction, script.Sql, ct);
            await using var insert = new NpgsqlCommand(
                "INSERT INTO schema_migrations (id, applied_at) VALUES ($1, now())", connection, transaction);
            insert.Parameters.Add(new NpgsqlParameter { Value = script.Id });
            await insert.ExecuteNonQueryAsync(ct);
            count++;
        }

        await transaction.CommitAsync(ct);
        return count;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(ct);
    }
}
