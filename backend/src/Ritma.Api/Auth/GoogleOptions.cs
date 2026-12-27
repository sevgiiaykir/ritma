namespace Ritma.Api.Auth;

/// <summary>Google Cloud'daki uygulama kaydı. İkisi de verilmemişse Google ile giriş kapalıdır.</summary>
public sealed record GoogleOptions(string ClientId, string ClientSecret)
{
    private const string ClientIdKey = "Google:ClientId";
    private const string ClientSecretKey = "Google:ClientSecret";

    public static GoogleOptions? Read(IConfiguration config)
    {
        var id = config[ClientIdKey]?.Trim();
        var secret = config[ClientSecretKey]?.Trim();
        return (string.IsNullOrEmpty(id), string.IsNullOrEmpty(secret)) switch
        {
            (true, true) => null,
            (true, false) => throw Missing(ClientIdKey),
            (false, true) => throw Missing(ClientSecretKey),
            _ => new GoogleOptions(id!, secret!),
        };
    }

    // Yarım ayar sessizce "kapalı" sayılmaz; verilen değer mesaja yazılmaz.
    private static InvalidOperationException Missing(string key) => new(
        $"'{key}' ayarı eksik. Google ile giriş için iki Google ayarını da girin ya da ikisini de boş bırakın.");
}
