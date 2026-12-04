using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ritma.Core.Data;
using Ritma.Infrastructure.InMemory;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>Verileri bellekte tutan depoları kaydeder (sunucu yeniden başlayınca silinir).</summary>
    public static IServiceCollection AddRitmaInMemory(this IServiceCollection services)
    {
        services.AddSingleton<IProviderStore, InMemoryProviderStore>();
        services.AddSingleton<IClientStore, InMemoryClientStore>();
        services.AddSingleton<IAppointmentStore, InMemoryAppointmentStore>();
        services.AddSingleton<IProviderLock, InMemoryProviderLock>();
        return services;
    }

    /// <summary>
    /// PostgreSQL veri kaynağını kaydeder. Kaynak ilk kullanımda oluşturulur; böylece biçimi
    /// bozuk bir bağlantı değeri açılışı çökertmez, DatabaseStartup tarafından yakalanır.
    /// </summary>
    public static IServiceCollection AddRitmaPostgres(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<PostgresMarker>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        return services;
    }
}
