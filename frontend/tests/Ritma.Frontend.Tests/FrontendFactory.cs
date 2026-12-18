using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Ritma.Frontend.Proxy;

namespace Ritma.Frontend.Tests;

/// <summary>Frontend'i (varsayılan olarak) "Testing" ortamında, gerçek bir yerel portta (Kestrel) başlatır.</summary>
public class FrontendFactory : WebApplicationFactory<Program>
{
    /// <summary>Bu adreste API yoktur; API gerektirmeyen testler kullanır.</summary>
    public const string UnreachableApi = "http://127.0.0.1:1";

    private readonly string? _apiBaseUrl;
    private readonly TimeSpan? _headerTimeout;
    private readonly ILoggerProvider? _logs;
    private readonly string _environment;

    public FrontendFactory()
        : this(UnreachableApi)
    {
    }

    // xUnit, IClassFixture için tek bir public kurucuya izin verir; bu yüzden internal.
    internal FrontendFactory(string? apiBaseUrl, TimeSpan? headerTimeout = null, ILoggerProvider? logs = null, string environment = "Testing")
    {
        _apiBaseUrl = apiBaseUrl;
        _headerTimeout = headerTimeout;
        _logs = logs;
        _environment = environment;
        UseKestrel(0);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        if (_logs is not null)
        {
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
            // Sağlayıcıya özel kural, appsettings.json'daki log düzeylerinden önce gelir.
            builder.ConfigureServices(services => services.Configure<LoggerFilterOptions>(options =>
                options.Rules.Add(new LoggerFilterRule(_logs.GetType().FullName, null, LogLevel.Trace, null))));
        }

        if (_apiBaseUrl is null)
        {
            return;
        }

        builder.UseSetting("Api:BaseUrl", _apiBaseUrl);
        if (_headerTimeout is { } timeout)
        {
            builder.ConfigureServices(services =>
                services.Replace(ServiceDescriptor.Singleton(new ApiProxyOptions(new Uri(_apiBaseUrl), timeout))));
        }
    }

    /// <summary>Yönlendirmeleri izlemeyen ve çerez saklamayan istemci.</summary>
    public HttpClient NewClient()
    {
        // CreateClient(options) Kestrel'in seçtiği portu kullanmaz; adres sunucu başladıktan sonra alınır.
        StartServer();
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false };
        return new HttpClient(handler) { BaseAddress = ClientOptions.BaseAddress };
    }
}
