using FluentValidation;

namespace Siteteskop.Shared.Validation;

/// <summary>Türk IBAN kuralı: 26 karakter, TR ile başlar, mod-97 kontrolü. Boşluksuz ve büyük harfle saklanır.</summary>
public static class IbanRules
{
    public static bool IsValid(string iban)
    {
        var s = Normalize(iban)!;
        if (s.Length != 26 || !s.StartsWith("TR") || !s.Skip(2).All(char.IsDigit))
            return false;

        var rearranged = s[4..] + s[..4];
        var remainder = 0;
        foreach (var c in rearranged)
        {
            var value = char.IsDigit(c) ? (c - '0').ToString() : (c - 'A' + 10).ToString();
            foreach (var d in value)
                remainder = (remainder * 10 + (d - '0')) % 97;
        }
        return remainder == 1;
    }

    /// <summary>İsteğe bağlı IBAN alanı: doluysa geçerli olmalıdır.</summary>
    public static IRuleBuilderOptions<T, string?> TurkishIban<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrWhiteSpace(v) || IsValid(v)).WithMessage("Geçerli bir TR IBAN girin.");

    /// <summary>Boşlukları atar, büyük harfe çevirir; boşsa null.</summary>
    public static string? Normalize(string? iban) =>
        string.IsNullOrWhiteSpace(iban) ? null : iban.Replace(" ", "").ToUpperInvariant();
}
