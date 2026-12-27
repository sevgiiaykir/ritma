using Npgsql;
using Ritma.Core.Data;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// 003_client_phone_name, 002'ye kadar kurulmuş ve içinde veri olan bir veritabanında çalışır: satırlar korunur,
/// sadeleştirilmiş adlardaki boşluklar düzenlenir, tekillik telefon + ad kuralına geçer, yeni sütunlar boş kalır.
/// </summary>
[Collection("Postgres")]
public sealed class Migration003Tests
{
    private static readonly Guid P1 = Guid.NewGuid();
    private static readonly Guid P2 = Guid.NewGuid();
    private static readonly Guid SpacedClient = Guid.NewGuid();
    private static readonly Guid LegacyClient = Guid.NewGuid();
    private static readonly Guid OtherProviderClient = Guid.NewGuid();
    private static readonly Guid LinkAppointment = Guid.NewGuid();

    [PostgresFact]
    public async Task Apply003_OnExistingData_KeepsRows_AndSwitchesUniqueness()
    {
        await using var db = await TestDatabase.ResetAsync(TestDatabase.ConnectionString, lastScript: "002_client_search");
        await SeedLegacyDataAsync(db);

        var applied = await SchemaMigrator.ApplyAsync(db, SchemaScripts.Load());

        // 003 ve ondan sonra gelen 004 uygulanır.
        Assert.Equal(2, applied);
        Assert.Equal(3L, await ScalarAsync(db, "SELECT count(*) FROM clients"));
        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM appointments"));
        Assert.Equal("Şule  Çelik|+905321234567|sule@test.tr|1990-05-01|Female|sule celik",
            await ScalarAsync(db, $"SELECT concat_ws('|', full_name, phone, email, birth_date, gender, full_name_folded) FROM clients WHERE id = '{SpacedClient}'"));
        Assert.Equal("", await ScalarAsync(db, $"SELECT full_name_folded FROM clients WHERE id = '{LegacyClient}'"));
        Assert.Equal($"{SpacedClient}|BookingLink|Scheduled|t|t",
            await ScalarAsync(db, $"SELECT concat_ws('|', client_id, source, status, booked_name IS NULL, booked_email IS NULL) FROM appointments WHERE id = '{LinkAppointment}'"));
        Assert.Equal(0L, await ScalarAsync(db, "SELECT count(*) FROM pg_constraint WHERE conname = 'clients_provider_id_phone_key'"));
        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM pg_indexes WHERE indexname = 'clients_provider_phone_name_key'"));

        // Açılıştaki onarım boş kalmış adı doldurur; diğer satırlara dokunmaz.
        Assert.Equal(1, await ClientNameRepair.RunAsync(db));
        Assert.Equal("ali veli", await ScalarAsync(db, $"SELECT full_name_folded FROM clients WHERE id = '{LegacyClient}'"));

        // Yeni kural: aynı telefonla farklı ad eklenebilir, aynı telefon + ad eklenemez.
        var store = new PostgresClientStore(db);
        await store.AddAsync(PostgresClientStoreTests.NewClient(P1, "Can Çelik", "+905321234567"));
        var ex = await Assert.ThrowsAsync<StoreConflictException>(
            () => store.AddAsync(PostgresClientStoreTests.NewClient(P1, "şule çelik", "+905321234567")));
        Assert.Equal(StoreConflict.ClientPhone, ex.Conflict);
    }

    private static async Task SeedLegacyDataAsync(NpgsqlDataSource db)
    {
        foreach (var (id, slug) in new[] { (P1, "eski-1"), (P2, "eski-2") })
        {
            await ExecuteAsync(db,
                $"INSERT INTO providers VALUES ('{id}', '{slug}@test.tr', 'Eski', 'x', '{slug}', 50, '{{}}', now())");
        }

        await ExecuteAsync(db, $"""
            INSERT INTO clients (id, provider_id, full_name, phone, email, birth_date, gender, created_at, full_name_folded) VALUES
              ('{SpacedClient}', '{P1}', 'Şule  Çelik', '+905321234567', 'sule@test.tr', '1990-05-01', 'Female', now(), 'sule  celik'),
              ('{LegacyClient}', '{P1}', 'Ali Veli', '+905329999999', NULL, NULL, NULL, now(), ''),
              ('{OtherProviderClient}', '{P2}', 'Şule Çelik', '+905321234567', NULL, NULL, NULL, now(), 'sule celik')
            """);
        await ExecuteAsync(db, $"""
            INSERT INTO appointments (id, provider_id, client_id, start_at, end_at, status, source, cancel_token, created_at)
            VALUES ('{LinkAppointment}', '{P1}', '{SpacedClient}', '2026-12-02 06:00+00', '2026-12-02 06:50+00',
                    'Scheduled', 'BookingLink', 'eski-anahtar', now())
            """);
    }

    private static async Task ExecuteAsync(NpgsqlDataSource db, string sql)
    {
        await using var command = db.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(NpgsqlDataSource db, string sql)
    {
        await using var command = db.CreateCommand(sql);
        return await command.ExecuteScalarAsync();
    }
}
