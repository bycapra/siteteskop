using Microsoft.AspNetCore.Http;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;

namespace Siteteskop.Shared.Reports;

/// <summary>Rapor uçlarının ortak kuralları: biçim, dönem ve dosya yanıtı.</summary>
public static class ReportRequest
{
    /// <summary>Bir raporun kapsayabileceği en uzun dönem.</summary>
    public const int MaxPeriodYears = 5;

    /// <summary><c>pdf</c> (varsayılan) ya da <c>xlsx</c>; başka değer 400.</summary>
    public static ReportFormat ParseFormat(string? format) => format?.Trim().ToLowerInvariant() switch
    {
        null or "" or "pdf" => ReportFormat.Pdf,
        "xlsx" => ReportFormat.Xlsx,
        _ => throw new AppValidationException("format", "Rapor biçimi pdf ya da xlsx olmalıdır."),
    };

    /// <summary>Dönem zorunludur, bitiş bugünden ileri olamaz ve dönem en çok 5 yıl olabilir.</summary>
    public static (DateOnly From, DateOnly To) ValidatePeriod(DateOnly? from, DateOnly? to)
    {
        if (from is not { } f) throw new AppValidationException("from", "Başlangıç tarihi gereklidir.");
        if (to is not { } t) throw new AppValidationException("to", "Bitiş tarihi gereklidir.");
        if (f > t) throw new AppValidationException("to", "Bitiş tarihi başlangıçtan önce olamaz.");
        if (t > SiteClock.Today()) throw new AppValidationException("to", "Bitiş tarihi bugünden ileri olamaz.");
        if (f < t.AddYears(-MaxPeriodYears)) throw new AppValidationException("from", "Dönem en çok 5 yıl olabilir.");
        return (f, t);
    }

    /// <summary>Dosyayı indirme olarak döner (Content-Disposition: attachment, filename ve filename*).</summary>
    public static IResult ToResult(ReportFile file) => Results.File(file.Content, file.ContentType, file.FileName);
}
