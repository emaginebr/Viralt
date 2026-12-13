namespace Viralt.Domain.Utils;

/// <summary>
/// Payer document rules (feature 017, skill <c>pagamento-asaas</c>): CPF (11 digits) or CNPJ (14 digits)
/// with check digits, only digits stored, masked on every read and in logs (LGPD).
/// </summary>
public static class CpfCnpj
{
    public const int CPF_LENGTH = 11;
    public const int CNPJ_LENGTH = 14;

    /// <summary>Only the digits of <paramref name="value"/> (empty for null).</summary>
    public static string Digits(string value) =>
        new((value ?? string.Empty).Where(char.IsDigit).ToArray());

    /// <summary>True for a CPF or CNPJ with valid check digits (repeated digits are refused).</summary>
    public static bool IsValid(string value)
    {
        var digits = Digits(value);
        return digits.Length switch
        {
            CPF_LENGTH => IsValidCpf(digits),
            CNPJ_LENGTH => IsValidCnpj(digits),
            _ => false
        };
    }

    /// <summary>
    /// Masked document: CPF <c>***.456.789-**</c>, CNPJ <c>**.345.678/0001-**</c>; anything else becomes
    /// <c>***</c>. Never returns the full number.
    /// </summary>
    public static string Mask(string value)
    {
        var d = Digits(value);
        return d.Length switch
        {
            CPF_LENGTH => $"***.{d.Substring(3, 3)}.{d.Substring(6, 3)}-**",
            CNPJ_LENGTH => $"**.{d.Substring(2, 3)}.{d.Substring(5, 3)}/{d.Substring(8, 4)}-**",
            _ => string.IsNullOrEmpty(d) ? null : "***"
        };
    }

    private static bool IsValidCpf(string d)
    {
        if (d.Distinct().Count() == 1)
            return false;
        var first = CheckDigit(d, 9, 10);
        var second = CheckDigit(d, 10, 11);
        return d[9] - '0' == first && d[10] - '0' == second;

        static int CheckDigit(string s, int count, int startWeight)
        {
            var sum = 0;
            for (var i = 0; i < count; i++)
                sum += (s[i] - '0') * (startWeight - i);
            var rest = sum % 11;
            return rest < 2 ? 0 : 11 - rest;
        }
    }

    private static bool IsValidCnpj(string d)
    {
        if (d.Distinct().Count() == 1)
            return false;
        int[] w1 = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        int[] w2 = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
        return d[12] - '0' == CheckDigit(d, w1) && d[13] - '0' == CheckDigit(d, w2);

        static int CheckDigit(string s, int[] weights)
        {
            var sum = 0;
            for (var i = 0; i < weights.Length; i++)
                sum += (s[i] - '0') * weights[i];
            var rest = sum % 11;
            return rest < 2 ? 0 : 11 - rest;
        }
    }
}
