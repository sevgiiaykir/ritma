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
    /// Verileri PostgreSQL'de tutan depoları kaydeder. Veri kaynağı ilk kullanımda oluşturulur; böylece biçimi
    /// bozuk bir bağlantı değeri DatabaseStartup tarafından yakalanıp Türkçe nedeniyle bildirilir.
    /// Kilit süreç içidir (tek API sunucusu); çakışan kayıtları veritabanı kuralı da reddeder.
    /// </summary>
    public static IServiceCollection AddRitmaPostgres(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton<PostgresMarker>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<IProviderStore, PostgresProviderStore>();
        services.AddSingleton<IClientStore, PostgresClientStore>();
        services.AddSingleton<IAppointmentStore, PostgresAppointmentStore>();
        services.AddSingleton<IProviderLock, InMemoryProviderLock>();
        return services;
    }
}
