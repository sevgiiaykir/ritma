using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Infrastructure.InMemory;

namespace Ritma.Api.Tests;

/// <summary>Çalışma sırasında oluşan veritabanı hatası 503 ve sabit mesaja döner; gizli değer yanıta ya da loga düşmez.</summary>
public class RuntimeDatabaseErrorTests
{
    private const string Secret = "Host=gizli-sunucu.neon.tech;Username=gizli_kullanici;Password=gizli-parola";

    [Fact]
    public async Task DbExceptionDuringRequest_Returns503Turkish_WithoutLeakingDetails()
    {
        var logs = new LogCapture();
        using var factory = new FailingFactory(logs);
        var provider = await factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var response = await provider.GetAsync("/api/clients?query=gizli-arama");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Şu anda işleminizi tamamlayamıyoruz", (await response.ReadJsonAsync()).GetProperty("title").GetString());
        Assert.DoesNotContain("gizli", text);

        var dbLog = Assert.Single(logs.Entries, e => e.Category == "Ritma.Database" && e.Level == LogLevel.Error);
        Assert.Contains("GET", dbLog.Message);
        Assert.All(logs.Entries, e => Assert.DoesNotContain("gizli", e.Message));
    }

    private sealed class FakeDbException() : DbException(Secret);

    /// <summary>Arama sırasında veritabanı hatası veren depo; diğer işlemler bellekte çalışır.</summary>
    private sealed class FailingClientStore : IClientStore
    {
        private readonly InMemoryClientStore _inner = new();

        public Task AddAsync(Client client) => _inner.AddAsync(client);
        public Task<Client?> FindAsync(Guid providerId, Guid id) => _inner.FindAsync(providerId, id);
        public Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone) => _inner.ListByPhoneAsync(providerId, normalizedPhone);
        public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit) => throw new FakeDbException();
        public Task UpdateAsync(Client client) => _inner.UpdateAsync(client);
    }

    /// <summary>Development: yerleşik hata sayfası da devrede olduğu hâlde ayrıntı görünmemeli.</summary>
    private sealed class FailingFactory(LogCapture logs) : RitmaFactory
    {
        protected override string Environment => "Development";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureLogging(l => l.AddProvider(logs));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IClientStore>();
                services.AddSingleton<IClientStore, FailingClientStore>();
            });
        }
    }
}
