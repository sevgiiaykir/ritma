using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Services;
using Ritma.Infrastructure.InMemory;
using Ritma.Tests;

namespace Ritma.Core.Tests.Services;

/// <summary>Gerçek bellek içi depolar ve sabit saatle servis kurulumu.</summary>
public abstract class ServiceTestBase
{
    protected static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, Tr));
    protected InMemoryProviderStore Providers { get; } = new();
    protected InMemoryClientStore Clients { get; } = new();
    protected InMemoryAppointmentStore Appointments { get; } = new();
    protected InMemoryProviderLock Locks { get; } = new();
    protected IPasswordHasher Hasher { get; } = new PrefixHasher();

    protected ProviderService ProviderService => new(Providers, Hasher, Clock);

    protected static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Tr);

    protected async Task<Provider> RegisterAsync(string email = "ayse@test.tr", string name = "Ayşe Yılmaz")
    {
        var result = await ProviderService.RegisterAsync(email, "parola123", name);
        Assert.True(result.IsSuccess, result.Error?.Title);
        return result.Value!;
    }

    private sealed class PrefixHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;

        public bool Verify(string hash, string password) => hash == "hashed:" + password;
    }
}
