using System.Text.Json;

namespace Ritma.Frontend.Proxy;

/// <summary>Proxy'nin kendi hata yanıtları; API ile aynı biçimdedir: { title, status }.</summary>
public static class ProxyProblems
{
    public static Task WriteAsync(HttpContext context, int status, string title)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new { title, status }, (JsonSerializerOptions?)null, "application/problem+json");
    }
}
