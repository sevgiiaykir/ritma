using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Açılışta veritabanına bağlanır ve şema betiklerini çalıştırır. Bağlantı değeri verildiği hâlde bu
/// başarısız olursa nedeni loglar ve <see cref="DatabaseStartupException"/> fırlatır: veriler sessizce belleğe düşmez.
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

            var repaired = await ClientNameRepair.RunAsync(dataSource, ct);
            if (repaired > 0)
            {
                logger.LogInformation("{Count} müşterinin arama adı yeniden hesaplandı.", repaired);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // İstisna nesnesi loga ve yeni istisnaya verilmez: mesajı ve yığını gizli değer içerebilir.
            var failure = new DatabaseStartupException(DatabaseErrors.Describe(ex));
            logger.LogError("{Message}", failure.Message);
            throw failure;
        }
    }
}

/// <summary>
/// AddRitmaPostgres çağrıldıysa kayıtlıdır. Veri kaynağını çözümlemeden (ve olası biçim hatasını
/// tetiklemeden) bağlantı değerinin verilip verilmediğini söyler.
/// </summary>
public sealed class PostgresMarker;
