using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    /// Her zaman açıkça verilir: boş değer bellek modudur. Böylece Development ortamındaki testler gizli değer
    /// dosyasındaki geliştirme veritabanına asla bağlanmaz. Veritabanı testleri yalnızca test veritabanını verir.
    /// </summary>
    protected virtual string DatabaseConnectionString => "";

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
        });
    }
}
