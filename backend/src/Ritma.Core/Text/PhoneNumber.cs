namespace Ritma.Core.Text;

/// <summary>Türkiye cep telefonu numaralarını tek biçime (+905XXXXXXXXX) getirir.</summary>
public static class PhoneNumber
{
    public static string DigitsOnly(string? input) =>
        input is null ? "" : new string(input.Where(char.IsAsciiDigit).ToArray());

    public static bool TryNormalize(string? input, out string normalized)
    {
        var digits = DigitsOnly(input);
        var national = digits.Length switch
        {
            10 => digits,
            11 when digits[0] == '0' => digits[1..],
            12 when digits.StartsWith("90", StringComparison.Ordinal) => digits[2..],
            _ => null,
        };

        if (national is null || national[0] != '5')
        {
            normalized = "";
            return false;
        }

        normalized = "+90" + national;
        return true;
    }
}
