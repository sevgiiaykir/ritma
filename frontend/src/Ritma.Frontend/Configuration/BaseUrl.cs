namespace Ritma.Frontend.Configuration;

/// <summary>
/// Kök adres ayarlarını okur (ör. https://api.ornek.com). Yol, sorgu, parça ya da kullanıcı bilgisi içeremez.
/// </summary>
public static class BaseUrl
{
    public static Uri Read(IConfiguration config, string key)
    {
        if (Uri.TryCreate(config[key], UriKind.Absolute, out var url)
            && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            && url is { UserInfo: "", AbsolutePath: "/", Query: "", Fragment: "" })
        {
            return url;
        }

        throw new InvalidOperationException(
            $"'{key}' ayarı eksik ya da geçersiz. http:// veya https:// ile başlayan bir kök adres girin.");
    }
}
