using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ritma.Frontend.Tests;

/// <summary>Ritma.Api yerine geçen, gerçek bir yerel portta çalışan sahte API.</summary>
public sealed class FakeApi : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeApi(WebApplication app) => _app = app;

    public string BaseUrl => _app.Urls.Single();

    public static async Task<FakeApi> StartAsync(RequestDelegate handler)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        app.Run(handler);
        await app.StartAsync();
        return new FakeApi(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
