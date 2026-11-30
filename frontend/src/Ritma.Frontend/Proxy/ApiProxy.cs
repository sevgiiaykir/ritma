using System.Net;
using Microsoft.AspNetCore.Http.Features;

namespace Ritma.Frontend.Proxy;

public sealed record ApiProxyOptions(Uri BaseUrl, TimeSpan HeaderTimeout);

/// <summary>
/// /api isteklerini Ritma.Api'ye iletir. Hedef sunucu her zaman ayardan gelir;
/// iki yönde de yalnızca izin verilen başlıklar aktarılır.
/// </summary>
public sealed class ApiProxy(HttpClient client, ApiProxyOptions options, ILogger<ApiProxy> logger)
{
    private static readonly string[] RequestHeaders = ["Accept", "Cookie"];

    private static readonly string[] ResponseHeaders =
        ["Content-Type", "Set-Cookie", "Cache-Control", "Pragma", "Expires", "Retry-After", "Allow"];

    private static readonly UriCreationOptions RawUri = new() { DangerousDisablePathAndQueryCanonicalization = true };

    private readonly string _origin = options.BaseUrl.GetLeftPart(UriPartial.Authority);

    /// <summary>
    /// Bütün istekler bu istemciyi paylaşır. Çerez deposu kapalıdır: bir kullanıcının çerezi
    /// başka birinin isteğine karışmamalı.
    /// </summary>
    public static HttpClient CreateClient() => new(new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        UseProxy = false,
        AutomaticDecompression = DecompressionMethods.None,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        // traceparent, baggage gibi izin listesinde olmayan başlıklar kendiliğinden eklenmesin.
        ActivityHeadersPropagator = null,
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    public async Task ForwardAsync(HttpContext context)
    {
        if (TargetUri(context) is not { } uri)
        {
            await ProxyProblems.WriteAsync(context, StatusCodes.Status400BadRequest, "Geçersiz istek adresi.");
            return;
        }

        using var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        headerTimeout.CancelAfter(options.HeaderTimeout);
        try
        {
            using var request = CreateRequest(context, uri);
            using var response = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, headerTimeout.Token);

            // Süre yalnızca başlıklar içindir; yavaş gelen gövde yarıda kesilmez.
            headerTimeout.CancelAfter(Timeout.InfiniteTimeSpan);

            CopyHeaders(response, context.Response);
            if (HasBody(context.Request, response))
            {
                await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or HttpRequestException or IOException)
        {
            await HandleErrorAsync(context, e);
        }
    }

    private async Task HandleErrorAsync(HttpContext context, Exception error)
    {
        // İstemci vazgeçtiyse yanıtı bekleyen kimse yoktur.
        if (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }

        // Hata nesnesi ve iletisi loglanmaz: adres, arama metni ya da iptal anahtarı içerebilir.
        logger.LogError(
            "{Method} isteği API'ye iletilemedi: {ErrorType}", LogMethod(context.Request.Method), error.GetType().Name);

        if (context.Response.HasStarted)
        {
            // Başlamış yanıta JSON eklenmez; bağlantı kesilince istemci yanıtın eksik olduğunu anlar.
            context.Abort();
            return;
        }

        // API'den aktarılan başlıklar (ör. Set-Cookie) hata yanıtında kalmamalı.
        context.Response.Clear();
        var (status, title) = error is OperationCanceledException
            ? (StatusCodes.Status504GatewayTimeout,
                "Sunucu zamanında yanıt vermedi. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin.")
            : (StatusCodes.Status502BadGateway,
                "Sunucuya şu an ulaşılamıyor. İşlem tamamlanmış olabilir, tekrar denemeden önce kontrol edin.");
        await ProxyProblems.WriteAsync(context, status, title);
    }

    /// <summary>Metot adını istemci belirler; bilinmeyen adlar loga yazılmaz.</summary>
    private static string LogMethod(string method) =>
        method is "GET" or "POST" or "PUT" or "DELETE" or "HEAD" or "OPTIONS" or "PATCH" ? method : "OTHER";

    /// <summary>
    /// Adres, çözülmüş Request.Path yerine ham yolla kurulur. Çözülmüş yol yeniden adrese çevrilirse
    /// /api/%252e%252e/x gibi bir istek /api dışına çıkar.
    /// </summary>
    private Uri? TargetUri(HttpContext context)
    {
        var target = context.Features.Get<IHttpRequestFeature>()!.RawTarget;
        return target.StartsWith('/') && Uri.TryCreate(_origin + target, RawUri, out var uri) ? uri : null;
    }

    private static HttpRequestMessage CreateRequest(HttpContext context, Uri uri)
    {
        var source = context.Request;
        var request = new HttpRequestMessage(new HttpMethod(source.Method), uri) { Content = CreateContent(context) };

        foreach (var name in RequestHeaders)
        {
            if (source.Headers.TryGetValue(name, out var values))
            {
                request.Headers.TryAddWithoutValidation(name, values.AsEnumerable());
            }
        }

        // İstemcinin gönderdiği X-Forwarded-* değerleri aktarılmaz; bağlantının gerçek değerleri yazılır.
        if (context.Connection.RemoteIpAddress is { } ip)
        {
            request.Headers.Add("X-Forwarded-For", (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString());
        }

        request.Headers.Add("X-Forwarded-Proto", source.Scheme);
        return request;
    }

    /// <summary>
    /// Content-Type olduğu gibi aktarılır, hiç eklenmez: API'nin CSRF koruması bu başlığa bakar.
    /// Veri değiştirebilen isteklerin içeriği boş olsa da null olmaz: SocketsHttpHandler içeriği null olan
    /// bir isteği, API yanıt vermeden bağlantıyı kapatırsa kendiliğinden tekrar gönderir.
    /// </summary>
    private static HttpContent? CreateContent(HttpContext context)
    {
        var source = context.Request;
        var hasBody = context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true;
        var isReadOnly = HttpMethods.IsGet(source.Method) || HttpMethods.IsHead(source.Method);
        if (!hasBody && source.ContentType is null && isReadOnly)
        {
            return null;
        }

        HttpContent content = hasBody ? new StreamContent(source.Body) : new ByteArrayContent([]);
        if (hasBody)
        {
            content.Headers.ContentLength = source.ContentLength;
        }

        if (source.Headers.TryGetValue("Content-Type", out var contentType))
        {
            content.Headers.TryAddWithoutValidation("Content-Type", contentType.AsEnumerable());
        }

        return content;
    }

    private static void CopyHeaders(HttpResponseMessage source, HttpResponse target)
    {
        target.StatusCode = (int)source.StatusCode;
        foreach (var name in ResponseHeaders)
        {
            // NonValidated, değerleri API'nin gönderdiği hâliyle ve birleştirmeden verir.
            if (source.Headers.NonValidated.TryGetValues(name, out var values)
                || source.Content.Headers.NonValidated.TryGetValues(name, out values))
            {
                target.Headers[name] = values.ToArray();
            }
        }
    }

    private static bool HasBody(HttpRequest request, HttpResponseMessage response) =>
        !HttpMethods.IsHead(request.Method)
        && response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotModified);
}
