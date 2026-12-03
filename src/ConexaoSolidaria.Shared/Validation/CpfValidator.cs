using System.Text.RegularExpressions;

namespace ConexaoSolidaria.Shared.Validation;

public static partial class CpfValidator
{
    [GeneratedRegex(@"[^\d]")]
    private static partial Regex NonDigitsRegex();

    public static string Sanitize(string? cpf)
    {
        if (string.IsNullOrWhiteSpace(cpf))
            return string.Empty;

        return NonDigitsRegex().Replace(cpf, string.Empty);
    }

    public static bool IsValid(string? cpf)
    {
        var digits = Sanitize(cpf);

        if (digits.Length != 11)
            return false;

        if (digits.Distinct().Count() == 1)
            return false;

        int sum1 = 0;
        for (int i = 0; i < 9; i++)
            sum1 += (digits[i] - '0') * (10 - i);

        int rem1 = sum1 % 11;
        int check1 = rem1 < 2 ? 0 : 11 - rem1;

        if (digits[9] - '0' != check1)
            return false;

        int sum2 = 0;
        for (int i = 0; i < 10; i++)
            sum2 += (digits[i] - '0') * (11 - i);

        int rem2 = sum2 % 11;
        int check2 = rem2 < 2 ? 0 : 11 - rem2;

        return digits[10] - '0' == check2;
    }

    public static string Format(string cpf)
    {
        var digits = Sanitize(cpf);
        if (digits.Length != 11)
            return digits;

        return $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..11]}";
    }
}
