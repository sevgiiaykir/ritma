using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Ritma.Api.Tests.Postgres;
using Ritma.Infrastructure.Postgres;
using Ritma.Tests;

namespace Ritma.Api.Tests;

/// <summary>Test sunucusu: "Testing" ortamı, sabit saat ve gevşek istek sınırı.</summary>
public class RitmaFactory : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(3));

    public FakeTimeProvider Clock { get; } = new(DefaultNow);

    protected virtual string Environment => "Testing";

    protected virtual int PermitPerMinute => 1000;

    /// <summary>Boşsa ayar hiç verilmez.</summary>
    protected virtual string? FrontendBaseUrl => "https://frontend.test/";

    /// <summary>
    /// Test sunucusunun kullanacağı veritabanı; boş değer bellek modudur. Her zaman açıkça verilir, böylece
    /// Development ortamındaki gizli değer dosyası ya da bir ortam değişkeni seçimi değiştiremez.
    /// Boş değilse onaylı test veritabanı olmalıdır (<see cref="TestDatabase.ConnectionString"/>).
    /// </summary>
    protected virtual string DatabaseConnectionString => "";

    /// <summary>
    /// Yalnızca açılış hatalarını deneyen testler için: adres çözülemez (".invalid") ya da biçimi bozuktur,
    /// gerçek bir veritabanına ulaşılamaz. Onay denetimini atlar, bellek denetimini atlamaz.
    /// </summary>
    protected virtual bool UsesUnreachableDatabase => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        builder.UseSetting("ConnectionStrings:Ritma", DatabaseConnectionString);
        builder.UseSetting("RateLimiting:PermitPerMinute", PermitPerMinute.ToString());
        if (!string.IsNullOrEmpty(FrontendBaseUrl))
        {
            builder.UseSetting("Frontend:BaseUrl", FrontendBaseUrl);
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            EnforceDatabaseChoice(services);
        });
    }

    /// <summary>
    /// Güvenlik kuralı: uygulamanın kaydettiği veritabanı, yapılandırma nereden gelirse gelsin, ancak bu sınıfın
    /// açıkça verdiği onaylı değerle kurulabilir. Uygulama kayıtlarından sonra ve açılış (bağlantı, şema, demo)
    /// başlamadan önce çalışır; kural bozulursa hiçbir bağlantı açılmadan test durur.
    /// </summary>
    private void EnforceDatabaseChoice(IServiceCollection services)
    {
        if (!services.Any(d => d.ServiceType == typeof(PostgresMarker)))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DatabaseConnectionString))
        {
            throw new TestDatabaseRefusedException(
                "Test sunucusu bellek modunda olmalıydı ama bir veritabanı bağlantısı ayarlandı; test durduruldu.");
        }

        var allowed = UsesUnreachableDatabase
            ? IsUnreachable(DatabaseConnectionString)
            : IsApprovedTestDatabase(DatabaseConnectionString);
        if (!allowed)
        {
            throw new TestDatabaseRefusedException(
                "Test sunucusu onaylı test veritabanı dışında bir veritabanına bağlanamaz; test durduruldu.");
        }

        // Veri kaynağı yapılandırmadan değil, bu sınıfın verdiği değerden kurulur.
        var approved = DatabaseConnectionString;
        services.RemoveAll<NpgsqlDataSource>();
        services.AddSingleton(_ => NpgsqlDataSource.Create(approved));
    }

    private static bool IsApprovedTestDatabase(string value)
    {
        try
        {
            return string.Equals(value, TestDatabase.ConnectionString, StringComparison.Ordinal);
        }
        catch (InvalidOperationException)
        {
            // Test veritabanı yok ya da geliştirme veritabanıyla aynı: hiçbir değer onaylı değildir.
            return false;
        }
    }

    /// <summary>Biçimi okunamayan ya da adresi ".invalid" ile biten (DNS'te asla çözülmeyen) değerler.</summary>
    private static bool IsUnreachable(string value)
    {
        try
        {
            var host = new NpgsqlConnectionStringBuilder(value).Host;
            return host is not null && host.TrimEnd('.').EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)
                && !host.Contains(',');
        }
        catch (ArgumentException)
        {
            return true;
        }
    }
}
