using System.Globalization;
using System.Text;

namespace Siteteskop.Shared.Reports;

/// <summary>Raporlarda Türkçe biçimler. Sunucunun kültürüne güvenilmez; her zaman tr-TR kullanılır.</summary>
public static class ReportFormatting
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>1.234,56 ₺ (eksi: -1.234,56 ₺)</summary>
    public static string Money(decimal value) => value.ToString("N2", Turkish) + " ₺";

    /// <summary>gg.aa.yyyy</summary>
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string Period(DateOnly from, DateOnly to) => $"{Date(from)} – {Date(to)}";

    /// <summary>Dosya adı için ASCII parça: Türkçe harfler sadeleşir, harf/rakam dışı her dizi tek "-".</summary>
    public static string Slug(string text)
    {
        var sb = new StringBuilder(text.Length);
        var dash = false;
        foreach (var raw in text)
        {
            var c = raw switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'I' or 'İ' or 'i' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ => char.ToLowerInvariant(raw),
            };
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (dash && sb.Length > 0) sb.Append('-');
                sb.Append(c);
                dash = false;
            }
            else dash = true;
        }
        return sb.ToString();
    }
}
