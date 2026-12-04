using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Açılışta veritabanına bağlanmayı dener ve sonucu loglar. Hiçbir zaman fırlatmaz:
/// depolar henüz bellekte olduğu için bağlantı kurulamasa da API açılır.
/// </summary>
public static class DatabaseStartup
{
    public static async Task RunAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        if (services.GetService<PostgresMarker>() is null)
        {
            logger.LogInformation("Veritabanı bağlantı değeri yok (ConnectionStrings:Ritma); veriler yalnızca bellekte.");
            return;
        }

        try
        {
            var dataSource = services.GetRequiredService<NpgsqlDataSource>();
            await using (var command = dataSource.CreateCommand("SELECT 1"))
            {
                await command.ExecuteScalarAsync(ct);
            }

            logger.LogInformation("Veritabanı bağlantısı başarılı.");

            var count = await SchemaMigrator.ApplyAsync(dataSource, SchemaScripts.Load(), ct);
            logger.LogInformation("Veritabanı şeması güncel ({Count} yeni betik çalıştı).", count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // İstisna nesnesi loga verilmez: mesajı ve yığını gizli değer içerebilir.
            logger.LogWarning("Veritabanına bağlanılamadı: {Reason}", DatabaseErrors.Describe(ex));
        }
    }
}

/// <summary>
/// AddRitmaPostgres çağrıldıysa kayıtlıdır. Veri kaynağını çözümlemeden (ve olası biçim hatasını
/// tetiklemeden) bağlantı değerinin verilip verilmediğini söyler.
/// </summary>
public sealed class PostgresMarker;
