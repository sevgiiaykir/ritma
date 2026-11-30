using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Ritma.Frontend.Proxy;

namespace Ritma.Frontend.Tests;

public class ProxyErrorTests
{
    private const string UnreachableTitle =
        "Sunucuya şu an ulaşılamıyor. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin.";

    private const string TimeoutTitle =
        "Sunucu zamanında yanıt vermedi. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin.";

    /// <summary>İlk isteğin yavaşlığı kısa zaman aşımını etkilemesin diye önce bu adrese istek atılır.</summary>
    private const string WarmUpPath = "/api/warm-up";

    private static readonly string ProxyCategory = typeof(ApiProxy).FullName!;
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Unreachable_Returns502_AndPagesStillWork()
    {
        await using var frontend = new FrontendFactory();
        var client = frontend.NewClient();

        await AssertProblem(await client.GetAsync("/api/x"), HttpStatusCode.BadGateway, UnreachableTitle);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/app/login.html")).StatusCode);
    }

    [Fact]
    public async Task PostConnectionLost_Returns502_AndIsSentOnce()
    {
        var calls = 0;
        await using var api = await FakeApi.StartAsync(async context =>
        {
            Interlocked.Increment(ref calls);
            await context.Request.Body.CopyToAsync(Stream.Null);
            context.Abort();
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().PostAsync("/api/x", new StringContent("{}"));

        Assert.Equal(1, calls);
        await AssertProblem(response, HttpStatusCode.BadGateway, UnreachableTitle);
    }

    // Abort bağlantıyı RST ile keser. Bağlantı yanıtsız ama normal (FIN) kapanırsa
    // SocketsHttpHandler gövdesi olmayan istekleri kendiliğinden tekrar gönderebilir.
    [Theory]
    [InlineData("POST", "{}")]
    [InlineData("POST", "")]
    [InlineData("POST", null)]
    [InlineData("PUT", null)]
    [InlineData("DELETE", null)]
    public async Task ConnectionClosedWithoutResponse_Returns502_AndIsSentOnce(string method, string? body)
    {
        var calls = 0;
        using var stop = new CancellationTokenSource();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = CloseWithoutResponse(listener, () => calls++, stop.Token);
        await using var frontend = new FrontendFactory($"http://{listener.LocalEndpoint}");
        var request = new HttpRequestMessage(new HttpMethod(method), "/api/x")
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json"),
        };

        var response = await frontend.NewClient().SendAsync(request).WaitAsync(MaxWait);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server);

        Assert.Equal(1, calls);
        await AssertProblem(response, HttpStatusCode.BadGateway, UnreachableTitle);
    }

    [Fact]
    public async Task PostTimeout_Returns504_AndIsSentOnce()
    {
        var calls = 0;
        await using var api = await FakeApi.StartAsync(async context =>
        {
            if (context.Request.Path == WarmUpPath)
            {
                return;
            }

            Interlocked.Increment(ref calls);
            await context.Request.Body.CopyToAsync(Stream.Null);
            await WaitForAbort(context);
        });
        await using var frontend = new FrontendFactory(api.BaseUrl, ShortTimeout);
        var client = frontend.NewClient();
        await client.GetAsync(WarmUpPath);

        var response = await client.PostAsync("/api/x", new StringContent("{}")).WaitAsync(MaxWait);

        await AssertProblem(response, HttpStatusCode.GatewayTimeout, TimeoutTitle);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SlowBodyAfterHeaders_IsNotTimedOut()
    {
        await using var api = await FakeApi.StartAsync(async context =>
        {
            if (context.Request.Path == WarmUpPath)
            {
                return;
            }

            await context.Response.WriteAsync("ilk ");
            await context.Response.Body.FlushAsync();
            await Task.Delay(ShortTimeout * 2);
            await context.Response.WriteAsync("son");
        });
        await using var frontend = new FrontendFactory(api.BaseUrl, ShortTimeout);
        var client = frontend.NewClient();
        await client.GetAsync(WarmUpPath);

        var response = await client.GetAsync("/api/x");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ilk son", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ClientCancel_CancelsApiRequest()
    {
        var received = NewSignal();
        var aborted = NewSignal();
        var logs = new LogCollector();
        await using var api = await FakeApi.StartAsync(async context =>
        {
            received.SetResult();
            await WaitForAbort(context);
            aborted.SetResult();
        });
        await using (var frontend = new FrontendFactory(api.BaseUrl, logs: logs))
        {
            using var cancel = new CancellationTokenSource();
            var request = frontend.NewClient().GetAsync("/api/x", cancel.Token);
            await received.Task.WaitAsync(MaxWait);

            await cancel.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
            await aborted.Task.WaitAsync(MaxWait);
        }

        // Sunucu kapandığı için istek bitmiş ve bütün loglar yazılmıştır.
        Assert.DoesNotContain(logs.Entries, e => e.Category == ProxyCategory || e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task TruncatedResponse_AbortsClient()
    {
        var firstBytesRead = NewSignal();
        await using var api = await FakeApi.StartAsync(async context =>
        {
            context.Response.ContentLength = 100;
            await context.Response.WriteAsync("12345");
            await context.Response.Body.FlushAsync();
            await firstBytesRead.Task.WaitAsync(MaxWait);
            context.Abort();
        });
        var logs = new LogCollector();
        await using (var frontend = new FrontendFactory(api.BaseUrl, logs: logs))
        {
            using var response = await frontend.NewClient()
                .GetAsync("/api/x", HttpCompletionOption.ResponseHeadersRead).WaitAsync(MaxWait);
            await using var stream = await response.Content.ReadAsStreamAsync();
            var buffer = new byte[1024];
            using var content = new MemoryStream();
            content.Write(buffer, 0, await stream.ReadAsync(buffer));
            firstBytesRead.SetResult();

            await Assert.ThrowsAnyAsync<IOException>(() => stream.CopyToAsync(content).WaitAsync(MaxWait));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("title", Encoding.UTF8.GetString(content.ToArray()));
        }

        Assert.Contains(logs.Entries, e => e.Category == ProxyCategory);
        Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Error && e.Exception is not null);
    }

    [Fact]
    public async Task ConnectionLostBeforeBody_Returns502_WithoutCopiedHeaders()
    {
        await using var api = await FakeApi.StartAsync(async context =>
        {
            context.Response.ContentLength = 100;
            context.Response.Headers.SetCookie = "a=1";
            context.Response.Headers.CacheControl = "max-age=60";
            await context.Response.Body.FlushAsync();
            context.Abort();
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().GetAsync("/api/x");

        await AssertProblem(response, HttpStatusCode.BadGateway, UnreachableTitle);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.False(response.Headers.Contains("Cache-Control"));
    }

    [Theory]
    [InlineData("POST", "POST")]
    [InlineData("GIZLI-METOT", "OTHER")]
    public async Task ErrorLogs_ContainNoRequestData(string method, string loggedMethod)
    {
        var logs = new LogCollector();
        await using (var frontend = new FrontendFactory(FrontendFactory.UnreachableApi, logs: logs))
        {
            var request = new HttpRequestMessage(
                new HttpMethod(method), "/api/public/bookings/GIZLI-TOKEN/cancel?query=GIZLI-AD")
            {
                Content = new StringContent("GIZLI-GOVDE"),
            };
            request.Headers.Add("Cookie", "ritma.auth=GIZLI-CEREZ");

            await frontend.NewClient().SendAsync(request);
        }

        Assert.Contains(logs.Entries, e => e.Category == ProxyCategory && e.Message.Contains(loggedMethod));
        Assert.All(logs.Entries.Where(e => e.Category == ProxyCategory), e =>
            Assert.DoesNotContain("GIZLI", e.Message + e.Values));
        Assert.DoesNotContain(logs.Entries, e => e.Exception is not null);
        Assert.DoesNotContain(logs.Entries, e => e.Category.StartsWith("System.Net.Http.HttpClient"));
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static async Task WaitForAbort(HttpContext context)
    {
        var aborted = NewSignal();
        await using var registration = context.RequestAborted.Register(() => aborted.TrySetResult());
        await aborted.Task.WaitAsync(MaxWait);
    }

    /// <summary>Her bağlantıda isteği sonuna kadar okur, yanıt vermeden bağlantıyı normal (FIN) kapatır.</summary>
    private static async Task CloseWithoutResponse(TcpListener listener, Action onRequest, CancellationToken stop)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(stop);
            using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
            var length = 0;
            while (await reader.ReadLineAsync(stop) is { Length: > 0 } line)
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    length = int.Parse(line["Content-Length:".Length..]);
                }
            }

            // Okunmamış veri kalırsa işletim sistemi FIN yerine RST gönderir.
            if (length > 0)
            {
                await reader.ReadBlockAsync(new char[length], stop);
            }

            onRequest();
            client.Client.Shutdown(SocketShutdown.Send);
        }
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string title)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(title, json.GetProperty("title").GetString());
        Assert.Equal((int)status, json.GetProperty("status").GetInt32());
    }

    private sealed record LogEntry(string Category, LogLevel Level, string Message, string Values, Exception? Exception);

    /// <summary>Bütün kategorilerin loglarını Trace düzeyinden toplar.</summary>
    private sealed class LogCollector : ILoggerProvider
    {
        public ConcurrentQueue<LogEntry> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class Logger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
                    ? string.Join(';', pairs.Select(pair => $"{pair.Key}={pair.Value}"))
                    : "";
                entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), values, exception));
            }
        }
    }
}
