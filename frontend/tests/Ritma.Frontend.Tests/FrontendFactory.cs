using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ritma.Frontend.Tests;

/// <summary>Frontend'i "Testing" ortamında, gerçek bir yerel portta (Kestrel) başlatır.</summary>
public class FrontendFactory : WebApplicationFactory<Program>
{
    public FrontendFactory() => UseKestrel(0);

    protected virtual string? ApiBaseUrl => "http://127.0.0.1:1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        if (!string.IsNullOrEmpty(ApiBaseUrl))
        {
            builder.UseSetting("Api:BaseUrl", ApiBaseUrl);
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
