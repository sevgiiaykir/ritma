using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using Ritma.Frontend.Proxy;

namespace Ritma.Frontend.Tests;

public class ProxyTests
{
    [Theory]
    [InlineData("/api/clients?query=%C5%9Fule%26a%2Bb")]
    [InlineData("/api/a%2Fb")]
    [InlineData("/api/%252e%252e/x")]
    [InlineData("/api//evil.test/x")]
    public async Task Target_IsForwardedExactly(string target)
    {
        var targets = new List<string>();
        await using var api = await FakeApi.StartAsync(context =>
        {
            targets.Add(context.Features.Get<IHttpRequestFeature>()!.RawTarget);
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        await frontend.NewClient().GetAsync(target);

        Assert.Equal([target], targets);
    }

    [Theory]
    [InlineData("/apix")]
    [InlineData("/r/api")]
    public async Task NonApiPath_IsNotForwarded(string path)
    {
        var calls = 0;
        await using var api = await FakeApi.StartAsync(_ =>
        {
            calls++;
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        await frontend.NewClient().GetAsync(path);

        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("HEAD")]
    public async Task Method_IsPreserved(string method)
    {
        string? seen = null;
        await using var api = await FakeApi.StartAsync(context =>
        {
            seen = context.Request.Method;
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), "/api/x"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(method, seen);
    }

    [Fact]
    public async Task Post_PreservesBodyStatusAndProblemBody()
    {
        const string requestBody = """{"ad":"Şule"}""";
        const string responseBody = """{"title":"Bu saat dolu.","status":409}""";
        string? seen = null;
        await using var api = await FakeApi.StartAsync(async context =>
        {
            seen = await new StreamReader(context.Request.Body).ReadToEndAsync();
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync(responseBody);
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().PostAsync(
            "/api/x", new StringContent(requestBody, Encoding.UTF8, "application/json"));

        Assert.Equal(requestBody, seen);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", Header(response, "Content-Type"));
        Assert.Equal(responseBody, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ChunkedPost_IsForwarded()
    {
        string? seen = null;
        await using var api = await FakeApi.StartAsync(async context =>
            seen = await new StreamReader(context.Request.Body).ReadToEndAsync());
        await using var frontend = new FrontendFactory(api.BaseUrl);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/x") { Content = new StringContent("parçalı gövde") };
        request.Headers.TransferEncodingChunked = true;

        var response = await frontend.NewClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("parçalı gövde", seen);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    [InlineData(null)]
    public async Task EmptyPost_PreservesContentType(string? contentType)
    {
        var seen = "istek gelmedi";
        await using var api = await FakeApi.StartAsync(context =>
        {
            seen = context.Request.ContentType;
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);
        var content = new ByteArrayContent([]);
        content.Headers.ContentType = contentType is null ? null : new MediaTypeHeaderValue(contentType);

        await frontend.NewClient().PostAsync("/api/x", content);

        Assert.Equal(contentType, seen);
    }

    [Fact]
    public async Task NoContent_IsForwarded()
    {
        await using var api = await FakeApi.StartAsync(context =>
        {
            context.Response.StatusCode = StatusCodes.Status204NoContent;
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().GetAsync("/api/x");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task OnlyAllowedHeaders_AreForwarded()
    {
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var allowed = new Dictionary<string, string>
        {
            ["Content-Type"] = "application/json; charset=utf-8",
            ["Cache-Control"] = "no-cache,no-store",
            ["Pragma"] = "no-cache",
            ["Expires"] = "-1",
            ["Retry-After"] = "60",
            ["Allow"] = "GET, POST",
        };
        await using var api = await FakeApi.StartAsync(async context =>
        {
            foreach (var (name, value) in context.Request.Headers)
            {
                seen[name] = value.ToString();
            }

            foreach (var (name, value) in allowed)
            {
                context.Response.Headers[name] = value;
            }

            context.Response.Headers["X-Internal"] = "gizli";
            context.Response.Headers.Location = "http://api.internal/";
            await context.Response.WriteAsync("{}");
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/x");
        foreach (var (name, value) in new (string, string)[]
        {
            ("Accept", "application/json"),
            ("Cookie", "ritma.auth=abc; tema=koyu"),
            ("Authorization", "Bearer x"),
            ("Forwarded", "for=1.2.3.4"),
            ("X-Test", "1"),
            ("X-Forwarded-Host", "evil.test"),
            ("traceparent", "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01"),
            ("baggage", "gizli=1"),
        })
        {
            Assert.True(request.Headers.TryAddWithoutValidation(name, value));
        }

        var response = await frontend.NewClient().SendAsync(request);

        Assert.Equal(
            ["Accept", "Cookie", "Host", "X-Forwarded-For", "X-Forwarded-Proto"],
            seen.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("application/json", seen["Accept"]);
        Assert.Equal("ritma.auth=abc; tema=koyu", seen["Cookie"]);
        Assert.Equal(new Uri(api.BaseUrl).Authority, seen["Host"]);
        Assert.All(allowed, pair => Assert.Equal(pair.Value, Header(response, pair.Key)));
        Assert.Null(Header(response, "X-Internal"));
        Assert.Null(Header(response, "Location"));
    }

    [Fact]
    public async Task SetCookies_StaySeparate_AndDoNotLeak()
    {
        var cookies = new List<string>();
        await using var api = await FakeApi.StartAsync(context =>
        {
            cookies.Add(context.Request.Headers.Cookie.ToString());
            context.Response.Headers.Append("Set-Cookie", "a=1; path=/; httponly");
            context.Response.Headers.Append("Set-Cookie", "b=2; path=/; expires=Thu, 01 Jan 2032 00:00:00 GMT");
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().GetAsync("/api/x");
        await frontend.NewClient().GetAsync("/api/x");

        Assert.Equal(
            ["a=1; path=/; httponly", "b=2; path=/; expires=Thu, 01 Jan 2032 00:00:00 GMT"],
            response.Headers.GetValues("Set-Cookie"));
        Assert.Equal(["", ""], cookies);
    }

    [Fact]
    public async Task Redirect_IsNotFollowed()
    {
        var calls = 0;
        await using var api = await FakeApi.StartAsync(context =>
        {
            calls++;
            context.Response.Redirect("/api/hedef");
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);

        var response = await frontend.NewClient().GetAsync("/api/x");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SpoofedForwardedHeaders_AreReplaced()
    {
        string? forwardedFor = null;
        string? proto = null;
        await using var api = await FakeApi.StartAsync(context =>
        {
            forwardedFor = context.Request.Headers["X-Forwarded-For"];
            proto = context.Request.Headers["X-Forwarded-Proto"];
            return Task.CompletedTask;
        });
        await using var frontend = new FrontendFactory(api.BaseUrl);
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/x");
        request.Headers.Add("X-Forwarded-For", "1.2.3.4");
        request.Headers.Add("X-Forwarded-Proto", "https");

        await frontend.NewClient().SendAsync(request);

        Assert.Equal("127.0.0.1", forwardedFor);
        Assert.Equal("http", proto);
    }

    [Theory]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("::ffff:203.0.113.1", "203.0.113.1")]
    public async Task ForwardAsync_UsesConnectionIpAndScheme(string remoteIp, string expected)
    {
        var handler = new RecordingHandler();
        var context = NewContext("/api/x");
        context.Request.Scheme = "https";
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);

        await NewProxy(handler).ForwardAsync(context);

        var request = Assert.Single(handler.Requests);
        Assert.Equal([expected], request.Headers.GetValues("X-Forwarded-For"));
        Assert.Equal(["https"], request.Headers.GetValues("X-Forwarded-Proto"));
    }

    [Fact]
    public async Task ForwardAsync_NonOriginTarget_Returns400()
    {
        var handler = new RecordingHandler();
        var context = NewContext("http://evil.test/api/x");
        var body = new MemoryStream();
        context.Response.Body = body;

        await NewProxy(handler).ForwardAsync(context);

        Assert.Empty(handler.Requests);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        var json = JsonDocument.Parse(body.ToArray()).RootElement;
        Assert.Equal("Geçersiz istek adresi.", json.GetProperty("title").GetString());
        Assert.Equal(400, json.GetProperty("status").GetInt32());
    }

    private static ApiProxy NewProxy(HttpMessageHandler handler) =>
        new(
            new HttpClient(handler),
            new ApiProxyOptions(new Uri("http://api.test"), TimeSpan.FromSeconds(30)),
            NullLogger<ApiProxy>.Instance);

    private static DefaultHttpContext NewContext(string rawTarget)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Features.Get<IHttpRequestFeature>()!.RawTarget = rawTarget;
        return context;
    }

    /// <summary>Başlığın gönderildiği hâli; yoksa null.</summary>
    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.NonValidated.TryGetValues(name, out var values)
        || response.Content.Headers.NonValidated.TryGetValues(name, out values)
            ? values.ToString()
            : null;

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
