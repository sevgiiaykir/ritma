using System.Globalization;

namespace Ritma.Api.Tests;

/// <summary>
/// Test istemcisinin çerez saklayıcısı. Çerezin süresini gerçek saatle değil, test sunucusunun sahte saatiyle
/// değerlendirir: sunucu çerezin bitiş tarihini sahte saate göre yazdığı için (ör. 2026-12-01 + 7 gün), gerçek saati
/// kullanan <see cref="System.Net.CookieContainer"/> o tarih geçince çerezi atıyordu ve oturum gerektiren testler
/// takvim ilerledikçe 401 almaya başlıyordu. Tek bir sunucuyla konuşur; alan adı ve yol ayrımı yapmaz.
/// </summary>
public sealed class FakeClockCookieHandler(TimeProvider clock) : DelegatingHandler
{
    private readonly Dictionary<string, (string Value, DateTimeOffset? Expires)> _cookies = new(StringComparer.Ordinal);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var cookies = _cookies
            .Where(c => c.Value.Expires is not { } expires || expires > now)
            .Select(c => $"{c.Key}={c.Value.Value}")
            .ToList();
        if (cookies.Count > 0 && !request.Headers.Contains("Cookie"))
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies));
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var header in setCookies)
            {
                Store(header, clock.GetUtcNow());
            }
        }

        return response;
    }

    private void Store(string header, DateTimeOffset now)
    {
        var parts = header.Split(';');
        var pair = parts[0].Split('=', 2);
        var name = pair[0].Trim();
        var value = pair.Length > 1 ? pair[1].Trim() : "";
        DateTimeOffset? expires = null;

        foreach (var attribute in parts.Skip(1).Select(p => p.Trim()))
        {
            var (key, attributeValue) = attribute.Split('=', 2) is [var k, var v] ? (k.Trim(), v.Trim()) : (attribute, "");
            if (key.Equals("max-age", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(attributeValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
            {
                // Max-Age, Expires'tan önceliklidir (RFC 6265).
                expires = now.AddSeconds(seconds);
                break;
            }

            if (key.Equals("expires", StringComparison.OrdinalIgnoreCase)
                && DateTimeOffset.TryParse(attributeValue, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            {
                expires = date;
            }
        }

        if (expires is { } e && e <= now)
        {
            _cookies.Remove(name); // sunucu çerezi sildi (ör. çıkış)
        }
        else
        {
            _cookies[name] = (value, expires);
        }
    }
}
