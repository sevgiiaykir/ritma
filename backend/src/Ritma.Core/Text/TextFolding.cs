using System.Text;

namespace Ritma.Core.Text;

/// <summary>
/// Arama, slug ve müşteri adı eşleştirmesi için Türkçe metni sadeleştirir: küçük harf, ı/ş/ğ/ü/ö/ç → i/s/g/u/o/c,
/// baştaki ve sondaki boşluk atılır, aradaki boşluk dizileri tek boşluğa iner.
/// </summary>
public static class TextFolding
{
    public static string Fold(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return "";
        }

        var sb = new StringBuilder(s.Length);
        var pendingSpace = false;
        foreach (var c in s.Trim())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }

            sb.Append(c switch
            {
                'ı' or 'I' or 'İ' or 'i' => 'i',
                'ş' or 'Ş' => 's',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                _ => char.ToLowerInvariant(c),
            });
        }

        return sb.ToString();
    }
}
