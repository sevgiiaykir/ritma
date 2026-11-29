using System.Text;

namespace Ritma.Core.Text;

/// <summary>Arama ve slug için Türkçe metni sadeleştirir: küçük harf, ı/ş/ğ/ü/ö/ç → i/s/g/u/o/c.</summary>
public static class TextFolding
{
    public static string Fold(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return "";
        }

        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Trim())
        {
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
