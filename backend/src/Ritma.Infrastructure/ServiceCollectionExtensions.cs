using Microsoft.Extensions.DependencyInjection;
using Ritma.Core.Data;
using Ritma.Infrastructure.InMemory;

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
}
