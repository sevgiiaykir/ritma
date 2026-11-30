using System.Net;
using Microsoft.AspNetCore.Http.Features;

namespace Ritma.Frontend.Proxy;

public sealed record ApiProxyOptions(Uri BaseUrl, TimeSpan HeaderTimeout);

/// <summary>
/// /api isteklerini Ritma.Api'ye iletir. Hedef sunucu her zaman ayardan gelir;
/// iki yönde de yalnızca izin verilen başlıklar aktarılır.
/// </summary>
public sealed class ApiProxy(HttpClient client, ApiProxyOptions options)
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

        using var request = CreateRequest(context, uri);
        using var response = await client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);

        CopyHeaders(response, context.Response);
        if (HasBody(context.Request, response))
        {
            await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
        }
    }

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

    /// <summary>Content-Type olduğu gibi aktarılır, hiç eklenmez: API'nin CSRF koruması bu başlığa bakar.</summary>
    private static HttpContent? CreateContent(HttpContext context)
    {
        var source = context.Request;
        var hasBody = context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true;
        if (!hasBody && source.ContentType is null)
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
