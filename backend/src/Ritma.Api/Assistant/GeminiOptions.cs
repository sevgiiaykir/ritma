namespace Ritma.Api.Assistant;

/// <summary>Yazarak randevu ayarları. Anahtar verilmemişse özellik kapalıdır.</summary>
public sealed class GeminiOptions
{
    private const string ApiKeyKey = "Gemini:ApiKey";
    private const string AllowedEmailsKey = "Gemini:AllowedEmails";
    private const string ModelKey = "Gemini:Model";
    private const string DefaultModel = "gemini-3.5-flash-lite";

    private readonly HashSet<string> _allowedEmails;

    private GeminiOptions(string apiKey, string model, HashSet<string> allowedEmails)
    {
        ApiKey = apiKey;
        Model = model;
        _allowedEmails = allowedEmails;
    }

    public string ApiKey { get; }

    public string Model { get; }

    /// <summary>Anahtar varken izin listesi boşsa özellik yanlışlıkla herkese açılmasın diye uygulama başlamaz.</summary>
    public static GeminiOptions? Read(IConfiguration config)
    {
        var key = config[ApiKeyKey]?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        // Başlığa yazılamayan bir anahtarı .NET hata mesajında gösterir; değer burada, yazılmadan reddedilir.
        if (key.Any(c => c is <= ' ' or > '~'))
        {
            throw new InvalidOperationException($"'{ApiKeyKey}' ayarı geçersiz: boşluk ya da geçersiz karakter içeriyor.");
        }

        var emails = (config[AllowedEmailsKey] ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (emails.Count == 0)
        {
            throw new InvalidOperationException(
                $"'{AllowedEmailsKey}' ayarı eksik. Yazarak randevu eklemeyi kullanacak e-postaları girin ya da '{ApiKeyKey}' ayarını boş bırakın.");
        }

        var model = config[ModelKey]?.Trim();
        return new GeminiOptions(key, string.IsNullOrEmpty(model) ? DefaultModel : model, emails);
    }

    public bool Allows(string email) => _allowedEmails.Contains(email.Trim());
}
