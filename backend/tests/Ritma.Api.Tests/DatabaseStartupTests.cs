using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ritma.Core.Data;
using Ritma.Infrastructure.InMemory;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests;

public class DatabaseStartupTests
{
    private const string Category = "Ritma.Database";
    private const string MissingMessage = "Veritabanı bağlantı değeri yok (ConnectionStrings:Ritma); veriler yalnızca bellekte.";

    public static TheoryData<Exception, string> KnownErrors => new()
    {
        { new ArgumentException("postgresql://gizli"), "bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)" },
        { new PostgresException("gizli", "FATAL", "FATAL", "28P01"), "kullanıcı adı ya da parola yanlış" },
        { new PostgresException("gizli", "FATAL", "FATAL", "28000"), "kullanıcı adı ya da parola yanlış" },
        { new PostgresException("gizli", "FATAL", "FATAL", "3D000"), "veritabanı bulunamadı" },
        { new PostgresException("gizli", "ERROR", "ERROR", "42P01"), "veritabanı hatası (kod: 42P01)" },
        { new NpgsqlException("gizli"), "sunucuya ulaşılamadı" },
        { new InvalidOperationException("gizli"), "beklenmeyen hata (InvalidOperationException)" },
    };

    [Theory]
    [MemberData(nameof(KnownErrors))]
    public void Describe_MapsKnownErrors(Exception error, string expected)
    {
        var result = DatabaseErrors.Describe(error);

        Assert.Equal(expected, result);
        Assert.DoesNotContain("gizli", result);
    }

    [Fact]
    public void Startup_NoConnectionString_LogsMissing()
    {
        var logs = new LogCapture();
        using var factory = new DatabaseFactory(null, logs);
        factory.CreateClient();

        Assert.Contains(logs.Entries, e => e.Category == Category && e.Level == LogLevel.Information && e.Message == MissingMessage);
    }

    [Fact]
    public void Startup_EmptyConnectionString_LogsMissing()
    {
        var logs = new LogCapture();
        using var factory = new DatabaseFactory("", logs);
        factory.CreateClient();

        Assert.Contains(logs.Entries, e => e.Category == Category && e.Message == MissingMessage);
        Assert.DoesNotContain(logs.Entries, e => e.Category == Category && e.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("Host=gizli-sunucu.invalid;Username=gizli-kullanici;Password=gizli-parola;Timeout=5",
        "Veritabanına bağlanılamadı: sunucuya ulaşılamadı")]
    [InlineData("postgresql://gizli-kullanici:gizli-parola@gizli-sunucu.invalid/ritma",
        "Veritabanına bağlanılamadı: bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)")]
    public void Startup_BadConnectionString_StopsWithoutLeakingSecrets(string connectionString, string expected)
    {
        var logs = new LogCapture();
        using var factory = new DatabaseFactory(connectionString, logs);

        var thrown = Record.Exception(() => factory.CreateClient());

        var failure = FindStartupFailure(thrown);
        Assert.Equal(expected, failure.Message);
        Assert.Null(failure.InnerException);
        Assert.Contains(logs.Entries, e => e.Category == Category && e.Level == LogLevel.Error && e.Message == expected);
        Assert.DoesNotContain(logs.Entries, e => e.Message.Contains("gizli", StringComparison.OrdinalIgnoreCase));
        for (var ex = thrown; ex is not null; ex = ex.InnerException)
        {
            Assert.DoesNotContain("gizli", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void NoConnectionString_UsesInMemoryStores()
    {
        using var factory = new DatabaseFactory(null, new LogCapture());

        var store = factory.Services.GetRequiredService<IProviderStore>();

        Assert.IsType<InMemoryProviderStore>(store);
    }

    private static DatabaseStartupException FindStartupFailure(Exception? thrown)
    {
        for (var ex = thrown; ex is not null; ex = ex.InnerException)
        {
            if (ex is DatabaseStartupException failure)
            {
                return failure;
            }

            if (ex is AggregateException aggregate && aggregate.InnerExceptions.OfType<DatabaseStartupException>().FirstOrDefault() is { } inner)
            {
                return inner;
            }
        }

        throw new Xunit.Sdk.XunitException($"API açılışı DatabaseStartupException ile durmadı: {thrown?.GetType().Name ?? "istisna yok"}");
    }

    private sealed class DatabaseFactory(string? connectionString, LogCapture logs) : RitmaFactory
    {
        protected override string DatabaseConnectionString => connectionString ?? "";

        // Bu testlerin adresleri çözülemez ya da biçimi bozuktur; gerçek bir veritabanına ulaşılamaz.
        protected override bool UsesUnreachableDatabase => true;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureLogging(l => l.AddProvider(logs));
        }
    }
}
