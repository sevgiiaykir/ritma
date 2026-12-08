using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// Güvenlik kuralı: test sunucuları yalnızca onaylı test veritabanına bağlanabilir; değer yoksa ya da
/// geliştirme veritabanıyla aynıysa hiçbir veritabanına bağlanmaz. Bu testler gerçek bir veritabanına
/// bağlanmaz (adresler ".invalid", yani çözülemez); hiçbir değer yazdırılmaz.
/// </summary>
public class DatabaseIsolationTests
{
    private const string Fake = "Host=baska-sunucu.invalid;Database=ritma;Username=u;Password=gizli-parola;Timeout=3";

    [Fact]
    public void AllTestServers_DeriveFromRitmaFactory()
    {
        var servers = typeof(DatabaseIsolationTests).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(WebApplicationFactory<Program>).IsAssignableFrom(t))
            .ToList();

        Assert.NotEmpty(servers);
        Assert.All(servers, t => Assert.True(typeof(RitmaFactory).IsAssignableFrom(t), $"{t.Name} RitmaFactory'den türemeli."));
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Development")]
    public void MemoryServer_WhenConfigurationPointsToADatabase_RefusesToStart(string environment)
    {
        using var factory = new OverriddenFactory(environment);

        var thrown = Record.Exception(() => factory.CreateClient());

        var refusal = FindRefusal(thrown);
        Assert.Equal("Test sunucusu bellek modunda olmalıydı ama bir veritabanı bağlantısı ayarlandı; test durduruldu.", refusal.Message);
        Assert.DoesNotContain("gizli", refusal.Message);
    }

    [Fact]
    public void Server_WithUnapprovedDatabase_RefusesToStart()
    {
        using var factory = new UnapprovedFactory();

        var thrown = Record.Exception(() => factory.CreateClient());

        var refusal = FindRefusal(thrown);
        Assert.Equal("Test sunucusu onaylı test veritabanı dışında bir veritabanına bağlanamaz; test durduruldu.", refusal.Message);
        Assert.DoesNotContain("gizli", refusal.Message);
    }

    [Fact]
    public void UnreachableFlag_WithResolvableHost_RefusesToStart()
    {
        // Ad çözülebilir görünen ama ".invalid" olmayan bir adres; kural bozulursa bağlantı denemesi zaman aşımına düşer.
        using var factory = new FalselyUnreachableFactory();

        var thrown = Record.Exception(() => factory.CreateClient());

        Assert.Equal("Test sunucusu onaylı test veritabanı dışında bir veritabanına bağlanamaz; test durduruldu.", FindRefusal(thrown).Message);
    }

    [Fact]
    public void Require_RefusedOrMissing_ThrowsWithoutConnecting()
    {
        var refused = TestDatabaseSettings.Resolve(Fake, Fake);
        var missing = TestDatabaseSettings.Resolve(null, Fake);
        var ok = TestDatabaseSettings.Resolve(Fake, (string?)null);

        Assert.Equal(refused.Refusal, Assert.Throws<InvalidOperationException>(() => refused.Require()).Message);
        Assert.Equal(missing.SkipReason, Assert.Throws<InvalidOperationException>(() => missing.Require()).Message);
        Assert.Equal(Fake, ok.Require());
    }

    [PostgresFact]
    public void PostgresServer_UsesOnlyTheApprovedTestDatabase()
    {
        using var factory = new PostgresFactory();
        factory.CreateClient();

        var used = new NpgsqlConnectionStringBuilder(factory.Services.GetRequiredService<NpgsqlDataSource>().ConnectionString);
        var approved = new NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString);

        // Değerler yazdırılmaz; yalnızca eşit olup olmadıkları denetlenir.
        Assert.True(used.Host == approved.Host && used.Database == approved.Database && used.Username == approved.Username,
            "Test sunucusu onaylı test veritabanından farklı bir veritabanı kullanıyor.");
    }

    private static Exception FindRefusal(Exception? thrown)
    {
        for (var ex = thrown; ex is not null; ex = ex.InnerException)
        {
            if (ex is TestDatabaseRefusedException)
            {
                return ex;
            }
        }

        throw new Xunit.Sdk.XunitException($"Test sunucusu güvenlik kuralıyla durmadı: {thrown?.GetType().Name ?? "istisna yok"}");
    }

    /// <summary>Bellek modu ister, ama yapılandırma başka bir yoldan (ör. ortam değişkeni) bir veritabanı gösteriyor.</summary>
    private sealed class OverriddenFactory(string environment) : RitmaFactory
    {
        protected override string Environment => environment;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("ConnectionStrings:Ritma", Fake);
        }
    }

    /// <summary>"Ulaşılamaz" diye işaretlenmiş ama ".invalid" olmayan bir adres verir.</summary>
    private sealed class FalselyUnreachableFactory : RitmaFactory
    {
        protected override string DatabaseConnectionString => "Host=127.0.0.1;Port=1;Database=ritma;Username=u;Password=gizli;Timeout=1";

        protected override bool UsesUnreachableDatabase => true;
    }

    /// <summary>Onaylı test veritabanı yerine başka bir veritabanı ister.</summary>
    private sealed class UnapprovedFactory : RitmaFactory
    {
        protected override string DatabaseConnectionString => Fake;
    }
}
