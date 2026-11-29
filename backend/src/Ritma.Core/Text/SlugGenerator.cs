using System.Text;

namespace Ritma.Core.Text;

/// <summary>Sağlayıcı adından rezervasyon linki için slug üretir ("Ayşe Yılmaz" → "ayse-yilmaz").</summary>
public static class SlugGenerator
{
    private const string Fallback = "danisman";

    public static string FromName(string name)
    {
        var sb = new StringBuilder();
        var pendingDash = false;
        foreach (var c in TextFolding.Fold(name))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                if (pendingDash && sb.Length > 0)
                {
                    sb.Append('-');
                }

                sb.Append(c);
                pendingDash = false;
            }
            else
            {
                pendingDash = true;
            }
        }

        return sb.Length == 0 ? Fallback : sb.ToString();
    }

    public static string MakeUnique(string baseSlug, Func<string, bool> exists)
    {
        if (!exists(baseSlug))
        {
            return baseSlug;
        }

        for (var n = 2; ; n++)
        {
            var candidate = $"{baseSlug}-{n}";
            if (!exists(candidate))
            {
                return candidate;
            }
        }
    }
}
