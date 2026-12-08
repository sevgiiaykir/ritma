using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ritma.Api.Tests.Postgres;

/// <summary>Development ortamı, veriler test veritabanında; isteğe bağlı olarak demo sıfırlama bayrağıyla.</summary>
public class PostgresDevelopmentFactory(bool resetDemo = false, LogCapture? logs = null) : PostgresFactory
{
    protected override string Environment => "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        if (resetDemo)
        {
            builder.UseSetting("Demo:ResetData", "true");
        }

        if (logs is not null)
        {
            builder.ConfigureLogging(l => l.AddProvider(logs));
        }
    }
}

[Collection("Postgres")]
public sealed class PostgresDemoTests : IAsyncLifetime
{
    private const string ResetRefusal = "Demo verisi yalnızca Development ortamında ve veritabanı bağlantısıyla sıfırlanabilir.";

    private NpgsqlDataSource? _dataSource;

    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is null)
        {
            _dataSource = await TestDatabase.ResetAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }
    }

    private static async Task<HttpClient> LoginDemoAsync(RitmaFactory factory)
    {
        var http = factory.NewClient();
        var login = await http.PostJsonAsync("/api/auth/login", new { email = "demo@ritma.local", password = "demo1234" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return http;
    }

    private static async Task<string> ProviderIdAsync(HttpClient http) =>
        (await (await http.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("id").GetString()!;

    private static async Task<List<string>> ClientNamesAsync(HttpClient http) =>
        (await (await http.GetAsync("/api/clients")).ReadJsonAsync()).EnumerateArray()
            .Select(c => c.GetProperty("fullName").GetString()!).ToList();

    private static Task AddClientAsync(HttpClient http, string name, string phone) =>
        http.PostJsonAsync("/api/clients", new { fullName = name, birthDate = "1990-05-01", gender = "Female", phone });

    [PostgresFact]
    public async Task Seed_NoDemo_CreatesAccount()
    {
        using var factory = new PostgresDevelopmentFactory();

        var http = await LoginDemoAsync(factory);

        Assert.Equal(8, (await ClientNamesAsync(http)).Count);
    }

    [PostgresFact]
    public async Task Seed_ExistingDemo_LeavesDataUntouched()
    {
        string providerId;
        using (var first = new PostgresDevelopmentFactory())
        {
            var http = await LoginDemoAsync(first);
            providerId = await ProviderIdAsync(http);
            await AddClientAsync(http, "Test Kişi", "05559990011");
        }

        using var second = new PostgresDevelopmentFactory();
        var again = await LoginDemoAsync(second);
        var names = await ClientNamesAsync(again);

        Assert.Equal(providerId, await ProviderIdAsync(again));
        Assert.Equal(9, names.Count);
        Assert.Contains("Test Kişi", names);
    }

    [PostgresFact]
    public async Task ExistingSession_SurvivesRestart()
    {
        string cookie;
        using (var first = new PostgresDevelopmentFactory())
        {
            var http = first.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var login = await http.PostJsonAsync("/api/auth/login", new { email = "demo@ritma.local", password = "demo1234" });
            cookie = string.Join("; ", login.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
        }

        using var second = new PostgresDevelopmentFactory();
        var again = second.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/clients");
        request.Headers.Add("Cookie", cookie);

        Assert.Equal(HttpStatusCode.OK, (await again.SendAsync(request)).StatusCode);
    }

    [PostgresFact]
    public async Task Reset_RestoresDemoData_KeepsProviderAndOtherAccounts()
    {
        string providerId;
        using (var first = new PostgresDevelopmentFactory())
        {
            var demo = await LoginDemoAsync(first);
            providerId = await ProviderIdAsync(demo);
            await AddClientAsync(demo, "Test Kişi", "05559990011");
            var other = await first.RegisterAsync("baska@test.tr", "Başka Danışman");
            await AddClientAsync(other, "Başkasının Müşterisi", "05559990022");
        }

        var logs = new LogCapture();
        using var reset = new PostgresDevelopmentFactory(resetDemo: true, logs: logs);
        var again = await LoginDemoAsync(reset);
        var names = await ClientNamesAsync(again);
        var otherClient = reset.NewClient();
        await otherClient.PostJsonAsync("/api/auth/login", new { email = "baska@test.tr", password = "parola123" });

        Assert.Equal(providerId, await ProviderIdAsync(again));
        Assert.Equal(8, names.Count);
        Assert.DoesNotContain("Test Kişi", names);
        Assert.Equal(["Başkasının Müşterisi"], await ClientNamesAsync(otherClient));
        Assert.Contains(logs.Entries, e => e.Message == "Demo verisi sıfırlandı: 9 müşteri ve 15 randevu silinip yeniden kuruldu.");
    }

    [PostgresFact]
    public async Task ResetSetting_NotFromCommandLine_IsIgnored()
    {
        using (var first = new PostgresDevelopmentFactory())
        {
            await AddClientAsync(await LoginDemoAsync(first), "Test Kişi", "05559990011");
        }

        // Ortam değişkeni ya da gizli değer dosyası gibi komut satırı dışı bir kaynaktan gelen ayar.
        using var second = new AppConfigurationResetFactory();
        var names = await ClientNamesAsync(await LoginDemoAsync(second));

        Assert.Contains("Test Kişi", names);
        Assert.Equal(9, names.Count);
    }

    [Fact]
    public void Reset_InMemoryMode_StopsStartup()
    {
        using var factory = new ResetFactory("Development");

        var thrown = Record.Exception(() => factory.CreateClient());

        Assert.Equal(ResetRefusal, FindResetRefusal(thrown));
    }

    [PostgresFact]
    public void Reset_NotDevelopment_StopsStartup()
    {
        using var factory = new TestingResetFactory();

        var thrown = Record.Exception(() => factory.CreateClient());

        Assert.Equal(ResetRefusal, FindResetRefusal(thrown));
    }

    private static string FindResetRefusal(Exception? thrown)
    {
        for (var ex = thrown; ex is not null; ex = ex.InnerException)
        {
            if (ex.Message == ResetRefusal)
            {
                return ex.Message;
            }
        }

        return thrown?.Message ?? "istisna yok";
    }

    /// <summary>Bellek modunda (veritabanı yok) sıfırlama bayrağı.</summary>
    private sealed class ResetFactory(string environment) : RitmaFactory
    {
        protected override string Environment => environment;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Demo:ResetData", "true");
        }
    }

    /// <summary>Sıfırlama ayarını komut satırı yerine uygulama yapılandırmasına ekler.</summary>
    private sealed class AppConfigurationResetFactory : PostgresDevelopmentFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Demo:ResetData"] = "true" }));
        }
    }

    /// <summary>Testing ortamında, test veritabanıyla sıfırlama bayrağı.</summary>
    private sealed class TestingResetFactory : PostgresFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Demo:ResetData", "true");
        }
    }
}
