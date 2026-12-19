using System.Text.RegularExpressions;
using FluentValidation;

namespace Siteteskop.Shared.Validation;

/// <summary>Kullanıcı ve site telefonları için ortak kural.</summary>
public static class PhoneRules
{
    /// <summary>Telefon biçimi: <c>(999) 999 99 99</c>. Alan isteğe bağlıdır (null kabul edilir).</summary>
    public const string Pattern = @"^\(\d{3}\) \d{3} \d{2} \d{2}$";

    private static readonly Regex Regex = new(Pattern, RegexOptions.CultureInvariant);

    public static IRuleBuilderOptions<T, string?> TurkishPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v.Trim()))
            .WithMessage("Telefon (999) 999 99 99 biçiminde olmalıdır.");

    /// <summary>Boş telefonu null olarak saklar.</summary>
    public static string? Normalize(string? phone) => string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
}
