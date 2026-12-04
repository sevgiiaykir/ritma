namespace Ritma.Api.Configuration;

/// <summary>
/// Development'ta gizli değerleri (ör. veritabanı bağlantısı) bir ".env" dosyasından okur.
/// Satırlar AD=DEĞER biçimindedir; aynı ad ortam değişkeni olarak verilmişse ortam değişkeni geçerlidir.
/// Hata mesajları satırın içeriğini değil, yalnızca numarasını verir.
/// </summary>
public static class DotEnvFile
{
    private const string FileName = ".env";

    /// <summary>Ham adlarla (ör. ConnectionStrings__Ritma) değerleri döner.</summary>
    public static IReadOnlyDictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var number = 0;
        foreach (var raw in lines)
        {
            number++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            var name = separator < 0 ? "" : line[..separator].Trim();
            if (name.Length == 0)
            {
                throw new InvalidOperationException(
                    $"{FileName} dosyasının {number}. satırı geçersiz; satırlar AD=DEĞER biçiminde olmalı.");
            }

            values[name] = Unquote(line[(separator + 1)..].Trim());
        }

        return values;
    }

    /// <summary>Klasörden köke doğru ilk ".env" dosyasının yolunu ya da null döner.</summary>
    public static string? Find(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, FileName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Yapılandırmaya eklenecek değerler: adlardaki "__" ":" olur, ortam değişkeni olan adlar atlanır.</summary>
    public static IReadOnlyDictionary<string, string> Load(string startDirectory, Func<string, string?> getEnvironmentVariable)
    {
        var path = Find(startDirectory);
        if (path is null)
        {
            return new Dictionary<string, string>();
        }

        return Parse(File.ReadAllLines(path))
            .Where(pair => getEnvironmentVariable(pair.Key) is null)
            .ToDictionary(pair => pair.Key.Replace("__", ":"), pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0]
            ? value[1..^1]
            : value;
}
