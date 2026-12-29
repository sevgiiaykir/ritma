using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Ritma.Api.Assistant;

namespace Ritma.Api.Tests;

/// <summary>Gemini adresinin yerine geçer; gerçek Gemini'ye istek gitmez.</summary>
public sealed class FakeGemini : HttpMessageHandler
{
    private int _requests;

    public int Requests => _requests;
    public HttpMethod? LastMethod { get; private set; }
    public Uri? LastUri { get; private set; }
    public Dictionary<string, string> LastHeaders { get; private set; } = [];
    public string LastBody { get; private set; } = "";

    /// <summary>Modelin yazdığı metin.</summary>
    public string Answer { get; set; } = AnswerJson();

    /// <summary>Doluysa hazır yanıt yerine bu çalışır.</summary>
    public Func<CancellationToken, Task<HttpResponseMessage>>? Override { get; set; }

    public static string AnswerJson(
        bool isAppointment = true, string? clientName = "Ayşe", string? date = "2026-12-02", string? start = "15:00", string? end = null) =>
        JsonSerializer.Serialize(new { isAppointment, clientName, date, start, end });

    /// <summary>Gerçek yanıt gibi: modelin düşünme adımı da olabilir, yalnızca model_output okunur.</summary>
    public static object Envelope(string answer) => new
    {
        id = "etkilesim-1",
        status = "completed",
        steps = new object[]
        {
            new { type = "thought", signature = "imza" },
            new { type = "model_output", content = new[] { new { type = "text", text = answer } } },
        },
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requests);
        LastMethod = request.Method;
        LastUri = request.RequestUri;
        LastHeaders = request.Headers.ToDictionary(h => h.Key, h => string.Join(',', h.Value), StringComparer.OrdinalIgnoreCase);
        LastBody = await request.Content!.ReadAsStringAsync(cancellationToken);
        return Override is { } custom
            ? await custom(cancellationToken)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Envelope(Answer)) };
    }
}

/// <summary>Yazarak randevu açık test sunucusu; izinli hesaplar <see cref="Email"/> ve <see cref="OtherEmail"/>.</summary>
public class GeminiFactory : RitmaFactory
{
    public const string Email = "ayse@test.tr";
    public const string OtherEmail = "mehmet@test.tr";
    public const string ApiKey = "gizli-test-anahtari";

    public FakeGemini Gemini { get; } = new();

    public LogCapture Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Gemini:ApiKey", ApiKey);
        builder.UseSetting("Gemini:AllowedEmails", $"  AYSE@Test.TR , ,{OtherEmail}");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<GeminiHttp>();
            services.AddSingleton(GeminiHttp.Create(Gemini) with { RetryDelay = TimeSpan.Zero });
        });
    }
}
